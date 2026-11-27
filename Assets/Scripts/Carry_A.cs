using UnityEngine;
using UnityEngine.InputSystem;
// Toggle behaviour - press once to lift, again to drop
public class Carry_A : CarryInteraction
{
    public void OnInteract(InputAction.CallbackContext context)
    {
        
        if (!isActiveAndEnabled || !context.performed)
            return;

        if (carriedBox != null)
        {
            Analytics.Instance?.RecordIntentionalDrop(carriedBox.name);
            DropCarriedBox();
            Debug.Log("Drop triggered");
        }
        else
        {
            TryPickUpBox();
            Debug.Log("Pick up A triggered");
        }
    }
}
