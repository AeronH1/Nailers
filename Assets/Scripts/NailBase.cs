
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

    private bool hasBeenThrown = false;
    private bool hasImpacted = false;

    // Prevents a nail from damaging the same enemy
    // multiple times if it has multiple colliders.
    private readonly HashSet<Damageable> damagedEnemies =
        new HashSet<Damageable>();

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    public virtual void Initialize(
        GameObject nailOwner,
        float damageMultiplier)
    {
        owner = nailOwner;

        Damage = baseDamage * Mathf.Max(0f, damageMultiplier);
    }

    public virtual void Throw(Vector3 direction, float speed)
    {
        if (hasBeenThrown || direction.sqrMagnitude < 0.0001f)
            return;

        hasBeenThrown = true;

        direction.Normalize();

        transform.rotation = Quaternion.LookRotation(direction);

        rb.AddForce(
            direction * speed,
            ForceMode.VelocityChange
        );

        // The nail's lifetime no longer starts here.
        // It starts only after hitting a surface.
    }

    protected virtual void OnTriggerEnter(Collider other)
    {
        if (!hasBeenThrown || hasImpacted)
            return;

        if (other.isTrigger)
            return;

        // Prevent hitting the player who threw the nail.
        if (IsOwnerCollider(other))
            return;

        Damageable enemy =
            other.GetComponentInParent<Damageable>();

        if (enemy != null)
        {
            // Prevent damaging the same enemy twice.
            if (!damagedEnemies.Add(enemy))
                return;

            enemy.TakeDamage(Damage);
        }

        OnImpact(other, enemy);
    }

    // Determines what happens when the nail hits something.
    protected virtual void OnImpact(
        Collider other,
        Damageable enemy)
    {
        if (enemy != null)
        {
            // Nail hit an enemy.
            // Destroy it immediately.
            hasImpacted = true;
            Destroy(gameObject);
        }
        else
        {
            // Nail hit a wall or another solid object.
            StickToSurface();
        }
    }

    // Stops the nail and starts its lifetime countdown.
    protected virtual void StickToSurface()
    {
        hasImpacted = true;

        // Stop all movement.
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        // Freeze the Rigidbody in place.
        rb.isKinematic = true;

        // Disable collision detection so it cannot
        // hit anything else while stuck.
        GetComponent<Collider>().enabled = false;

        // Start countdown only after hitting a surface.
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
