
using UnityEngine;

public class EquipNailEffect : UpgradeEffect
{
    [Header("Custom Nail")]
    [SerializeField] private NailBase nailPrefab;

    public override bool CanApply(
        PlayerStats player,
        NailThrower thrower)
    {
        return thrower != null && nailPrefab != null;
    }

    public override void Apply(
        PlayerStats player,
        NailThrower thrower)
    {
        thrower.EquipNail(nailPrefab);
    }
}
