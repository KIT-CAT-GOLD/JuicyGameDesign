using UnityEngine;

public class Carryable : MonoBehaviour
{
    private Rigidbody2D rb;
    private Transform carryPoint;
    private RigidbodyType2D originalBodyType;
    private float originalGravityScale;
    private bool originalFreezeRotation;

    public bool isCarried { get; private set; }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();

        //Remember original states
        originalBodyType = rb.bodyType;
        originalGravityScale = rb.gravityScale;
        originalFreezeRotation = rb.freezeRotation;

    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void Pickup(Transform newCarryPoint)
    {
        if (isCarried || newCarryPoint == null)
            return;

        isCarried = true;
        carryPoint = newCarryPoint;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;

        transform.SetParent(carryPoint);
        transform.localPosition = new Vector3(0, 1, 0);
        Debug.Log("collected"); 
       
    }

    public void Drop()
    {
        if (!isCarried)
            return;

        isCarried = false;

        transform.SetParent(null);
        carryPoint = null;

        rb.bodyType = originalBodyType;
        rb.gravityScale = originalGravityScale;
        rb.freezeRotation = originalFreezeRotation;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        Debug.Log("dropped");

    }
}
