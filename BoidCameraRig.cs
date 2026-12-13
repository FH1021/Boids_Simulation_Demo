using UnityEngine;

/// <summary>
/// Orbits the flock automatically. Right-drag takes manual control of yaw and pitch.
/// </summary>
public class BoidCameraRig : MonoBehaviour
{
    public float orbitRadius = 27f;
    public float orbitHeight = 8f;
    public float orbitSpeed = 4f;
    public float bobAmount = 1.4f;
    public float bobSpeed = 0.55f;
    public float dragSensitivity = 6f;

    private float autoAngle;
    private float yawOffset;
    private float pitchOffset;

    private void Start()
    {
        ApplyTransform();
    }

    private void Update()
    {
        if (Input.GetMouseButton(1))
        {
            yawOffset += Input.GetAxis("Mouse X") * dragSensitivity;
            pitchOffset -= Input.GetAxis("Mouse Y") * dragSensitivity * 0.7f;
            pitchOffset = Mathf.Clamp(pitchOffset, -35f, 55f);
        }
        else
        {
            autoAngle += Time.deltaTime * orbitSpeed;
        }

        ApplyTransform();
    }

    private void ApplyTransform()
    {
        float angle = (autoAngle + yawOffset) * Mathf.Deg2Rad;
        float height = orbitHeight + pitchOffset * 0.18f +
                       Mathf.Sin(Time.time * bobSpeed) * bobAmount;

        transform.position = new Vector3(
            Mathf.Sin(angle) * orbitRadius,
            height,
            -Mathf.Cos(angle) * orbitRadius
        );
        transform.LookAt(new Vector3(0f, 0.5f, 0f));
    }
}
