
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public abstract class NailBase : MonoBehaviour, NailInterface
{
    [Header("Nail Stats")]
    [SerializeField] protected float baseDamage = 10f;

    [Header("Lifetime Settings")]
    [SerializeField] protected float lifetime = 5f;
    [SerializeField] protected float maxFlightTime = 10f;

    protected Rigidbody rb;
    protected GameObject owner;

    protected float Damage { get; private set; }

    private bool isActive = false;
    private bool hasImpacted = false;

    private Coroutine flightCleanup;

    private readonly HashSet<Damageable> damagedEnemies =
        new HashSet<Damageable>();

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    // Called by the nail gun when a nail is created.
    public virtual void Initialize(
        GameObject nailOwner,
        float bonusDamage)
    {
        owner = nailOwner;

        Damage = Mathf.Max(
            0f,
            baseDamage + bonusDamage);

        isActive = true;

        // Safety cleanup for nails that miss everything.
        if (maxFlightTime > 0f)
        {
            flightCleanup =
                StartCoroutine(FlightCleanup());
        }
    }

    public virtual void ApplyDamageMultiplier(
        float multiplier)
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

    // Default behavior for basic nails.
    protected virtual void OnImpact(
        Collider other,
        Damageable enemy)
    {
        if (enemy != null)
        {
            hasImpacted = true;

            // Nail hits an enemy and disappears.
            Destroy(gameObject);
        }
        else
        {
            // Nail hits an environment object.
            StickToSurface();
        }
    }

    protected virtual void StickToSurface()
    {
        hasImpacted = true;

        // Cancel the flight cleanup timer.
        if (flightCleanup != null)
        {
            StopCoroutine(flightCleanup);
            flightCleanup = null;
        }

        // Stop the nail's physics movement.
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;

        // Prevent more collisions after sticking.
        GetComponent<Collider>().enabled = false;

        // Start the wall lifetime countdown.
        Destroy(gameObject, Mathf.Max(0f, lifetime));
    }

    // Remove missed nails after a safety timeout.
    private IEnumerator FlightCleanup()
    {
        yield return new WaitForSeconds(maxFlightTime);

        if (!hasImpacted)
        {
            Destroy(gameObject);
        }
    }

    protected bool IsOwnerCollider(Collider other)
    {
        if (owner == null)
            return false;

        return other.transform == owner.transform ||
               other.transform.IsChildOf(owner.transform);
    }
}
