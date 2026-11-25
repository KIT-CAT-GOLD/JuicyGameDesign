using UnityEngine;
using UnityEngine.InputSystem;

public class Carry_C : CarryInteraction
{
    [Header("Feather Mechanic")]
    [SerializeField] private float maximumGrip = 1f;
    [SerializeField] private float startingGrip = 0.65f;
    [SerializeField] private float gripPerTap = 0.25f;
    [SerializeField] private float gripDecayPerSecond = 0.3f;

    [Header("Carry Point Droop")]
    [SerializeField] private Transform carrypoint;
    [SerializeField] private Vector2 maxDroopOffset = new Vector2(0.1f, -0.4f); // Adjust in Inspector
    [SerializeField] private float maxDroopAngle = -20f; // Optional downward tilt

    private Vector2 ogCarryPoint;

    public float CurrentGrip { get; private set; }

    public float NormalizedGrip =>
        maximumGrip > 0f
            ? CurrentGrip / maximumGrip
            : 0f;

    private void Awake()
    {
        // Use localPosition so it tracks relative to the player, not world origin
        ogCarryPoint = carrypoint.localPosition;
    }

    private void Update()
    {
        if (carriedBox == null)
            return;

        CurrentGrip = Mathf.MoveTowards(
            CurrentGrip,
            0f,
            gripDecayPerSecond * Time.deltaTime
        );

        UpdateCarryPointDroop();

        if (CurrentGrip <= 0f)
        {
            DropCarriedBox();
        }
    }

    private void UpdateCarryPointDroop()
    {
        Vector2 droopedPos = ogCarryPoint + maxDroopOffset;

        // NormalizedGrip is 1 at full strength, 0 at empty, so Lerp from drooped -> original
        carrypoint.localPosition = Vector2.Lerp(droopedPos, ogCarryPoint, NormalizedGrip);

        // Optional: Tilt the box slightly downward as grip weakens
        float currentAngle = Mathf.Lerp(maxDroopAngle, 0f, NormalizedGrip);
        carrypoint.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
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
                UpdateCarryPointDroop(); // Snap immediately to starting grip height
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

        // Reset carrypoint here so manual drops also reset the position
        carrypoint.localPosition = ogCarryPoint;
        carrypoint.localRotation = Quaternion.identity;
    }
}