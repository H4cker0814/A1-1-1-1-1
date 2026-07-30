using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// First-person walker built on a CharacterController: mouse looks around,
/// WASD moves relative to the facing direction, gravity keeps the player on the
/// ground and the CharacterController stops it from walking through walls.
/// The camera is expected to be a child placed at eye height.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Tooltip("Camera placed at eye height (usually a child of this object).")]
    public Transform cameraTransform;

    public float walkSpeed = 3.2f;
    public float runSpeed = 6f;
    public float mouseSensitivity = 2.2f;
    public float gravity = -22f;
    public float jumpHeight = 1.1f;

    CharacterController cc;
    float pitch;
    float verticalVelocity;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
    }

    void OnEnable()
    {
        if (cameraTransform != null)
        {
            float x = cameraTransform.localEulerAngles.x;
            pitch = x > 180f ? x - 360f : x;
        }
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 mouseDelta = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
            float mx = mouseDelta.x * mouseSensitivity * 0.05f;
            float my = mouseDelta.y * mouseSensitivity * 0.05f;
            transform.Rotate(0f, mx, 0f);
            pitch = Mathf.Clamp(pitch - my, -85f, 85f);
            if (cameraTransform != null)
                cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        float h = keyboard == null ? 0f :
            (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        float v = keyboard == null ? 0f :
            (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        Vector3 wish = transform.right * h + transform.forward * v;
        if (wish.sqrMagnitude > 1f) wish.Normalize();

        bool sprinting = keyboard != null &&
            (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        float speed = sprinting ? runSpeed : walkSpeed;

        if (cc.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame && cc.isGrounded)
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = wish * speed + Vector3.up * verticalVelocity;
        cc.Move(velocity * Time.deltaTime);
    }
}
