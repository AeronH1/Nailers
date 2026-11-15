using UnityEngine;

public class HadesCamera : MonoBehaviour
{
    public Transform target;

    [Header("Camera Position")]
    public Vector3 offset = new Vector3(8f, 10f, -8f);

    [Header("Movement")]
    public float followSpeed = 8f;

    void LateUpdate()
    {
        if (target == null)
            return;

        // Move toward the player while keeping the fixed corner angle
        Vector3 desiredPosition = target.position + offset;

        transform.position = Vector3.Lerp(
            transform.position,
            desiredPosition,
            followSpeed * Time.deltaTime
        );

        // Look toward the player's position
        transform.LookAt(target.position);
    }
}