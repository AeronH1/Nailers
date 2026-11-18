
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class NailThrower : MonoBehaviour
{
    [Header("Nail Settings")]
    [SerializeField] private NailBase nailPrefab;
    [SerializeField] private Transform throwPoint;

    [Header("Throw Settings")]
    [SerializeField] private float throwSpeed = 20f;
    [SerializeField] private float throwCooldown = 0.35f;
    [SerializeField] private float damageMultiplier = 1f;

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

    private void Awake()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }
    }

    private void Update()
    {
        bool shouldThrow = false;
        Vector2 mousePosition = Vector2.zero;

#if ENABLE_INPUT_SYSTEM

        // New Unity Input System.
        if (Mouse.current != null)
        {
            mousePosition = Mouse.current.position.ReadValue();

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

        // Legacy Unity Input Manager.
        mousePosition = Input.mousePosition;

        if (throwWithMouse && Input.GetMouseButtonDown(0))
        {
            shouldThrow = true;
        }

        if (throwWithKey && Input.GetKeyDown(throwKey))
        {
            shouldThrow = true;
        }

#endif

        if (shouldThrow)
        {
            TryThrow(mousePosition);
        }
    }

    private void TryThrow(Vector2 mousePosition)
    {
        // Make sure the player has a nail equipped.
        if (nailPrefab == null || throwPoint == null)
            return;

        if (playerCamera == null)
            return;

        // Check attack cooldown.
        if (Time.time < nextThrowTime)
            return;

        // Create a ray from the camera through the cursor.
        Ray ray = playerCamera.ScreenPointToRay(
            new Vector3(mousePosition.x, mousePosition.y, 0f)
        );

        // Project the mouse position onto a horizontal
        // plane at the height of the nail.
        Plane aimPlane = new Plane(
            Vector3.up,
            throwPoint.position
        );

        if (!aimPlane.Raycast(ray, out float distance))
            return;

        Vector3 targetPosition = ray.GetPoint(distance);

        // Calculate direction toward mouse.
        Vector3 throwDirection =
            targetPosition - throwPoint.position;

        // Keep the nail traveling horizontally.
        throwDirection.y = 0f;

        if (throwDirection.sqrMagnitude < 0.0001f)
            return;

        throwDirection.Normalize();

        // Create the nail.
        NailBase newNail = Instantiate(
            nailPrefab,
            throwPoint.position,
            Quaternion.LookRotation(throwDirection)
        );

        // Initialize nail damage and owner.
        newNail.Initialize(gameObject, damageMultiplier);

        // Get the nail's Rigidbody.
        Rigidbody nailRb = newNail.GetComponent<Rigidbody>();

        // THE PLAYER THROWS THE NAIL HERE!
        nailRb.linearVelocity = throwDirection * throwSpeed;

        // Start attack cooldown.
        nextThrowTime = Time.time + throwCooldown;
    }

    // Allows future upgrades to change equipped nails.
    public void EquipNail(NailBase newNail)
    {
        if (newNail != null)
        {
            nailPrefab = newNail;
        }
    }

    // Allows upgrades to increase nail damage.
    public void SetDamageMultiplier(float multiplier)
    {
        damageMultiplier = Mathf.Max(0f, multiplier);
    }
}
