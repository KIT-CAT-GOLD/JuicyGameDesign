using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float maxMoveSpeed = 8f;
    [SerializeField] private float groundAcceleration = 80f;
    [SerializeField] private float airAcceleration = 40f;
    [SerializeField] private float groundDeceleration = 100f;
    [SerializeField] private float airDeceleration = 25f;

    [Header("Ground Jump")]
    [SerializeField] private float jumpForce = 16f;
    [SerializeField] private float coyoteTime = 0.12f;
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Header("Wall Slide")]
    [SerializeField] private float wallSlideSpeed = 3.5f;

    [Header("Wall Jump")]
    [SerializeField]
    private Vector2 wallJumpForce =
        new Vector2(14f, 13f);

    [Tooltip("How long movement input cannot cancel the outward wall-jump velocity.")]
    [SerializeField] private float wallJumpControlLockTime = 0.18f;

    [Header("Gravity")]
    [SerializeField] private float baseGravityScale = 4f;
    [SerializeField] private float fallGravityMultiplier = 2f;
    [SerializeField] private float lowJumpGravityMultiplier = 2.5f;

    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField]
    private Vector2 groundCheckSize =
        new Vector2(0.5f, 0.1f);

    [Header("Wall Checks")]
    [SerializeField] private Transform leftWallCheck;
    [SerializeField] private Transform rightWallCheck;
    [SerializeField]
    private Vector2 wallCheckSize =
        new Vector2(0.08f, 0.75f);

    [Header("Collision Layers")]
    [SerializeField] private LayerMask groundLayer;

    [Header("Events")]
    public UnityEvent OnJump;
    public UnityEvent OnWallJump;
    public UnityEvent OnLand;
    public UnityEvent OnWallSlideStart;
    public UnityEvent OnWallSlideEnd;
    public UnityEvent<float> OnMove;

    private Rigidbody2D rb;

    private float moveInput;
    private bool jumpHeld;

    public bool isGrounded;
    public bool wasGrounded;

    public bool touchingLeftWall;
    public bool touchingRightWall;

    public bool isWallSliding;
    private bool wasWallSliding;

    /*
     * -1 = wall is on the left
     *  1 = wall is on the right
     *  0 = not touching a wall
     */
    public int Facing { get; private set; } = 1;

    private bool isWallJumping;
    private float wallJumpControlLockCounter;

    private float coyoteCounter;
    private float jumpBufferCounter;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        rb.freezeRotation = true;
        rb.gravityScale = baseGravityScale;
    }

    #region Input Callbacks

    // Connect to the Player Input "Move" event.
    public void Move(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>().x;

        if (Mathf.Abs(moveInput) > 0.01f)
        {
            Facing = moveInput > 0f ? 1 : -1;
        }
    }

    // Connect to the Player Input "Jump" event.
    public void Jump(InputAction.CallbackContext context)
    {
        jumpHeld = context.ReadValueAsButton();

        if (context.started)
        {
            int detectedWallDirection = GetWallDirection();

            if (!isGrounded && detectedWallDirection != 0)
            {
                PerformWallJump(detectedWallDirection);
            }
            else
            {
                jumpBufferCounter = jumpBufferTime;
            }
        }

        if (context.canceled)
        {
            jumpHeld = false;
        }
    }

    #endregion

    private void Update()
    {
        CheckGround();
        CheckWalls();

        UpdateWallJumpTimer();
        UpdateWallSlideState();
        UpdateCoyoteTime();
        UpdateJumpBuffer();
        UpdateGravity();
    }

    private void FixedUpdate()
    {
        HandleMovement();
        HandleWallSlide();
        ClampHorizontalSpeed();
    }

    private void HandleMovement()
    {
        OnMove?.Invoke(Mathf.Abs(moveInput));

        float targetSpeed = moveInput * maxMoveSpeed;
        float accelerationRate = Mathf.Abs(targetSpeed) > 0.01f
           ? (isGrounded ? groundAcceleration : airAcceleration)
           : (isGrounded ? groundDeceleration : airDeceleration);

        float newX = Mathf.MoveTowards(
            rb.linearVelocity.x,
            targetSpeed,
            accelerationRate * Time.fixedDeltaTime
        );

        rb.linearVelocity = new Vector2(newX, rb.linearVelocity.y);
    }

    private void ClampHorizontalSpeed()
    {
        /*
         * Do not clamp during the initial wall-jump lock.
         * The wall jump's horizontal speed is intentionally
         * greater than the normal movement speed.
         */
        if (!isGrounded)
        {
            return;
        }

        float clampedX = Mathf.Clamp(
            rb.linearVelocity.x,
            -maxMoveSpeed,
            maxMoveSpeed);

        rb.linearVelocity = new Vector2(
            clampedX,
            rb.linearVelocity.y);
    }

    private void CheckGround()
    {
        wasGrounded = isGrounded;

        isGrounded =
            groundCheck != null &&
            Physics2D.OverlapBox(
                groundCheck.position,
                groundCheckSize,
                0f,
                groundLayer)!=null;

        if (!wasGrounded && isGrounded)
        {
            isWallJumping = false;
            wallJumpControlLockCounter = 0f;

            OnLand?.Invoke();
        }
    }

    private void CheckWalls()
    {
        touchingLeftWall =
            leftWallCheck != null &&
            Physics2D.OverlapBox(
                leftWallCheck.position,
                wallCheckSize,
                0f,
                groundLayer)!=null;

        touchingRightWall =
            rightWallCheck != null &&
            Physics2D.OverlapBox(
                rightWallCheck.position,
                wallCheckSize,
                0f,
                groundLayer)!=null;

        //wallDirection = GetWallDirection();
    }

    private int GetWallDirection()
    {
        if (touchingLeftWall && !touchingRightWall)
        {
            return -1;
        }

        if (touchingRightWall && !touchingLeftWall)
        {
            return 1;
        }

        /*
         * Both checks should not normally overlap a wall.
         * These fallbacks ensure the horizontal wall-jump
         * force never becomes zero if they do.
         */
        if (touchingLeftWall && touchingRightWall)
        {
            if (moveInput < -0.01f)
            {
                return -1;
            }

            if (moveInput > 0.01f)
            {
                return 1;
            }

            if (rb.linearVelocity.x < -0.01f)
            {
                return -1;
            }

            if (rb.linearVelocity.x > 0.01f)
            {
                return 1;
            }

            // Final fallback when stationary.
            return 1;
        }

        return 0;
    }

    private void UpdateWallSlideState()
    {
        wasWallSliding = isWallSliding;

        bool touchingWall =
            touchingLeftWall || touchingRightWall;

        bool pushingIntoWall =
            (touchingLeftWall && moveInput < -0.01f) ||
            (touchingRightWall && moveInput > 0.01f);

        isWallSliding =
            !isGrounded &&
            !isWallJumping &&
            touchingWall &&
            pushingIntoWall &&
            rb.linearVelocity.y < -0.1f;

        if (!wasWallSliding && isWallSliding)
        {
            OnWallSlideStart?.Invoke();
        }
        else if (wasWallSliding && !isWallSliding)
        {
            OnWallSlideEnd?.Invoke();
        }
    }

    private void HandleWallSlide()
    {
        if (!isWallSliding)
        {
            return;
        }

        float clampedFallSpeed = Mathf.Max(
            rb.linearVelocity.y,
            -wallSlideSpeed);

        rb.linearVelocity = new Vector2(
            rb.linearVelocity.x,
            clampedFallSpeed);
    }

    private void PerformWallJump(int detectedWallDirection)
    {
        /*
         * Right wall: detectedWallDirection = 1
         * Launch direction becomes negative X.
         *
         * Left wall: detectedWallDirection = -1
         * Launch direction becomes positive X.
         */
        float horizontalLaunch =
            -detectedWallDirection * wallJumpForce.x;

        isWallSliding = false;
        isWallJumping = true;

        wallJumpControlLockCounter =
            wallJumpControlLockTime;

        jumpBufferCounter = 0f;
        coyoteCounter = 0f;

        rb.gravityScale = baseGravityScale;

        rb.linearVelocity = new Vector2(
            horizontalLaunch,
            wallJumpForce.y);

        Debug.Log(
    $"Wall jump | Wall side: {detectedWallDirection} | " +
    $"Launch velocity: {rb.linearVelocity} | " +
    $"Left check: {touchingLeftWall} | " +
    $"Right check: {touchingRightWall}");

        OnWallJump?.Invoke();
        OnJump?.Invoke();
    }

    private void UpdateWallJumpTimer()
    {
        if (!isWallJumping)
        {
            return;
        }

        wallJumpControlLockCounter -= Time.deltaTime;

        /*
         * Keep the lock for its full short duration.
         *
         * Do not end it immediately when the wall check stops
         * overlapping. That can restore input before the player
         * has visibly separated from the wall.
         */
        if (wallJumpControlLockCounter <= 0f)
        {
            wallJumpControlLockCounter = 0f;
            isWallJumping = false;
        }
    }

    private void UpdateCoyoteTime()
    {
        if (isGrounded)
        {
            coyoteCounter = coyoteTime;
        }
        else
        {
            coyoteCounter -= Time.deltaTime;
        }
    }

    private void UpdateJumpBuffer()
    {
        if (jumpBufferCounter > 0f)
        {
            jumpBufferCounter -= Time.deltaTime;
        }

        if (jumpBufferCounter <= 0f ||
            coyoteCounter <= 0f)
        {
            return;
        }

        rb.linearVelocity = new Vector2(
            rb.linearVelocity.x,
            jumpForce);

        jumpBufferCounter = 0f;
        coyoteCounter = 0f;

        OnJump?.Invoke();
    }

    private void UpdateGravity()
    {
        if (isWallSliding)
        {
            rb.gravityScale = baseGravityScale;
            return;
        }

        if (rb.linearVelocity.y < -0.01f)
        {
            rb.gravityScale =
                baseGravityScale *
                fallGravityMultiplier;
        }
        else if (rb.linearVelocity.y > 0.01f &&
                 !jumpHeld)
        {
            rb.gravityScale =
                baseGravityScale *
                lowJumpGravityMultiplier;
        }
        else
        {
            rb.gravityScale = baseGravityScale;
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.green;

            Gizmos.DrawWireCube(
                groundCheck.position,
                groundCheckSize);
        }

        Gizmos.color = Color.cyan;

        if (leftWallCheck != null)
        {
            Gizmos.DrawWireCube(
                leftWallCheck.position,
                wallCheckSize);
        }

        if (rightWallCheck != null)
        {
            Gizmos.DrawWireCube(
                rightWallCheck.position,
                wallCheckSize);
        }
    }
}