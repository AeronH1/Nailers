using System;
using UnityEngine;

namespace Nailers.Anger
{
    public sealed class EnemyBolt : MonoBehaviour
    {
        public AngerTutorialDirector Director;
        public Transform Owner;
        public Vector3 Direction;
        float life;
        void Update()
        {
            if (Time.timeScale == 0) return;
            if (!Director.EncounterRunning) { Destroy(gameObject); return; }
            float step = 7 * Time.deltaTime;
            var hits = Physics.SphereCastAll(transform.position, .12f, Direction, step, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.transform == Owner || hit.transform.IsChildOf(Owner) || hit.transform == transform) continue;
                var health = hit.collider.GetComponentInParent<Damageable>();
                if (health == Director.PlayerHealth) health.TakeDamage(1);
                Director.Impact(hit.point, false);
                Destroy(gameObject); return;
            }
            transform.position += Direction * step;
            life += Time.deltaTime;
            if (life > 3) Destroy(gameObject);
        }
    }
}
