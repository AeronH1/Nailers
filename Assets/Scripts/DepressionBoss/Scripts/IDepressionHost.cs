using UnityEngine;

namespace Nailers.Depression
{
    // What the shared Depression pieces (player controller, fired nails, teardrops) need from
    // whichever director is running the scene: the boss test or the full Depression level.
    public interface IDepressionHost
    {
        Transform PlayerTransform { get; }
        Damageable PlayerHealth { get; }
        // True while the boss fight is live (teardrops move only then).
        bool Running { get; }
        float GroundY { get; }
        // Keeps a teardrop inside the boss's room and outside the boss.
        Vector3 ClampToArena(Vector3 point);
        // Keeps the player inside the play area (walls already do this in the level).
        Vector3 KeepInArena(Vector3 point);
        void RemoveTear(Teardrop tear);
        void Fire(Vector3 shoulder, Vector3 muzzle, Vector3 direction);
        void RegisterHit();
        void PlayerFell();
    }
}
