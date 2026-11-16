using UnityEngine;

public interface NailInterface
{
    // Sets up the nail before it is thrown.
    void Initialize(UnityEngine.GameObject owner, float damageMultiplier);

    // Launches the nail in the specified direction.
    void Throw(UnityEngine.Vector3 direction, float speed);
}
