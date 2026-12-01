using UnityEngine;

namespace Nailers.Depression
{
    // A room enemy in the Depression level. Same behaviour as the Anger tutorial's TutorialEnemy:
    // melee enemies chase and strike after a red warning circle, drones keep their distance and fire
    // a telegraphed bolt. Teardrops placed in rooms fight like small, quick melee enemies.
    public sealed class LevelEnemy : Damageable
    {
        public enum Kind { Melee, Drone, Tear, SadShooter }

        public DepressionLevelDirector Director { get; private set; }
        public Kind Type { get; private set; }
        public bool IsDrone => Type == Kind.Drone;
        // Drones and Sad workers both fight from range (Sad workers fire blue shots).
        public bool IsRanged => Type == Kind.Drone || Type == Kind.SadShooter;
        public bool Defeated { get; private set; }
        public DepressionLevelDirector.Room Room { get; private set; }

        CharacterController controller;
        Renderer[] visuals;
        Vector3 spawn, lockedDirection;
        Quaternion spawnRotation, facingOffset = Quaternion.identity;
        bool fighting, winding;
        float nextAttack, strikeAt, phaseOffset, wobbleSeed;
        Transform[] wobbleParts = new Transform[0];
        Vector3[] wobbleBase = new Vector3[0];

        public void Configure(DepressionLevelDirector director, Kind kind, DepressionLevelDirector.Room room)
        {
            Director = director; Type = kind; Room = room;
            spawn = transform.position; spawnRotation = transform.rotation;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            controller = gameObject.AddComponent<CharacterController>();
            if (kind == Kind.Tear)
            {
                controller.height = 1f; controller.radius = .3f; controller.center = new Vector3(0, .5f, 0);
            }
            else
            {
                controller.height = 1.78f; controller.radius = kind == Kind.Drone ? .37f : .34f;
                controller.center = new Vector3(0, .9f, 0);
            }
            controller.skinWidth = .035f; controller.stepOffset = .15f;
            visuals = GetComponentsInChildren<Renderer>();
            facingOffset = MeasureFacing();
            if (kind == Kind.Tear) SetupWobble();
            ConfigureHealth(kind == Kind.Melee || kind == Kind.SadShooter ? 3 : 2);
            Invulnerable = true; DestroyOnDeath = false;
            phaseOffset = Mathf.Abs(spawn.x) * 1.7f + spawn.z;
        }

        public void BeginFight()
        {
            if (Defeated) return;
            fighting = true; Invulnerable = false;
            nextAttack = Time.time + (IsRanged ? 1.25f : .6f);
        }

        public void ResetEncounter()
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(spawn, spawnRotation);
            controller.enabled = true;
            foreach (Renderer r in visuals) if (r != null) r.enabled = true;
            ResetWobble();
            Defeated = false; winding = false; fighting = false;
            RestoreHealth(); BeginFight();
        }

        public void Suspend() { fighting = false; winding = false; }

        float MoveSpeed => Type == Kind.Drone ? 1.65f : Type == Kind.Tear ? 2.3f : 1.85f;

        void Update()
        {
            if (!fighting || Defeated || Director == null || !Director.EncounterRunning(Room) || Time.timeScale == 0) return;
            Vector3 delta = Director.PlayerTransform.position - transform.position; delta.y = 0;
            float distance = delta.magnitude;
            Vector3 direction = distance > .01f ? delta.normalized : transform.rotation * Quaternion.Inverse(facingOffset) * Vector3.forward;
            if (winding)
            {
                if (Time.time >= strikeAt)
                {
                    winding = false;
                    if (IsRanged)
                        Director.FireEnemyBolt(transform.position + Vector3.up * (IsDrone ? 1.13f : 1f), lockedDirection, transform,
                            Type == Kind.SadShooter);
                    else if (distance <= 1.5f && Vector3.Dot(lockedDirection, direction) > -.1f)
                        Director.PlayerHealth.TakeDamage(1);
                    nextAttack = Time.time + (IsRanged ? 1.8f : 1.1f);
                }
                return;
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction) * facingOffset, 10 * Time.deltaTime);
            Vector3 move;
            if (IsRanged)
            {
                float approach = distance > 5.2f ? 1 : distance < 3.3f ? -.9f : 0;
                move = direction * approach + Vector3.Cross(direction, Vector3.up) * Mathf.Sin(Time.time * 1.1f + phaseOffset) * .6f;
            }
            else move = distance > 1.12f ? direction : Vector3.zero;
            if (move.sqrMagnitude > .01f) move = Steer(move.normalized) * MoveSpeed;
            Vector3 desired = Director.ClampToRoom(Room, transform.position + move * Time.deltaTime, .6f);
            controller.Move(desired - transform.position + Vector3.down * (3 * Time.deltaTime));
            if (Type == Kind.Tear) Wobble();
            if (Time.time >= nextAttack && distance < (IsRanged ? 7 : 1.3f))
            {
                winding = true; lockedDirection = direction;
                strikeAt = Time.time + (IsRanged ? .55f : .42f);
                Director.Telegraph(transform.position, direction, IsRanged, blue: Type == Kind.SadShooter);
            }
        }

        // Same squash-and-stretch as the boss's teardrops (Teardrop.cs). The model parts are scaled,
        // not this object, so the CharacterController keeps its size.
        void SetupWobble()
        {
            var parts = new System.Collections.Generic.List<Transform>();
            foreach (Transform child in transform)
                if (child.GetComponentInChildren<Renderer>() != null) parts.Add(child);
            wobbleParts = parts.ToArray();
            wobbleBase = new Vector3[wobbleParts.Length];
            for (int i = 0; i < wobbleParts.Length; i++) wobbleBase[i] = wobbleParts[i].localScale;
            wobbleSeed = Random.value * 10;
        }

        void Wobble()
        {
            float s = Mathf.Sin((Time.time + wobbleSeed) * 9) * .08f;
            for (int i = 0; i < wobbleParts.Length; i++)
            {
                if (wobbleParts[i] == null) continue;
                Vector3 b = wobbleBase[i];
                wobbleParts[i].localScale = new Vector3(b.x * (1 + s), b.y * (1 - s), b.z * (1 + s));
            }
        }

        void ResetWobble()
        {
            for (int i = 0; i < wobbleParts.Length; i++)
                if (wobbleParts[i] != null) wobbleParts[i].localScale = wobbleBase[i];
        }

        // The models' faces point along their own +Z. Prefabs are often turned 180 degrees inside a wrapper
        // (so they face the camera in the editor); work out which way the face points relative to this
        // object, so turning toward the player turns the face toward the player.
        Quaternion MeasureFacing()
        {
            foreach (var r in visuals)
            {
                if (r == null) continue;
                Vector3 local = transform.InverseTransformDirection(r.transform.forward);
                local.y = 0;
                if (local.sqrMagnitude < .01f) continue;
                return Quaternion.Inverse(Quaternion.LookRotation(local.normalized));
            }
            return Quaternion.identity;
        }

        bool Blocked(Vector3 direction)
        {
            foreach (var hit in Physics.SphereCastAll(transform.position + Vector3.up * .8f, .26f, direction, .85f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && hit.transform != transform
                    && !hit.transform.IsChildOf(Director.PlayerTransform) && hit.transform != Director.PlayerTransform)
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
            foreach (Renderer r in visuals) if (r != null) r.enabled = false;
            Director.EnemyDefeated(this);
        }
    }
}
