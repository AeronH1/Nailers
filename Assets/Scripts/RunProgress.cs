using System.Collections.Generic;
using UnityEngine;

// What the player carries from one level to the next during a playthrough: coins, health (current and
// max), stat upgrades (bonus damage, damage multiplier, attack speed, nail size) and which one-time upgrades
// they've bought (so the next shop shows them as "Bought" instead of selling them again).
//   - a level saves it when the player finishes (Level 1 -> the Anger level)
//   - the next level applies it when it starts (and again if the player restarts that level with R)
//   - the tutorial clears it, so a playthrough starts fresh after the tutorial
// It lives only while the game runs (nothing is written to disk) and is emptied each time Play starts.
public static class RunProgress
{
    public static bool HasData { get; private set; }
    public static int Money { get; private set; }
    public static float BonusDamage { get; private set; }
    public static float DamageMultiplier { get; private set; } = 1f;
    public static float AttackSpeed { get; private set; } = 3f;
    public static float NailSize { get; private set; } = 1f;
    public static float MaxHealth { get; private set; } = 4f;
    public static float CurrentHealth { get; private set; } = 4f;
    static readonly HashSet<string> bought = new HashSet<string>();

    // Play mode may skip the domain reload, so empty it explicitly every time Play starts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => Clear();

    public static void Clear()
    {
        HasData = false;
        Money = 0; BonusDamage = 0; DamageMultiplier = 1; AttackSpeed = 3; NailSize = 1; MaxHealth = 4; CurrentHealth = 4;
        bought.Clear();
    }

    // Remember the player's stats and every one-time upgrade bought in this level's shop.
    public static void Save(PlayerStats stats, IEnumerable<Upgrade> shopUpgrades)
    {
        if (stats == null) return;
        Money = stats.TotalMoney;
        BonusDamage = stats.BonusDamage;
        DamageMultiplier = stats.DamageMultiplier;
        AttackSpeed = stats.AttackSpeed;
        NailSize = stats.NailSizeMultiplier;
        MaxHealth = stats.MaxHealth;
        CurrentHealth = stats.CurrentHealth;
        if (shopUpgrades != null)
            foreach (var u in shopUpgrades)
                if (u != null && u.HasBeenPurchased && !u.Repeatable) bought.Add(u.UpgradeName);
        HasData = true;
    }

    // Give a level's fresh PlayerStats what the player carried in, and mark the one-time upgrades they
    // already own as bought in this level's shop. Does nothing at the start of a playthrough.
    public static void Apply(PlayerStats stats, params Upgrade[] shopUpgrades)
    {
        if (!HasData || stats == null) return;
        stats.RestoreProgress(Money, BonusDamage, DamageMultiplier, AttackSpeed, NailSize, MaxHealth, CurrentHealth);
        if (shopUpgrades != null)
            foreach (var u in shopUpgrades)
                if (u != null && bought.Contains(u.UpgradeName)) u.MarkPurchased();
    }
}
