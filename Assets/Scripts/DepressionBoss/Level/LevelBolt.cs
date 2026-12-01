using System;
using UnityEngine;

namespace Nailers.Depression
{
    // A drone's shot (same as the Anger tutorial's EnemyBolt).
    public sealed class LevelBolt : MonoBehaviour
    {
        public DepressionLevelDirector Director;
        [System.NonSerialized] public DepressionLevelDirector.Room Room;
        public Transform Owner;
        public Vector3 Direction;
        float life;

        void Update()
        {
            if (Time.timeScale == 0) return;
            if (Director == null || !Director.EncounterRunning(Room)) { Destroy(gameObject); return; }
            float step = 7 * Time.deltaTime;
            var hits = Physics.SphereCastAll(transform.position, .12f, Direction, step, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (Owner != null && (hit.transform == Owner || hit.transform.IsChildOf(Owner))) continue;
                if (hit.transform == transform) continue;
                var health = hit.collider.GetComponentInParent<Damageable>();
                if (health == Director.PlayerHealth) health.TakeDamage(1);
                Destroy(gameObject); return;
            }
            transform.position += Direction * step;
            life += Time.deltaTime;
            if (life > 3) Destroy(gameObject);
        }
    }
}
