using UnityEngine;

public class Carryable : MonoBehaviour
{
    private Rigidbody2D rb;
    private Transform carryPoint; 

    public bool isCarried { get; private set; }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb = GetComponent<Rigidbody2D>(); 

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
        transform.localPosition = Vector3.zero;
    }

    public void Drop()
    {
        if (!isCarried)
            return;

        isCarried = false;

        transform.SetParent(null);
        carryPoint = null;

          rb.linearVelocity = Vector2.zero;

    }
}
