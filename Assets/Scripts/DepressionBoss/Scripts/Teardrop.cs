using UnityEngine;

namespace Nailers.Depression
{
    // A tear cried by the angel: it arcs out of the statue's eyes, lands on a warning circle,
    // then slides toward the player. Touching the player costs one heart and pops the tear.
    // It can be shot once it has landed.
    public sealed class Teardrop : Damageable
    {
        const float ContactRange = .75f;
        const float ArcHeight = 1.6f;

        IDepressionHost director;
        Vector3 start, land, baseScale = Vector3.one;
        float speed, flightTime, lifetime, flight, age, wobbleSeed;
        bool landed, popped;
        Transform visual;
        CapsuleCollider hitbox;
        Material placeholderMaterial;

        public bool Landed => landed;

        public void Launch(IDepressionHost owner, Vector3 from, Vector3 to, float moveSpeed, float health,
            float flightSeconds, float lifeSeconds, GameObject visualPrefab, float visualScale = 1f, float visualHeight = 0f)
        {
            director = owner; start = from; land = to;
            speed = moveSpeed; flightTime = Mathf.Max(.1f, flightSeconds); lifetime = lifeSeconds;
            ConfigureHealth(health);
            DestroyOnDeath = false;
            Invulnerable = true; // can't be shot mid-air

            // Tall enough to catch nails fired at chest height (the tear itself floats low),
            // and off while the tear is in the air so it doesn't soak up shots it can't take.
            hitbox = gameObject.AddComponent<CapsuleCollider>();
            hitbox.radius = .4f; hitbox.height = 1.7f;
            hitbox.center = new Vector3(0, .45f, 0);
            hitbox.enabled = false;

            if (visualPrefab != null)
            {
                var v = Instantiate(visualPrefab, transform);
                v.transform.localPosition = Vector3.up * visualHeight;
                v.transform.localScale *= Mathf.Max(.001f, visualScale);
                foreach (Collider c in v.GetComponentsInChildren<Collider>()) c.enabled = false;
                visual = v.transform;
            }
            else
            {
                var v = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(v.GetComponent<Collider>());
                v.name = "Placeholder drop";
                v.transform.SetParent(transform, false);
                v.transform.localScale = new Vector3(.45f, .62f, .45f);
                var r = v.GetComponent<Renderer>();
                placeholderMaterial = r.material;
                placeholderMaterial.color = new Color(.38f, .62f, 1f);
                visual = v.transform;
            }
            baseScale = visual.localScale;
            wobbleSeed = Random.value * 10;
        }

        void Update()
        {
            if (director == null || !director.Running) return;

            if (!landed)
            {
                flight = Mathf.Min(1, flight + Time.deltaTime / flightTime);
                transform.position = Vector3.Lerp(start, land, flight) + Vector3.up * (Mathf.Sin(flight * Mathf.PI) * ArcHeight);
                if (flight >= 1) { landed = true; Invulnerable = false; hitbox.enabled = true; }
                return;
            }

            age += Time.deltaTime;
            if (age >= lifetime) { Pop(); return; }

            Vector3 toPlayer = director.PlayerTransform.position - transform.position;
            toPlayer.y = 0;
            float distance = toPlayer.magnitude;
            if (distance < ContactRange && !director.PlayerHealth.Invulnerable)
            {
                director.PlayerHealth.TakeDamage(1);
                Pop();
                return;
            }
            if (distance > .01f)
            {
                Vector3 next = director.ClampToArena(transform.position + toPlayer / distance * speed * Time.deltaTime);
                next.y = transform.position.y;
                transform.position = next;
            }

            // Little squash-and-stretch wobble while it slides.
            float s = Mathf.Sin((Time.time + wobbleSeed) * 9) * .08f;
            visual.localScale = new Vector3(baseScale.x * (1 + s), baseScale.y * (1 - s), baseScale.z * (1 + s));
        }

        protected override void Die() => Pop();

        void Pop()
        {
            if (popped) return;
            popped = true;
            if (director != null) director.RemoveTear(this);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (placeholderMaterial != null) Destroy(placeholderMaterial);
        }
    }
}
