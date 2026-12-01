using UnityEngine;
using Nailers.Anger;

namespace Nailers.Depression
{
    // Same movement, aiming, dash and firing as the Anger tutorial's AngerPlayerController,
    // but reporting to whichever Depression director runs the scene (boss test or full level).
    [RequireComponent(typeof(CharacterController))]
    public sealed class DepressionPlayerController : MonoBehaviour
    {
        public IDepressionHost Director { get; set; }
        public Camera View { get; set; }
        public Damageable Health { get; set; }
        public PlayerStats Stats { get; set; }
        public Transform Muzzle { get; set; }
        public bool CanControl { get; set; } = true;
        public bool IsDashing => dashRemaining > 0;
        public float DashReady => Mathf.Clamp01(1 - (nextDash - Time.time) / .9f);
        public Vector3 AimDirection { get; private set; } = Vector3.forward;

        CharacterController controller;
        Vector3 dashDirection;
        float verticalSpeed, dashRemaining, nextDash, nextShot, invulnerableUntil;
        Renderer[] renderers;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            renderers = GetComponentsInChildren<Renderer>();
        }

        void Update()
        {
            if (!CanControl || Time.timeScale == 0 || Health == null || Director == null) return;
            Health.Invulnerable = Time.time < invulnerableUntil || IsDashing;

            Vector2 input = TutorialInput.Move;
            Vector3 forward = Vector3.ProjectOnPlane(View.transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(View.transform.right, Vector3.up).normalized;
            Vector3 move = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1);

            float firingHeight = Muzzle != null ? Muzzle.position.y : transform.position.y + .86f;
            Vector3 shoulder = new Vector3(transform.position.x, firingHeight, transform.position.z);
            Vector3 aimPoint = shoulder + AimDirection * 10;
            var plane = new Plane(Vector3.up, shoulder);
            Ray ray = View.ScreenPointToRay(TutorialInput.Pointer);
            if (plane.Raycast(ray, out float distance))
            {
                aimPoint = ray.GetPoint(distance);
                Vector3 aim = aimPoint - shoulder;
                aim.y = 0;
                if (aim.sqrMagnitude > .01f) AimDirection = aim.normalized;
            }

            if (TutorialInput.DashPressed && Time.time >= nextDash)
            {
                dashDirection = move.sqrMagnitude > .01f ? move.normalized : AimDirection;
                dashRemaining = .19f;
                nextDash = Time.time + .9f;
                invulnerableUntil = Time.time + .26f;
                Health.Invulnerable = true;
            }

            if (controller.isGrounded && verticalSpeed < 0) verticalSpeed = -2;
            verticalSpeed = Mathf.Max(verticalSpeed - 24 * Time.deltaTime, -25);
            Vector3 horizontal = move * 5.2f;
            if (IsDashing)
            {
                horizontal = dashDirection * 15;
                dashRemaining = Mathf.Max(0, dashRemaining - Time.deltaTime);
            }
            controller.Move((horizontal + Vector3.up * verticalSpeed) * Time.deltaTime);

            Vector3 inside = Director.KeepInArena(transform.position);
            if ((inside - transform.position).sqrMagnitude > .000001f) controller.Move(inside - transform.position);

            if (AimDirection.sqrMagnitude > .1f)
                transform.rotation = Quaternion.LookRotation(AimDirection);

            if (TutorialInput.Fire && Time.time >= nextShot && !IsDashing)
            {
                nextShot = Time.time + 1 / Mathf.Max(.1f, Stats != null ? Stats.AttackSpeed : 3f);
                Vector3 muzzle = Muzzle != null ? Muzzle.position : shoulder + AimDirection * .7f;
                Vector3 fireDirection = aimPoint - muzzle;
                fireDirection.y = 0;
                if (Vector3.Dot(fireDirection, AimDirection) < .1f) fireDirection = AimDirection;
                Director.Fire(shoulder, muzzle, fireDirection.normalized);
            }

            if (transform.position.y < Director.GroundY - 4) Director.PlayerFell();

            // Blink while invulnerable after taking a hit.
            bool visible = Time.time >= invulnerableUntil || Mathf.FloorToInt(Time.time * 18) % 2 == 0;
            foreach (Renderer r in renderers) if (r != null) r.enabled = visible;
        }

        public void GiveGrace(float seconds) { invulnerableUntil = Time.time + seconds; }

        public void Teleport(Vector3 position)
        {
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
            verticalSpeed = 0; dashRemaining = 0;
            foreach (Renderer r in renderers) if (r != null) r.enabled = true;
            GiveGrace(1.5f);
        }

        void OnDisable()
        {
            if (renderers == null) return;
            foreach (Renderer r in renderers) if (r != null) r.enabled = true;
        }
    }
}
