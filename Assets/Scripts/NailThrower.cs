
using UnityEngine;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class NailThrower : MonoBehaviour
{
    [Header("Nail Gun Settings")]
    [SerializeField] private NailBase nailPrefab;
    [SerializeField] private Transform throwPoint;
    [SerializeField] private PlayerStats playerStats;

    [Header("Firing Settings")]
    [SerializeField] private float throwSpeed = 40f;
    [SerializeField] private float fallbackAttackSpeed = 3f;

    // True: hold button to fire continuously.
    // False: fire only when button is pressed.
    [SerializeField] private bool automaticFire = true;

    [Header("Input Settings")]
    [SerializeField] private bool throwWithMouse = true;
    [SerializeField] private bool throwWithKey = false;

#if ENABLE_INPUT_SYSTEM
    [SerializeField] private Key throwKey = Key.F;
#elif ENABLE_LEGACY_INPUT_MANAGER
    [SerializeField] private KeyCode throwKey = KeyCode.F;
#endif

    [Header("Camera")]
    [SerializeField] private Camera playerCamera;

    [Header("Optional Gun Effects")]
    [SerializeField] private GameObject muzzleFlashPrefab;
    [SerializeField] private float muzzleFlashLifetime = 0.2f;
    [SerializeField] private AudioSource gunAudioSource;
    [SerializeField] private AudioClip firingSound;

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

        bool shouldFire = false;
        Vector2 mousePosition = Vector2.zero;

#if ENABLE_INPUT_SYSTEM

        if (Mouse.current != null)
        {
            mousePosition =
                Mouse.current.position.ReadValue();

            if (throwWithMouse)
            {
                if (automaticFire)
                {
                    shouldFire =
                        Mouse.current.leftButton.isPressed;
                }
                else
                {
                    shouldFire =
                        Mouse.current.leftButton.wasPressedThisFrame;
                }
            }
        }

        if (throwWithKey && Keyboard.current != null)
        {
            if (automaticFire)
            {
                shouldFire |=
                    Keyboard.current[throwKey].isPressed;
            }
            else
            {
                shouldFire |=
                    Keyboard.current[throwKey].wasPressedThisFrame;
            }
        }

#elif ENABLE_LEGACY_INPUT_MANAGER

        mousePosition = Input.mousePosition;

        if (throwWithMouse)
        {
            shouldFire = automaticFire
                ? Input.GetMouseButton(0)
                : Input.GetMouseButtonDown(0);
        }

        if (throwWithKey)
        {
            shouldFire |= automaticFire
                ? Input.GetKey(throwKey)
                : Input.GetKeyDown(throwKey);
        }

#endif

        if (!shouldFire)
            return;

        // Prevent shooting when clicking shop/menu UI.
        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        Fire(mousePosition);
    }

    // The nail gun fires a projectile.
    private void Fire(Vector2 mousePosition)
    {
        if (nailPrefab == null ||
            throwPoint == null ||
            playerCamera == null)
        {
            return;
        }

        // Use the player's current attack speed.
        float attackSpeed = playerStats != null
            ? playerStats.AttackSpeed
            : fallbackAttackSpeed;

        attackSpeed = Mathf.Max(0.1f, attackSpeed);

        // Check firing cooldown.
        if (Time.time < nextThrowTime)
            return;

        // Determine where the mouse is aiming.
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

        Vector3 targetPosition =
            ray.GetPoint(distance);

        // Calculate direction from muzzle to cursor.
        Vector3 fireDirection =
            targetPosition - throwPoint.position;

        fireDirection.y = 0f;

        if (fireDirection.sqrMagnitude < 0.0001f)
            return;

        fireDirection.Normalize();

        // Create nail at the gun's muzzle.
        Quaternion nailRotation =
        Quaternion.LookRotation(fireDirection) *
        Quaternion.Euler(0f, 180f, 0f);

        NailBase newNail = Instantiate(
            nailPrefab,
            throwPoint.position,
            nailRotation);

        // Apply nail-size upgrades.
        if (playerStats != null)
        {
            newNail.transform.localScale *=
                playerStats.NailSizeMultiplier;
        }

        // Get the player's damage upgrades.
        float bonusDamage = playerStats != null
            ? playerStats.BonusDamage
            : 0f;

        float damageMultiplier = playerStats != null
            ? playerStats.DamageMultiplier
            : 1f;

        // Initialize nail damage.
        newNail.Initialize(gameObject, bonusDamage);

        newNail.ApplyDamageMultiplier(
            damageMultiplier);

        // Launch the projectile from the nail gun.
        Rigidbody nailRb =
            newNail.GetComponent<Rigidbody>();

        nailRb.linearVelocity =
            fireDirection * throwSpeed;

        // Optional muzzle flash.
        if (muzzleFlashPrefab != null)
        {
            GameObject flash = Instantiate(
                muzzleFlashPrefab,
                throwPoint.position,
                Quaternion.LookRotation(fireDirection));

            Destroy(
                flash,
                Mathf.Max(0.01f, muzzleFlashLifetime));
        }

        // Optional firing sound.
        if (gunAudioSource != null &&
            firingSound != null)
        {
            gunAudioSource.PlayOneShot(firingSound);
        }

        // Determine when the gun can fire again.
        nextThrowTime =
            Time.time + (1f / attackSpeed);
    }

    // Allows the shop to disable firing.
    public void SetCanThrow(bool value)
    {
        canThrow = value;
    }

    // Equips a different nail type.
    public void EquipNail(NailBase newNail)
    {
        if (newNail != null)
            nailPrefab = newNail;
    }

    // Optional method for changing firing mode.
    public void SetAutomaticFire(bool value)
    {
        automaticFire = value;
    }
}
