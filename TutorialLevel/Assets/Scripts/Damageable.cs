
using System.Diagnostics;
using UnityEngine;

public class Damageable : MonoBehaviour
{
    [Header("Health Settings")]
    [SerializeField] private float maxHealth;

    private float currentHealth;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;

    protected virtual void Awake()
    {
        currentHealth = maxHealth;
    }

    // Called whenever an enemy is hit by a nail.
    public virtual void TakeDamage(float damage)
    {
        if (currentHealth <= 0f || damage <= 0f)
            return;

        currentHealth -= damage;

        currentHealth = Mathf.Max(currentHealth, 0f);

        UnityEngine.Debug.Log(gameObject.name + " took " + damage + " damage.");

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    // Called when health reaches zero.
    protected virtual void Die()
    {
        Destroy(gameObject);
    }
}
