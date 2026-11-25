using UnityEngine;
using UnityEngine.InputSystem;

public abstract class CarryInteraction : MonoBehaviour
{
    [Header("Box Interaction")]
    [SerializeField] protected Transform carryPoint;
    [SerializeField] protected Transform detectionPoint;
    [SerializeField] protected float detectionRadius = 3f;
    [SerializeField] protected LayerMask boxLayer;

    protected Carryable carriedBox;
   


    protected virtual void OnDisable()
    {
        DropCarriedBox();
    }

    protected Carryable FindNearbyBox()
    {
        if (detectionPoint == null)
            return null;

        Collider2D hit = Physics2D.OverlapCircle(
            detectionPoint.position,
            detectionRadius,
            boxLayer
        );

        if (hit == null)
            return null;

        return hit.GetComponentInParent<Carryable>();
    }

    protected bool TryPickUpBox()
    {
        if (carryPoint == null)
            return false;

        Carryable nearbyBox = FindNearbyBox();

        if (nearbyBox == null || nearbyBox.isCarried)
            return false;

        carriedBox = nearbyBox;
        carriedBox.Pickup(carryPoint);

        return true;
    }

    protected virtual void DropCarriedBox()
    {
        if (carriedBox == null)
            return;

        carriedBox.Drop();
        carriedBox = null;
    }

    protected virtual void OnDrawGizmosSelected()
    {
        if (detectionPoint == null)
            return;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(
            detectionPoint.position,
            detectionRadius
        );
    }
}
