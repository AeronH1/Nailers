
using System;
using UnityEngine;

public class Damageable : MonoBehaviour
{
    [Header("Health Settings")]
    [SerializeField] private float maxHealth = 4f;
    [SerializeField] private bool destroyOnDeath = true;

    private float currentHealth;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool Invulnerable { get; set; }
    public bool DestroyOnDeath { get => destroyOnDeath; set => destroyOnDeath = value; }
    public event Action<float, float> HealthChanged;
    public event Action Died;

    protected virtual void Awake()
    {
        currentHealth = maxHealth;
    }

    public void ConfigureHealth(float maximum)
    {
        maxHealth = Mathf.Max(1f, maximum);
        currentHealth = maxHealth;
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    // Sets both the maximum and the current health (e.g. health carried in from the previous level).
    public void ConfigureHealth(float maximum, float current)
    {
        maxHealth = Mathf.Max(1f, maximum);
        currentHealth = Mathf.Clamp(current, 1f, maxHealth);
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void RestoreHealth()
    {
        currentHealth = maxHealth;
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void Heal(float amount)
    {
        if (amount <= 0 || currentHealth <= 0) return;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void SetMaximumHealth(float maximum)
    {
        float missing = maxHealth - currentHealth;
        maxHealth = Mathf.Max(1, maximum);
        currentHealth = Mathf.Clamp(maxHealth - missing, 0, maxHealth);
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    // Called whenever an enemy is hit by a nail.
    public virtual void TakeDamage(float damage)
    {
        if (currentHealth <= 0f || damage <= 0f || Invulnerable)
            return;

        currentHealth -= damage;

        currentHealth = Mathf.Max(currentHealth, 0f);

        HealthChanged?.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0f)
        {
            Died?.Invoke();
            Die();
        }
    }

    // Called when health reaches zero.
    protected virtual void Die()
    {
        if (destroyOnDeath) Destroy(gameObject);
    }
}
