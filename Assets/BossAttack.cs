using System;
using UnityEngine;

// Original component name and serialized fields are preserved for BossTest.
public class BossAttack : MonoBehaviour
{
    public Transform player;
    public Animator shieldAnimator;
    [Header("Movement")]
    public float moveSpeed = 2f;
    public float attackDistance = 2f;
    [Header("Attack")]
    public float attackCooldown = 1.5f;
    public float damage = 1f;
    public float windupDuration = .65f;
    public float strikeDelay = .38f;
    public float recoveryDuration = .65f;
    [Header("Optional arena bounds")]
    public bool constrainToArena;
    public Vector2 xLimits = new Vector2(-5.4f, 5.4f);
    public Vector2 zLimits = new Vector2(2.1f, 16f);
    public bool Engaged { get; set; } = true;
    public bool IsWindingUp { get; private set; }
    public bool IsRecovering { get; private set; }
    public float WindupProgress => IsWindingUp ? Mathf.Clamp01(phaseTime / Mathf.Max(.01f, windupDuration)) : 0;
    public event Action WindupStarted;
    public event Action<bool> StrikeResolved;
    float cooldown, phaseTime;
    int phase;
    bool hasHit;
    Vector3 lockedDirection;
    CharacterController controller;
    Damageable selfHealth;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        selfHealth = GetComponent<Damageable>();
        if (shieldAnimator == null) shieldAnimator = GetComponentInChildren<Animator>();
    }
    void Update()
    {
        if (!Engaged || player == null || (selfHealth != null && selfHealth.CurrentHealth <= 0)) return;
        var playerHealth = player.GetComponent<Damageable>();
        if (playerHealth != null && playerHealth.CurrentHealth <= 0) return;
        cooldown -= Time.deltaTime;
        Vector3 direction = player.position - transform.position;
        direction.y = 0;
        if (phase != 0)
        {
            phaseTime += Time.deltaTime;
            if (phase == 1 && phaseTime >= windupDuration)
            {
                IsWindingUp = false;
                phase = 2; phaseTime = 0; hasHit = false;
                if (shieldAnimator != null && shieldAnimator.runtimeAnimatorController != null)
                    shieldAnimator.Play("ShieldAttack", 0, 0f);
            }
            else if (phase == 2)
            {
                if (!hasHit && phaseTime >= strikeDelay)
                {
                    hasHit = true;
                    Vector3 delta = player.position - transform.position; delta.y = 0;
                    bool hit = delta.magnitude <= attackDistance + .25f && Vector3.Dot(lockedDirection, delta.normalized) > -.1f;
                    bool accepted = hit && playerHealth != null && !playerHealth.Invulnerable;
                    if (accepted) playerHealth.TakeDamage(damage);
                    StrikeResolved?.Invoke(accepted);
                }
                if (phaseTime >= .78f) { phase = 3; phaseTime = 0; IsRecovering = true; }
            }
            else if (phase == 3 && phaseTime >= recoveryDuration)
            {
                phase = 0; phaseTime = 0; IsRecovering = false;
                cooldown = Mathf.Max(.1f, attackCooldown - recoveryDuration);
            }
            return;
        }
        if (direction.sqrMagnitude > .001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction) * Quaternion.Euler(0, 180, 0), 8 * Time.deltaTime);
        if (direction.magnitude > attackDistance)
        {
            Vector3 desired = transform.position + direction.normalized * (moveSpeed * Time.deltaTime);
            if (constrainToArena)
            {
                desired.x = Mathf.Clamp(desired.x, xLimits.x, xLimits.y);
                desired.z = Mathf.Clamp(desired.z, zLimits.x, zLimits.y);
            }
            Vector3 step = desired - transform.position;
            if (controller != null && controller.enabled) controller.Move(step + Vector3.down * (3 * Time.deltaTime));
            else transform.position = desired;
        }
        else if (cooldown <= 0)
        {
            lockedDirection = direction.sqrMagnitude > .001f ? direction.normalized : -transform.forward;
            phase = 1; phaseTime = 0; IsWindingUp = true;
            WindupStarted?.Invoke();
        }
    }
    public void ResetAttack()
    {
        phase = 0; phaseTime = 0; cooldown = .8f;
        IsWindingUp = false; IsRecovering = false;
        if (shieldAnimator != null && shieldAnimator.runtimeAnimatorController != null)
        {
            shieldAnimator.Rebind();
            shieldAnimator.Update(0);
        }
    }
}
