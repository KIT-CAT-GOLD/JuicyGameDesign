using UnityEngine;

public class Carryable : MonoBehaviour
{
    private Rigidbody2D rb;
    private Collider2D col;
    private Transform carryPoint;
    private RigidbodyType2D originalBodyType;
    private float originalGravityScale;
    private bool originalFreezeRotation;
    [SerializeField] Analytics analytics;

    public bool isCarried { get; private set; }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();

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

        // Turn off collider so it doesn't push the player or trigger wall/ground checks
        //if (col != null)
        //    col.enabled = false;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;

        transform.SetParent(carryPoint);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;

        analytics?.RecordPickup(); 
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

        // Re-enable collider when dropped
        //if (col != null)
        //    col.enabled = true;
        analytics?.RecordIntentionalDrop(); 

        Debug.Log("dropped");

    }
}
