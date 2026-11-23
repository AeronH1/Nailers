using UnityEngine;

namespace Nailers.Anger
{
    public sealed class TutorialEnemy : Damageable
    {
        public AngerTutorialDirector Director { get; private set; }
        public bool IsDrone { get; private set; }
        public bool Defeated { get; private set; }
        public int Wave { get; private set; }
        CharacterController controller;
        Renderer[] visuals;
        Vector3 spawn, lockedDirection;
        Quaternion spawnRotation;
        bool fighting, winding;
        float nextAttack, strikeAt, phaseOffset;

        public void Configure(AngerTutorialDirector director, bool drone, int wave)
        {
            Director = director; IsDrone = drone; Wave = wave;
            spawn = transform.position; spawnRotation = transform.rotation;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            controller = gameObject.AddComponent<CharacterController>();
            controller.height = 1.78f; controller.radius = drone ? .37f : .34f;
            controller.center = new Vector3(0, .9f, 0); controller.skinWidth = .035f;
            controller.stepOffset = .15f;
            visuals = GetComponentsInChildren<Renderer>();
            ConfigureHealth(drone ? 2 : 3);
            Invulnerable = true; DestroyOnDeath = false;
            phaseOffset = Mathf.Abs(spawn.x) * 1.7f + spawn.z;
        }
        public void BeginFight()
        {
            fighting = true; Invulnerable = false;
            nextAttack = Time.time + (IsDrone ? 1.25f : .6f);
        }
        public void ResetEncounter()
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(spawn, spawnRotation);
            controller.enabled = true;
            foreach (Renderer r in visuals) r.enabled = true;
            Defeated = false; winding = false; fighting = false;
            RestoreHealth(); BeginFight();
        }
        public void Suspend() { fighting = false; winding = false; }
        void Update()
        {
            if (!fighting || Defeated || Director == null || !Director.EncounterRunning || Time.timeScale == 0) return;
            Vector3 delta = Director.PlayerTransform.position - transform.position; delta.y = 0;
            float distance = delta.magnitude;
            Vector3 direction = distance > .01f ? delta.normalized : transform.forward;
            if (winding)
            {
                if (Time.time >= strikeAt)
                {
                    winding = false;
                    if (IsDrone) Director.FireEnemyBolt(transform.position + Vector3.up * 1.13f, lockedDirection, transform);
                    else if (distance <= 1.5f && Vector3.Dot(lockedDirection, direction) > -.1f)
                        Director.PlayerHealth.TakeDamage(1);
                    nextAttack = Time.time + (IsDrone ? 1.8f : 1.1f);
                }
                return;
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 10 * Time.deltaTime);
            Vector3 move;
            if (IsDrone)
            {
                float approach = distance > 5.2f ? 1 : distance < 3.3f ? -.9f : 0;
                move = direction * approach + Vector3.Cross(direction, Vector3.up) * Mathf.Sin(Time.time * 1.1f + phaseOffset) * .6f;
            }
            else move = distance > 1.12f ? direction : Vector3.zero;
            if (move.sqrMagnitude > .01f) move = Steer(move.normalized) * (IsDrone ? 1.65f : 1.85f);
            Vector3 desired = transform.position + move * Time.deltaTime;
            desired.x = Mathf.Clamp(desired.x, -5.6f, 5.6f);
            desired.z = Mathf.Clamp(desired.z, Wave == 0 ? -16.4f : 5.6f, Wave == 0 ? -5.5f : 16.4f);
            controller.Move(desired - transform.position + Vector3.down * (3 * Time.deltaTime));
            if (Time.time >= nextAttack && distance < (IsDrone ? 7 : 1.3f))
            {
                winding = true; lockedDirection = direction;
                strikeAt = Time.time + (IsDrone ? .55f : .42f);
                Director.Telegraph(transform.position, direction, IsDrone);
            }
        }
        bool Blocked(Vector3 direction)
        {
            foreach (var hit in Physics.SphereCastAll(transform.position + Vector3.up * .8f, .26f, direction, .85f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && hit.transform != transform && !hit.transform.IsChildOf(Director.PlayerTransform) && hit.transform != Director.PlayerTransform)
                    return true;
            return false;
        }
        Vector3 Steer(Vector3 direction)
        {
            if (!Blocked(direction)) return direction;
            Vector3 left = Quaternion.Euler(0, -65, 0) * direction;
            Vector3 right = Quaternion.Euler(0, 65, 0) * direction;
            if (!Blocked(left)) return left;
            if (!Blocked(right)) return right;
            return Quaternion.Euler(0, spawn.x < 0 ? -90 : 90, 0) * direction;
        }
        protected override void Die()
        {
            if (Defeated) return;
            Defeated = true; fighting = false; winding = false;
            controller.enabled = false;
            foreach (Renderer r in visuals) r.enabled = false;
            Director.EnemyDefeated(this);
        }
    }
}
