
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class NailThrower : MonoBehaviour
{
    [Header("Nail Settings")]
    [SerializeField] private NailBase nailPrefab;
    [SerializeField] private Transform throwPoint;
    [SerializeField] private PlayerStats playerStats;

    [Header("Throw Settings")]
    [SerializeField] private float throwSpeed = 20f;
    [SerializeField] private float fallbackAttackSpeed = 3f;

    [Header("Input Settings")]
    [SerializeField] private bool throwWithMouse = true;
    [SerializeField] private bool throwWithKey = true;

#if ENABLE_INPUT_SYSTEM
    [SerializeField] private Key throwKey = Key.F;
#elif ENABLE_LEGACY_INPUT_MANAGER
    [SerializeField] private KeyCode throwKey = KeyCode.F;
#endif

    [Header("Camera")]
    [SerializeField] private Camera playerCamera;

    private float nextThrowTime = 0f;
    private bool canThrow = true;

    private void Awake()
    {
        if (playerCamera == null)
            playerCamera = Camera.main;

        if (playerStats == null)
            playerStats = GetComponentInParent<PlayerStats>();
    }

    private void Update()
    {
        if (!canThrow)
            return;

        bool shouldThrow = false;
        Vector2 mousePosition = Vector2.zero;

#if ENABLE_INPUT_SYSTEM

        if (Mouse.current != null)
        {
            mousePosition =
                Mouse.current.position.ReadValue();

            if (throwWithMouse &&
                Mouse.current.leftButton.wasPressedThisFrame)
            {
                shouldThrow = true;
            }
        }

        if (throwWithKey &&
            Keyboard.current != null &&
            Keyboard.current[throwKey].wasPressedThisFrame)
        {
            shouldThrow = true;
        }

#elif ENABLE_LEGACY_INPUT_MANAGER

        mousePosition = Input.mousePosition;

        if (throwWithMouse && Input.GetMouseButtonDown(0))
            shouldThrow = true;

        if (throwWithKey && Input.GetKeyDown(throwKey))
            shouldThrow = true;

#endif

        if (shouldThrow)
            TryThrow(mousePosition);
    }

    private void TryThrow(Vector2 mousePosition)
    {
        if (nailPrefab == null ||
            throwPoint == null ||
            playerCamera == null)
            return;

        float attackSpeed = playerStats != null
            ? playerStats.AttackSpeed
            : fallbackAttackSpeed;

        attackSpeed = Mathf.Max(0.1f, attackSpeed);

        if (Time.time < nextThrowTime)
            return;

        Ray ray = playerCamera.ScreenPointToRay(
            new Vector3(
                mousePosition.x,
                mousePosition.y,
                0f));

        Plane aimPlane = new Plane(
            Vector3.up,
            throwPoint.position);

        if (!aimPlane.Raycast(ray, out float distance))
            return;

        Vector3 targetPosition = ray.GetPoint(distance);

        Vector3 throwDirection =
            targetPosition - throwPoint.position;

        throwDirection.y = 0f;

        if (throwDirection.sqrMagnitude < 0.0001f)
            return;

        throwDirection.Normalize();

        NailBase newNail = Instantiate(
            nailPrefab,
            throwPoint.position,
            Quaternion.LookRotation(throwDirection));

        // Apply nail size upgrades.
        if (playerStats != null)
        {
            newNail.transform.localScale *=
                playerStats.NailSizeMultiplier;
        }

        float bonusDamage = playerStats != null
            ? playerStats.BonusDamage
            : 0f;

        float damageMultiplier = playerStats != null
            ? playerStats.DamageMultiplier
            : 1f;

        // Apply the player's damage upgrades.
        newNail.Initialize(gameObject, bonusDamage);
        newNail.ApplyDamageMultiplier(damageMultiplier);

        // Throw the nail.
        Rigidbody nailRb =
            newNail.GetComponent<Rigidbody>();

        nailRb.linearVelocity =
            throwDirection * throwSpeed;

        // Attack speed determines the cooldown.
        nextThrowTime =
            Time.time + (1f / attackSpeed);
    }

    public void SetCanThrow(bool value)
    {
        canThrow = value;
    }

    public void EquipNail(NailBase newNail)
    {
        if (newNail != null)
            nailPrefab = newNail;
    }
}
