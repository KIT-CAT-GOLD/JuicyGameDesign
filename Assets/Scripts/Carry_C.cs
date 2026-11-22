using UnityEngine;
using UnityEngine.InputSystem;

public class Carry_C : CarryInteraction
{
    [Header("Feather Mechanic")]
    [SerializeField] private float maximumGrip = 1f;
    [SerializeField] private float startingGrip = 0.65f;
    [SerializeField] private float gripPerTap = 0.25f;
    [SerializeField] private float gripDecayPerSecond = 0.3f;

    public float CurrentGrip { get; private set; }

    public float NormalizedGrip =>
        maximumGrip > 0f
            ? CurrentGrip / maximumGrip
            : 0f;

    private void Update()
    {
        if (carriedBox == null)
            return;

        CurrentGrip = Mathf.MoveTowards(
            CurrentGrip,
            0f,
            gripDecayPerSecond * Time.deltaTime
        );

        if (CurrentGrip <= 0f)
        {
            DropCarriedBox();
        }
    }

    public void OnInteract(InputAction.CallbackContext context)
    {
        if (!isActiveAndEnabled || !context.performed)
            return;

        if (carriedBox == null)
        {
            if (TryPickUpBox())
            {
                CurrentGrip = Mathf.Clamp(
                    startingGrip,
                    0f,
                    maximumGrip
                );
            }

            return;
        }

        CurrentGrip = Mathf.Clamp(
            CurrentGrip + gripPerTap,
            0f,
            maximumGrip
        );
    }

    protected override void DropCarriedBox()
    {
        base.DropCarriedBox();
        CurrentGrip = 0f;
    }
}
