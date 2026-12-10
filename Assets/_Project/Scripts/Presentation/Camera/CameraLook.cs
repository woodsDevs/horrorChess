using UnityEngine;
using UnityEngine.InputSystem;

// cameramoving script... Moving the mouse toward the edges of the screen
// turns the camera a little, like leaning your head to look around the table.
// The cursor stays free, so clicking on the board still works.
public class CameraLook : MonoBehaviour
{
    [Header("Limits (degrees)")]
    [SerializeField] float maxYaw = 12f;       // left / right
    [SerializeField] float maxPitchUp = 8f;
    [SerializeField] float maxPitchDown = 10f;

    [Header("Feel")]
    [SerializeField] float smoothing = 6f;     // higher = snappier
    [Range(0f, 0.6f)] [SerializeField] float deadZone = 0.6f; // center area where the camera stays still

    Quaternion startRotation;

    void Start()
    {
        startRotation = transform.localRotation;
    }

    void LateUpdate()
    {
        if (Mouse.current == null) return;

        // Mouse position as -1 to 1, where 0 is the center of the screen
        Vector2 mouse = Mouse.current.position.ReadValue();
        float x = Mathf.Clamp(mouse.x / Screen.width * 2f - 1f, -1f, 1f);
        float y = Mathf.Clamp(mouse.y / Screen.height * 2f - 1f, -1f, 1f);
        //dynamic deadzone, so it doesn't feel like the camera is "stuck" when you move the mouse slowly
        x = ApplyDeadZone(x);
        y = ApplyDeadZone(y);

        // In Unity a positive X rotation looks DOWN, so mouse up means a negative pitch
        float yaw = x * maxYaw;
        float pitch = -y * (y > 0f ? maxPitchUp : maxPitchDown);

        Quaternion target = startRotation * Quaternion.Euler(pitch, yaw, 0f);

        // Frame-rate independent smoothing
        float blend = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, target, blend);
    }

    // Ignores small movements near the center, then rescales so the motion starts smoothly
    float ApplyDeadZone(float value)
    {
        float amount = Mathf.Abs(value);
        if (amount < deadZone) return 0f;
        return Mathf.Sign(value) * (amount - deadZone) / (1f - deadZone);
    }
}