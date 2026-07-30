using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// First-person free roaming: WASD to move, mouse to look around,
/// Shift to sprint, Space/E-Q for up-down flight. Stays above the ground.
/// </summary>
public class FreeRoamController : MonoBehaviour
{
    [Range(1f, 20f)] public float speed = 6f;
    public float sprintMultiplier = 2.2f;
    public float mouseSensitivity = 2.4f;
    public float minHeightAboveGround = 1.2f;
    public float smoothTime = 0.08f;

    float yaw;
    float pitch;
    Vector3 velocity;
    Vector3 velocitySmooth;

    void OnEnable()
    {
        Vector3 e = transform.eulerAngles;
        yaw = e.y;
        pitch = e.x > 180f ? e.x - 360f : e.x;
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool looking = Cursor.lockState == CursorLockMode.Locked;

        if (looking)
        {
            Vector2 mouseDelta = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
            yaw += mouseDelta.x * mouseSensitivity * 0.05f;
            pitch -= mouseDelta.y * mouseSensitivity * 0.05f;
            pitch = Mathf.Clamp(pitch, -85f, 85f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        float h = keyboard == null ? 0f :
            (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        float v = keyboard == null ? 0f :
            (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        float up = 0f;
        if (keyboard != null && (keyboard.eKey.isPressed || keyboard.spaceKey.isPressed)) up += 1f;
        if (keyboard != null && (keyboard.qKey.isPressed || keyboard.leftCtrlKey.isPressed)) up -= 1f;

        Vector3 wish = (transform.right * h + transform.forward * v + Vector3.up * up);
        if (wish.sqrMagnitude > 1f) wish.Normalize();

        bool sprinting = keyboard != null &&
            (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        float targetSpeed = speed * (sprinting ? sprintMultiplier : 1f);
        velocity = Vector3.SmoothDamp(velocity, wish * targetSpeed, ref velocitySmooth, smoothTime);
        Vector3 pos = transform.position + velocity * Time.deltaTime;

        // keep the camera above the terrain / props
        RaycastHit hit;
        if (Physics.Raycast(pos + Vector3.up * 50f, Vector3.down, out hit, 200f))
        {
            float floor = hit.point.y + minHeightAboveGround;
            if (pos.y < floor) pos.y = floor;
        }

        transform.position = pos;
    }
}
