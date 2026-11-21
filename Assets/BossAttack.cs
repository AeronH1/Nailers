using UnityEngine;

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

    private float attackTimer;

    void Update()
    {
        if (player == null)
            return;

        attackTimer -= Time.deltaTime;

        Vector3 direction = player.position - transform.position;
        direction.y = 0f;

        float distance = direction.magnitude;

        // Move toward the player
        if (distance > attackDistance)
        {
            transform.position = Vector3.MoveTowards(
                transform.position,
                new Vector3(player.position.x, transform.position.y, player.position.z),
                moveSpeed * Time.deltaTime
            );

            if (direction != Vector3.zero)
            {
                transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 180f, 0f);
            }
        }
        // Attack when close enough
        else if (attackTimer <= 0f)
        {
            AttackPlayer();
            attackTimer = attackCooldown;
        }
    }

    void AttackPlayer()
    {
        shieldAnimator.Play("ShieldAttack", 0, 0f);

        Damageable playerHealth = player.GetComponent<Damageable>();

        if (playerHealth != null)
        {
            playerHealth.TakeDamage(damage);
            Debug.Log("Boss hit the player with the shield!");
        }
        else
        {
            Debug.LogWarning("The Player does not have a Damageable component.");
        }
    }
}