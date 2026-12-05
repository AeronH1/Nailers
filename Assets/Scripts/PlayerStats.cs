
using System;
using UnityEngine;

public class PlayerStats : MonoBehaviour
{
    public static PlayerStats Instance { get; private set; }

    [Header("Starting Player Stats")]
    [SerializeField] private float startingHealth = 4f;

    [SerializeField] private float startingBonusDamage = 0f;

    [SerializeField] private float startingDamageMultiplier = 1f;

    [SerializeField] private float startingAttackSpeed = 3f;

    [SerializeField] private float startingNailSize = 1f;

    [Header("Starting Currency")]
    [SerializeField] private int startingMoney = 0;

    public float MaxHealth { get; private set; }
    public float CurrentHealth { get; private set; }

    public float BonusDamage { get; private set; }
    public float DamageMultiplier { get; private set; }

    public float AttackSpeed { get; private set; }
    public float NailSizeMultiplier { get; private set; }

    public int TotalMoney { get; private set; }

    public event Action StatsChanged;
    private Damageable boundHealth;

    // The tutorial and the Personal upgrade system share one health authority.
    public void BindHealth(Damageable health)
    {
        if (boundHealth != null) boundHealth.HealthChanged -= SyncHealth;
        boundHealth = health;
        if (boundHealth == null) return;
        boundHealth.HealthChanged += SyncHealth;
        SyncHealth(boundHealth.CurrentHealth, boundHealth.MaxHealth);
    }

    private void SyncHealth(float current, float maximum)
    {
        CurrentHealth = current;
        MaxHealth = maximum;
        StatsChanged?.Invoke();
    }

    // Carried in from the previous level (RunProgress): coins, stat upgrades, max health and the
    // health the player finished on (at least 1).
    public void RestoreProgress(int money, float bonusDamage, float damageMultiplier,
        float attackSpeed, float nailSize, float maxHealth, float currentHealth)
    {
        TotalMoney = Mathf.Max(0, money);
        BonusDamage = Mathf.Max(0f, bonusDamage);
        DamageMultiplier = Mathf.Max(0.01f, damageMultiplier);
        AttackSpeed = Mathf.Max(0.1f, attackSpeed);
        NailSizeMultiplier = Mathf.Max(0.1f, nailSize);
        float health = Mathf.Max(1f, maxHealth);
        float current = Mathf.Clamp(currentHealth, 1f, health);
        if (boundHealth != null)
        {
            boundHealth.ConfigureHealth(health, current); // also syncs MaxHealth / CurrentHealth here
        }
        else
        {
            MaxHealth = health;
            CurrentHealth = current;
        }
        StatsChanged?.Invoke();
    }

    public void RestoreCheckpointMoney(int amount)
    {
        TotalMoney = Mathf.Max(0, amount);
        StatsChanged?.Invoke();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        MaxHealth = Mathf.Max(1f, startingHealth);
        CurrentHealth = MaxHealth;

        BonusDamage = Mathf.Max(0f, startingBonusDamage);
        DamageMultiplier =
            Mathf.Max(0.01f, startingDamageMultiplier);

        AttackSpeed = Mathf.Max(0.1f, startingAttackSpeed);
        NailSizeMultiplier =
            Mathf.Max(0.1f, startingNailSize);

        TotalMoney = Mathf.Max(0, startingMoney);
    }

    private void OnDestroy()
    {
        if (boundHealth != null) boundHealth.HealthChanged -= SyncHealth;
        if (Instance == this)
            Instance = null;
    }

    public void ApplyStatChange(
        UpgradeStat stat,
        UpgradeOperation operation,
        float value)
    {
        if (value <= 0f ||
            float.IsNaN(value) ||
            float.IsInfinity(value))
        {
            return;
        }

        switch (stat)
        {
            case UpgradeStat.Health:
                {
                    float newMax = Calculate(
                        MaxHealth, operation, value);

                    newMax = Mathf.Max(1f, newMax);

                    if (boundHealth != null)
                    {
                        boundHealth.SetMaximumHealth(newMax);
                        break;
                    }

                    // Preserve the amount of health missing.
                    float change = newMax - MaxHealth;

                    MaxHealth = newMax;
                    CurrentHealth = Mathf.Clamp(
                        CurrentHealth + change,
                        0f,
                        MaxHealth);

                    break;
                }

            case UpgradeStat.Damage:
                {
                    if (operation == UpgradeOperation.Add)
                    {
                        BonusDamage += value;
                    }
                    else
                    {
                        DamageMultiplier *= value;
                    }

                    break;
                }

            case UpgradeStat.AttackSpeed:
                {
                    AttackSpeed = Mathf.Max(
                        0.1f,
                        Calculate(
                            AttackSpeed, operation, value));

                    break;
                }

            case UpgradeStat.NailSize:
                {
                    NailSizeMultiplier = Mathf.Max(
                        0.1f,
                        Calculate(
                            NailSizeMultiplier,
                            operation,
                            value));

                    break;
                }
        }

        StatsChanged?.Invoke();
    }

    private float Calculate(
        float current,
        UpgradeOperation operation,
        float value)
    {
        if (operation == UpgradeOperation.Add)
            return current + value;

        return current * value;
    }

    public void AddMoney(int amount)
    {
        if (amount <= 0)
            return;

        TotalMoney += amount;
        StatsChanged?.Invoke();
    }

    public bool TrySpendMoney(int amount)
    {
        if (amount < 0 || TotalMoney < amount)
            return false;

        TotalMoney -= amount;
        StatsChanged?.Invoke();

        return true;
    }

    public void TakeDamage(float amount)
    {
        if (boundHealth != null)
        {
            boundHealth.TakeDamage(amount);
            return;
        }
        if (amount <= 0f || CurrentHealth <= 0f)
            return;

        CurrentHealth = Mathf.Max(
            0f, CurrentHealth - amount);

        StatsChanged?.Invoke();

        if (CurrentHealth <= 0f)
        {
            Debug.Log("Player died.");
            // Add your roguelite run-reset logic here.
        }
    }

    public void Heal(float amount)
    {
        if (boundHealth != null)
        {
            boundHealth.Heal(amount);
            return;
        }
        if (amount <= 0f || CurrentHealth <= 0f)
            return;

        CurrentHealth = Mathf.Min(
            MaxHealth, CurrentHealth + amount);

        StatsChanged?.Invoke();
    }
}
