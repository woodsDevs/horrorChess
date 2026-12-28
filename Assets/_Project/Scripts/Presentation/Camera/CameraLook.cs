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

    [Header("Lean back (when looking up)")]
    // Offset in the camera's resting orientation: -Z is backward, +Y is up
    [SerializeField] Vector3 leanBackOffset = new Vector3(0f, 0.05f, -0.15f);
    [SerializeField] float leanSmoothing = 3f; // lower = slower, heavier body movement


    [Header("Feel")]
    [SerializeField] float smoothing = 6f;     // higher = snappier
    [Range(0f, 0.6f)] [SerializeField] float deadZone = 0.6f; // center area where the camera stays still

    Quaternion startRotation;
    Vector3 startPosition;
    Quaternion smoothedRotation; //look rotation before shake
    float lean;  
    float shakeStrength; // degrees
    float shakeDuration; // seconds
    float shakeTimeLeft;   // seconds
    [ContextMenu("Test shake")]
    void TestShake() => Shake(3f, 0.4f);

    void Start()
    {
        startRotation = transform.localRotation;
        smoothedRotation = startRotation;
        startPosition = transform.localPosition;
    }

    // Called when something big happens
    public void Shake(float strength, float duration)
    {
        shakeStrength = strength;
        shakeDuration = duration;
        shakeTimeLeft = duration;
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

        Quaternion target = startRotation * Quaternion.Euler(pitch, yaw, 0f); // finds target rotation based on mouse position and max angles

        // Frame-rate independent smoothing
        float blend = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
        smoothedRotation = Quaternion.Slerp(smoothedRotation, target, blend);

        // Lean back only when looking up (y > 0), eased so it starts and stops gently
        float targetLean = Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, y));
        float leanBlend = 1f - Mathf.Exp(-leanSmoothing * Time.deltaTime);
        lean = Mathf.Lerp(lean, targetLean, leanBlend);

        transform.localPosition = startPosition + startRotation * (leanBackOffset * lean);
        
        // The shake is added on top, so the smoothing doesn't swallow it
        transform.localRotation = smoothedRotation * GetShake();
    }

    Quaternion GetShake()
    {
        if (shakeTimeLeft <= 0f) return Quaternion.identity;

        shakeTimeLeft -= Time.unscaledDeltaTime; // keeps shaking even during a freeze-frame
        float amount = shakeStrength * Mathf.Clamp01(shakeTimeLeft / shakeDuration);
        return Quaternion.Euler(Random.Range(-amount, amount), Random.Range(-amount, amount), 0f);
    }

    // Ignores small movements near the center, then rescales so the motion starts smoothly
    float ApplyDeadZone(float value)
    {
        float amount = Mathf.Abs(value);
        if (amount < deadZone) return 0f;
        return Mathf.Sign(value) * (amount - deadZone) / (1f - deadZone);
    }

    public bool IsLookingAtOpponent()
    {
        return lean > 0.5f;
    }
}