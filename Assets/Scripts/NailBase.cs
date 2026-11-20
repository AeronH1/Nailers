
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public abstract class NailBase : MonoBehaviour, NailInterface
{
    [Header("Nail Stats")]
    [SerializeField] protected float baseDamage = 10f;

    [Header("Impact Settings")]
    [SerializeField] protected float lifetime = 5f;

    protected Rigidbody rb;
    protected GameObject owner;

    protected float Damage { get; private set; }

    private bool isActive = false;
    private bool hasImpacted = false;

    private readonly HashSet<Damageable> damagedEnemies =
        new HashSet<Damageable>();

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    public virtual void Initialize(
        GameObject nailOwner,
        float bonusDamage)
    {
        owner = nailOwner;

        // Basic damage plus additive upgrades.
        Damage = Mathf.Max(
            0f, baseDamage + bonusDamage);

        isActive = true;
    }

    // Called by the player to apply damage multipliers.
    public virtual void ApplyDamageMultiplier(float multiplier)
    {
        Damage *= Mathf.Max(0f, multiplier);
    }

    protected virtual void OnTriggerEnter(Collider other)
    {
        if (!isActive || hasImpacted || other.isTrigger)
            return;

        if (IsOwnerCollider(other))
            return;

        Damageable enemy =
            other.GetComponentInParent<Damageable>();

        if (enemy != null)
        {
            if (!damagedEnemies.Add(enemy))
                return;

            enemy.TakeDamage(Damage);
        }

        OnImpact(other, enemy);
    }

    protected virtual void OnImpact(
        Collider other,
        Damageable enemy)
    {
        if (enemy != null)
        {
            hasImpacted = true;
            Destroy(gameObject);
        }
        else
        {
            StickToSurface();
        }
    }

    protected virtual void StickToSurface()
    {
        hasImpacted = true;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;

        GetComponent<Collider>().enabled = false;

        // Countdown starts after hitting the wall.
        Destroy(gameObject, lifetime);
    }

    protected bool IsOwnerCollider(Collider other)
    {
        if (owner == null)
            return false;

        return other.transform == owner.transform ||
               other.transform.IsChildOf(owner.transform);
    }
}
