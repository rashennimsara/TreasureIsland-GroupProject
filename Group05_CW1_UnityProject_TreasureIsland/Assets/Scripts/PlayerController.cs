using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public float walkSpeed = 2f;
    public float turnSpeed = 12f;
    public float crouchSpeed = 1f;
    public float jumpHeight = 1.2f;
    public float mouseSensitivity = 0.1f;
    public float cameraDistance = 6f;
    public float minPitch = -10f;
    public float maxPitch = 60f;
    float yaw, pitch = 20f;

    CharacterController controller;
    Animator animator;
    float fall;
    bool crouching;
    float attackTime;
    const float AttackLength = 0.6f;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        yaw = transform.eulerAngles.y;
        LockCursor(true);
    }

    void Update()
    {
        // WASD is relative to where the camera is looking
        Vector3 input = Quaternion.Euler(0f, yaw, 0f) * ReadInput().normalized;

        if (input != Vector3.zero)
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(input), turnSpeed * Time.deltaTime);

        bool grounded = controller.isGrounded;
        if (grounded && fall < 0f) fall = -2f;

        // Hold C to crouch; stay down if something is overhead
        bool wantsCrouch = grounded && CrouchHeld();
        if (crouching && !wantsCrouch && Physics.SphereCast(transform.position + Vector3.up,
                0.35f, Vector3.up, out _, 0.6f))
            wantsCrouch = true;
        crouching = wantsCrouch;
        controller.height = crouching ? 1.5f : 1.9f;
        controller.center = Vector3.up * (controller.height / 2f);

        if (grounded && !crouching && JumpPressed())
        {
            fall = Mathf.Sqrt(2f * 20f * jumpHeight);
            if (animator) animator.SetTrigger("Jump");
        }

        fall -= 20f * Time.deltaTime;
        float speed = crouching ? crouchSpeed : walkSpeed;
        controller.Move((input * speed + Vector3.up * fall) * Time.deltaTime);

        // Left click or Enter swings the sword
        attackTime -= Time.deltaTime;
        if (animator && attackTime <= 0f && AttackPressed())
        {
            attackTime = AttackLength;
            animator.Play("Attack", 1, 0f);
        }

        if (animator)
        {
            animator.SetLayerWeight(1, attackTime > 0f ? 1f : 0f);
            animator.SetFloat("Speed", input.magnitude, 0.1f, Time.deltaTime);
            animator.SetBool("Crouch", crouching);
            animator.SetBool("Grounded", controller.isGrounded);
        }
    }

    bool AttackPressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return (Cursor.lockState == CursorLockMode.Locked && ClickPressed())
            || (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame);
#else
        return (Cursor.lockState == CursorLockMode.Locked && ClickPressed())
            || Input.GetKeyDown(KeyCode.Return);
#endif
    }

    bool JumpPressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Space);
#endif
    }

    bool CrouchHeld()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Keyboard.current != null && Keyboard.current.cKey.isPressed;
#else
        return Input.GetKey(KeyCode.C);
#endif
    }

    Vector3 ReadInput()
    {
        Vector3 v = Vector3.zero;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        Keyboard k = Keyboard.current;
        if (k == null) return v;
        if (k.wKey.isPressed) v.z += 1;
        if (k.sKey.isPressed) v.z -= 1;
        if (k.dKey.isPressed) v.x += 1;
        if (k.aKey.isPressed) v.x -= 1;
#else
        if (Input.GetKey(KeyCode.W)) v.z += 1;
        if (Input.GetKey(KeyCode.S)) v.z -= 1;
        if (Input.GetKey(KeyCode.D)) v.x += 1;
        if (Input.GetKey(KeyCode.A)) v.x -= 1;
#endif
        return v;
    }

    void LateUpdate()
    {
        // Esc frees the mouse, clicking the game locks it again
        if (EscapePressed()) LockCursor(false);
        else if (ClickPressed()) LockCursor(true);

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 look = MouseDelta() * mouseSensitivity;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
        }

        Camera cam = Camera.main;
        if (!cam) return;
        Vector3 target = transform.position + Vector3.up * 1.4f;
        Vector3 back = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;

        // Pull the camera closer if terrain or an object is in the way
        float distance = cameraDistance;
        if (Physics.SphereCast(target, 0.2f, back, out RaycastHit hit, cameraDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            distance = hit.distance;

        cam.transform.position = target + back * distance;
        cam.transform.LookAt(target);
    }

    static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    Vector2 MouseDelta()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#else
        return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 20f;
#endif
    }

    bool ClickPressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }
}
