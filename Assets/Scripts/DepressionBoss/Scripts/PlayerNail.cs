using System;
using UnityEngine;

namespace Nailers.Depression
{
    // The player's fired nail (same behaviour as the Anger tutorial's TutorialProjectile).
    public sealed class PlayerNail : MonoBehaviour
    {
        public DepressionBossDirector Director { get; set; }
        public Transform Owner { get; set; }
        public Vector3 Direction { get; set; }
        public float Damage { get; set; } = 1;
        public float Radius { get; set; } = .095f;
        float lifetime;

        void Update()
        {
            if (Time.timeScale == 0) return;
            float step = 23 * Time.deltaTime;
            RaycastHit[] hits = Physics.SphereCastAll(transform.position, Radius, Direction, step, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform == Owner || hit.transform.IsChildOf(Owner) || hit.transform.IsChildOf(transform)) continue;
                Damageable health = hit.collider.GetComponentInParent<Damageable>();
                if (health != null && health.CurrentHealth > 0 && !health.Invulnerable)
                {
                    health.TakeDamage(Damage);
                    if (Director != null) Director.RegisterHit();
                }
                Destroy(gameObject);
                return;
            }
            transform.position += Direction * step;
            lifetime += Time.deltaTime;
            if (lifetime > 2) Destroy(gameObject);
        }
    }
}
