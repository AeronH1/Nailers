using System;
using UnityEngine;

namespace Nailers.Anger
{
    public sealed class TutorialProjectile : MonoBehaviour
    {
        public AngerTutorialDirector Director { get; set; }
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
                bool damaging = health != null && health.CurrentHealth > 0 && !health.Invulnerable;
                if (damaging) { health.TakeDamage(Damage); Director.RegisterHit(); }
                Director.Impact(hit.point, damaging);
                Destroy(gameObject);
                return;
            }
            transform.position += Direction * step;
            lifetime += Time.deltaTime;
            if (lifetime > 2) Destroy(gameObject);
        }
    }
}
