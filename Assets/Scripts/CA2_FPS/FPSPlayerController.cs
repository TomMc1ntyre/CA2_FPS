using UnityEngine;
using UnityEngine.InputSystem;

// CA2: First person player controller.
// Builds on the class PlayerBehaviour (Chapters 7 and 8):
//  - still reads the keyboard and mouse with the new Input System (Keyboard.current / Mouse.current)
//  - still jumps only when grounded
//  - but now uses a Character Controller (collision-aware movement, no Rigidbody physics)
//    and a camera at head height with mouse look, so the game is first person.
[RequireComponent(typeof(CharacterController))]
public class FPSPlayerController : MonoBehaviour
{
    [Header("References")]
    public Transform PlayerCamera;          // the camera is a child of the player at head height

    [Header("Movement")]
    public float WalkSpeed = 5f;
    public float SprintSpeed = 8.5f;        // optional extension: hold Left Shift to sprint
    public float JumpHeight = 1.2f;
    public float Gravity = -20f;

    [Header("Mouse look")]
    public float MouseSensitivity = 0.12f;
    public float MaxLookAngle = 85f;        // clamp so the player cannot look upside down

    private CharacterController _controller;
    private Vector3 _velocity;              // only the y (falling / jumping) part is used
    private float _pitch;                   // current up/down camera angle

    void Start()
    {
        _controller = GetComponent<CharacterController>();
    }

    void Update()
    {
        // nothing moves while the game is paused or a menu is open
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
            return;

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;   // defensive programming

        Look(mouse);
        Move(kb);
    }

    // Mouse look: rotate the whole body left/right, and only the camera up/down.
    void Look(Mouse mouse)
    {
        Vector2 delta = mouse.delta.ReadValue() * MouseSensitivity;

        transform.Rotate(Vector3.up * delta.x);

        _pitch -= delta.y;
        _pitch = Mathf.Clamp(_pitch, -MaxLookAngle, MaxLookAngle);
        PlayerCamera.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
    }

    // WASD movement relative to where the player is facing, plus jumping and gravity.
    void Move(Keyboard kb)
    {
        Vector2 input = Vector2.zero;
        if (kb.wKey.isPressed) input.y += 1;
        if (kb.sKey.isPressed) input.y -= 1;
        if (kb.dKey.isPressed) input.x += 1;
        if (kb.aKey.isPressed) input.x -= 1;
        input = Vector2.ClampMagnitude(input, 1f);  // diagonal is not faster

        float speed = kb.leftShiftKey.isPressed ? SprintSpeed : WalkSpeed;
        Vector3 move = (transform.forward * input.y + transform.right * input.x) * speed;

        // keep the player stuck to the ground when standing on it
        if (_controller.isGrounded && _velocity.y < 0f)
            _velocity.y = -2f;

        // jump: v = sqrt(h * -2 * g)
        if (_controller.isGrounded && kb.spaceKey.wasPressedThisFrame)
            _velocity.y = Mathf.Sqrt(JumpHeight * -2f * Gravity);

        _velocity.y += Gravity * Time.deltaTime;

        _controller.Move((move + Vector3.up * _velocity.y) * Time.deltaTime);
    }
}
