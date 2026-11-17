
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

    // Called by the player before launching the nail.
    public virtual void Initialize(
        GameObject nailOwner,
        float damageMultiplier)
    {
        owner = nailOwner;

        Damage = baseDamage * Mathf.Max(0f, damageMultiplier);

        isActive = true;
    }

    protected virtual void OnTriggerEnter(Collider other)
    {
        if (!isActive || hasImpacted)
            return;

        if (other.isTrigger)
            return;

        // Ignore the player who threw the nail.
        if (IsOwnerCollider(other))
            return;

        // Check whether we hit an enemy.
        Damageable enemy =
            other.GetComponentInParent<Damageable>();

        if (enemy != null)
        {
            // Prevent damaging the same enemy twice.
            if (!damagedEnemies.Add(enemy))
                return;

            // Apply this nail's damage.
            enemy.TakeDamage(Damage);
        }

        OnImpact(other, enemy);
    }

    // Handles what happens after a collision.
    protected virtual void OnImpact(
        Collider other,
        Damageable enemy)
    {
        if (enemy != null)
        {
            // Enemy hit: destroy nail immediately.
            hasImpacted = true;
            Destroy(gameObject);
        }
        else
        {
            // Wall hit: stop the nail and start timer.
            StickToSurface();
        }
    }

    protected virtual void StickToSurface()
    {
        hasImpacted = true;

        // Stop movement.
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        // Freeze nail in place.
        rb.isKinematic = true;

        // Prevent additional collisions.
        GetComponent<Collider>().enabled = false;

        // Start the lifetime countdown.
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
