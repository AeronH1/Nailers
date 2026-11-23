public sealed class RestoreHealthEffect : UpgradeEffect
{
    public override bool CanApply(PlayerStats player, NailThrower thrower)
    {
        return player != null && player.CurrentHealth > 0 && player.CurrentHealth < player.MaxHealth;
    }
    public override void Apply(PlayerStats player, NailThrower thrower)
    {
        if (CanApply(player, thrower)) player.Heal(player.MaxHealth);
    }
}
