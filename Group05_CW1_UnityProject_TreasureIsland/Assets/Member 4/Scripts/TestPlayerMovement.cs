using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
public class TestPlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 5f;
    public float turnSpeed = 10f;
    public float airControl = 0.6f;
    public Transform cameraTransform;

    [Tooltip("OFF = A/D move left/right (strafe). ON = character turns toward the walking direction (old behaviour).")]
    public bool rotateToMoveDirection = false;

    [Header("Jumping")]
    public float jumpSpeed = 6f;
    public float groundCheckDistance = 0.2f;
    public float coyoteTime = 0.12f;
    public float jumpBufferTime = 0.15f;

    [Header("Crouch")]
    [Range(0.3f, 1f)] public float crouchHeightMultiplier = 0.5f;
    [Range(0.1f, 1f)] public float crouchSpeedMultiplier = 0.5f;

    [Header("Animation")]
    public Animator anim;

    private Rigidbody rb;
    private CapsuleCollider capsule;
    private Vector2 moveInput;

    private float lastGroundedTime = -100f;
    private float lastJumpPressedTime = -100f;
    private float jumpLockoutUntil = -100f;

    // Crouch
    private bool wantsCrouch;
    private bool isCrouching;
    private float standingHeight;
    private Vector3 standingCenter;
    private bool hasCrouchParam;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();

        standingHeight = capsule.height;
        standingCenter = capsule.center;

        // Automatically finds the Animator on TestPlayer or any child object inside it
        if (anim == null)
        {
            anim = GetComponentInChildren<Animator>();
        }

        // Only use the crouch animator bool if it exists
        if (anim != null)
        {
            foreach (AnimatorControllerParameter p in anim.parameters)
            {
                if (p.name == "isCrouching" && p.type == AnimatorControllerParameterType.Bool)
                {
                    hasCrouchParam = true;
                    break;
                }
            }
        }

        rb.useGravity = true;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            moveInput = Vector2.zero;
            wantsCrouch = false;
            return;
        }

        float x = 0f;
        float y = 0f;

        if (keyboard.aKey.isPressed) x -= 1f;
        if (keyboard.dKey.isPressed) x += 1f;
        if (keyboard.wKey.isPressed) y += 1f;
        if (keyboard.sKey.isPressed) y -= 1f;

        moveInput = new Vector2(x, y).normalized;

        // Hold C to crouch
        wantsCrouch = keyboard.cKey.isPressed;

        // --- ANIMATION TRIGGERS ---
        if (anim != null)
        {
            bool isMoving = moveInput.sqrMagnitude > 0.01f;

            // 1. Trigger Walk / Stand
            anim.SetBool("isWalking", isMoving);

            if (hasCrouchParam)
            {
                anim.SetBool("isCrouching", isCrouching);
            }

            // 2. Press Z to toggle Sleep
            if (keyboard.zKey.wasPressedThisFrame)
            {
                bool currentlySleeping = anim.GetBool("isSleeping");
                anim.SetBool("isSleeping", !currentlySleeping);
            }

            // 3. Automatically wake up if the player starts walking or jumps
            if (isMoving || keyboard.spaceKey.wasPressedThisFrame)
            {
                anim.SetBool("isSleeping", false);
            }
        }

        if (keyboard.spaceKey.wasPressedThisFrame)
        {
            lastJumpPressedTime = Time.time;
            Debug.Log("Space pressed");
        }
    }

    private void FixedUpdate()
    {
        HandleCrouch();

        bool grounded =
            Time.time >= jumpLockoutUntil && CheckGrounded();

        if (grounded)
        {
            lastGroundedTime = Time.time;
        }

        bool canJump =
            Time.time - lastGroundedTime <= coyoteTime;

        Vector3 forward = Vector3.forward;
        Vector3 right = Vector3.right;

        if (cameraTransform != null)
        {
            forward = cameraTransform.forward;
            right = cameraTransform.right;

            forward.y = 0f;
            right.y = 0f;

            forward.Normalize();
            right.Normalize();
        }

        Vector3 moveDirection =
            forward * moveInput.y + right * moveInput.x;

        moveDirection = Vector3.ClampMagnitude(
            moveDirection, 1f
        );

        // ROTATION
        if (rotateToMoveDirection)
        {
            // Old behaviour: turn toward the walking direction
            if (moveDirection.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    targetRotation,
                    turnSpeed * Time.fixedDeltaTime
                );
            }
        }
        else if (cameraTransform != null && forward.sqrMagnitude > 0.01f)
        {
            // Always face the camera's forward direction,
            // so A/D move left/right instead of turning the character
            Quaternion targetRotation = Quaternion.LookRotation(forward);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                turnSpeed * Time.fixedDeltaTime
            );
        }

        float speed = grounded
            ? moveSpeed
            : moveSpeed * airControl;

        if (isCrouching)
        {
            speed *= crouchSpeedMultiplier;
        }

        Vector3 velocity = rb.linearVelocity;

        velocity.x = moveDirection.x * speed;
        velocity.z = moveDirection.z * speed;

        bool jumpRequested =
            Time.time - lastJumpPressedTime <= jumpBufferTime;

        if (jumpRequested && canJump)
        {
            velocity.y = jumpSpeed;

            lastJumpPressedTime = -100f;
            lastGroundedTime = -100f;

            jumpLockoutUntil = Time.time + 0.15f;

            Debug.Log("Player jumped!");
        }

        rb.linearVelocity = velocity;
    }

    // ---------------- CROUCH ----------------
    private void HandleCrouch()
    {
        if (wantsCrouch && !isCrouching)
        {
            SetCrouch(true);
        }
        else if (!wantsCrouch && isCrouching && HasHeadroom())
        {
            SetCrouch(false);
        }
    }

    private void SetCrouch(bool crouch)
    {
        isCrouching = crouch;

        if (crouch)
        {
            float newHeight = standingHeight * crouchHeightMultiplier;
            capsule.height = newHeight;
            capsule.center = new Vector3(
                standingCenter.x,
                standingCenter.y - (standingHeight - newHeight) * 0.5f,
                standingCenter.z
            );
        }
        else
        {
            capsule.height = standingHeight;
            capsule.center = standingCenter;
        }
    }

    private bool HasHeadroom()
    {
        Bounds bounds = capsule.bounds;

        float extraHeight =
            (standingHeight - capsule.height) * transform.lossyScale.y;

        float distance = bounds.extents.y + extraHeight;

        RaycastHit[] hits = Physics.RaycastAll(
            bounds.center,
            Vector3.up,
            distance,
            ~0,
            QueryTriggerInteraction.Ignore
        );

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform == transform ||
                hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }

            return false;
        }

        return true;
    }

    // ---------------- GROUND CHECK ----------------
    private bool CheckGrounded()
    {
        Bounds bounds = capsule.bounds;

        float distance =
            bounds.extents.y + groundCheckDistance;

        RaycastHit[] hits = Physics.RaycastAll(
            bounds.center,
            Vector3.down,
            distance,
            ~0,
            QueryTriggerInteraction.Ignore
        );

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform == transform ||
                hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }

            if (hit.normal.y > 0.55f)
            {
                return true;
            }
        }

        return false;
    }
}

