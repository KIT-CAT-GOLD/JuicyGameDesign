using UnityEngine;
using UnityEngine.InputSystem;

//Continously hold to grip 
public class Carry_B : CarryInteraction
{
    public void OnInteract(InputAction.CallbackContext context)
    {
        if (!isActiveAndEnabled)
            return;

        if (context.started)
        {
            TryPickUpBox();
        }
        else if (context.canceled)
        {
            if (carriedBox != null)
            {
                Analytics.Instance?.RecordIntentionalDrop(carriedBox.name);
                DropCarriedBox();
            }
           
        }
    }
}
