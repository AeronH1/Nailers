
using UnityEngine;

public enum UpgradeStat
{
    Health,
    Damage,
    AttackSpeed,
    NailSize
}

public enum UpgradeOperation
{
    Add,
    Multiply
}

public class StatUpgradeEffect : UpgradeEffect
{
    [Header("Stat Upgrade")]
    [SerializeField] private UpgradeStat stat;

    [SerializeField] private UpgradeOperation operation;

    [Min(0.01f)]
    [SerializeField] private float value = 1f;

    public void Configure(UpgradeStat upgradeStat, UpgradeOperation upgradeOperation, float amount)
    {
        stat = upgradeStat;
        operation = upgradeOperation;
        value = amount;
    }

    public override bool CanApply(
        PlayerStats player,
        NailThrower thrower)
    {
        return player != null &&
               value > 0f &&
               !float.IsNaN(value) &&
               !float.IsInfinity(value);
    }

    public override void Apply(
        PlayerStats player,
        NailThrower thrower)
    {
        player.ApplyStatChange(stat, operation, value);
    }
}
