
using UnityEngine;

public abstract class UpgradeEffect : MonoBehaviour
{
    // Checks whether this effect can be applied.
    public abstract bool CanApply(
        PlayerStats player,
        NailThrower thrower);

    // Performs the upgrade's special effect.
    public abstract void Apply(
        PlayerStats player,
        NailThrower thrower);
}
