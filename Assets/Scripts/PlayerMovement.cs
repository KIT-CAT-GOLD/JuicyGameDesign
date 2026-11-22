using UnityEngine;
using UnityEngine.InputSystem; 

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float playerSpeed = 5f;
    [SerializeField] private float jumpForce = 10f;

    [Header("Ground check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private CircleCollider2D groundCollider; 
    private float groundCheckRadius = 0.05f; 
    

    private Rigidbody2D rb;
    private Vector2 moveInput;
    public bool isGrounded;
    private bool jumpInput; 



    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.freezeRotation = true;
    }

    // Update is called once per frame
    void Update()
    {
        // Ground check with an OverlapCircle at the feet
        isGrounded = Physics2D.OverlapCircle(groundCollider.bounds.center, groundCollider.radius, groundLayer);

        if (isGrounded && jumpInput)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
        }

    }
  
    private void FixedUpdate()
    {
        //Horizontal movement
        rb.linearVelocity = new Vector2(moveInput.x * playerSpeed, rb.linearVelocityY);
    }

    public void OnMove(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();
    }
    public void OnJump(InputAction.CallbackContext context)
    {
        jumpInput = context.ReadValueAsButton(); 
    }
   
}
