using UnityEngine;
using UnityEngine.InputSystem;

public class Carry_C : CarryInteraction
{
    //[SerializeField] Analytics analytics; 
    [Header("Feather Mechanic")]
    [SerializeField] private float maximumGrip = 1f;
    [SerializeField] private float startingGrip = 0.65f;
    //[SerializeField] private float gripPerTap = 0.25f;
    [SerializeField] private float gripGainPerSecond = 1.2f;
    [SerializeField] private float gripDecayPerSecond = 0.3f;
    //Cutoff for duration of user keypress
    [SerializeField] private float maximumHoldDuration = 1.25f;
    private bool liftBurstActive;
    private bool liftBurstExhausted;

    private float liftBurstTimer;
    private float releaseTimer;

    [Tooltip(
    "Maximum duration of one continuous lifting pulse. " +
    "After this time, the player must release Interact before lifting again."
)]
    [SerializeField] private float maximumLiftBurstDuration = 0.35f;

    [Tooltip(
        "How long Interact must remain released before another lifting pulse is allowed."
    )]
    [SerializeField] private float minimumReleaseDuration = 0.06f;

    [Header("Carry Point Droop")]
    [SerializeField] private Transform carrypoint;
    [SerializeField] private Vector2 maxDroopOffset = new Vector2(0.1f, -0.4f); // Adjust in Inspector
    [SerializeField] private float maxDroopAngle = -20f; // Optional downward tilt

    private Vector2 ogCarryPoint;

    public float CurrentGrip { get; private set; }

    public float NormalizedGrip =>
         maximumGrip > 0f
             ? Mathf.Clamp01(CurrentGrip / maximumGrip)
             : 0f;

    public float NormalizedHoldTime =>
        maximumHoldDuration > 0f
            ? Mathf.Clamp01(holdTimer / maximumHoldDuration)
            : 0f;
    public bool IsActivelyLifting =>
       carriedBox != null &&
       interactHeld &&
       liftBurstActive &&
       !liftBurstExhausted;

    [SerializeField]
    private AnimationCurve liftCurve =
      AnimationCurve.Linear(0f, 0f, 1f, 1f);

    private bool interactHeld;
    private float holdTimer;
    private float gripAtStartOfHold;

    private void Awake()
    {
        // Use localPosition so it tracks relative to the player, not world origin
        ogCarryPoint = carrypoint.localPosition;
    }

    private void Update()
    {
        if (carriedBox == null)
        {
            return; 
        }
        //if (interactHeld)
        //{
        //    UpdateHeldLift();
        //}
        //else
        //{
        //    UpdateGripDecay();
        //}
        UpdateReleaseTimer();
        UpdateGrip(); 

        UpdateCarryPointDroop();

        if (CurrentGrip <= 0f)
        {
            //analytics degraded drop
           Analytics.Instance?.RecordDegradedDrop(carriedBox.name); 
            DropCarriedBox();
        }


        //CurrentGrip = Mathf.MoveTowards(
        //    CurrentGrip,
        //    0f,
        //    gripDecayPerSecond * Time.deltaTime
        //);

        //UpdateCarryPointDroop();

        //if (CurrentGrip <= 0f)
        //{
        //    DropCarriedBox();
        //}
    }
    private void UpdateGrip()
    {
        if (IsActivelyLifting)
        {
            UpdateLiftBurst();
        }
        else
        {
            DecayGrip();
        }
    }

    private void UpdateLiftBurst()
    {
        liftBurstTimer += Time.deltaTime;

        /*
         * Gain grip only during the limited lifting window.
         */
        CurrentGrip = Mathf.MoveTowards(
            CurrentGrip,
            maximumGrip,
            gripGainPerSecond * Time.deltaTime
        );

        /*
         * Once the burst duration is reached, continuing to
         * hold Interact no longer provides any lift.
         *
         * The player must release and press again.
         */
        if (liftBurstTimer >= maximumLiftBurstDuration)
        {
            liftBurstTimer = maximumLiftBurstDuration;
            liftBurstActive = false;
            liftBurstExhausted = true;
        }
    }
    private void DecayGrip()
    {
        CurrentGrip = Mathf.MoveTowards(
            CurrentGrip,
            0f,
            gripDecayPerSecond * Time.deltaTime
        );
    }

    private void UpdateHeldLift()
    {
        /*
         * Stop accumulating hold time at the cutoff.
         * The player can continue holding the button, but the
         * box will not lift beyond maximumGrip.
         */
        holdTimer = Mathf.Min(
            holdTimer + Time.deltaTime,
            maximumHoldDuration
        );

        float normalizedTime =
            maximumHoldDuration > 0f
                ? holdTimer / maximumHoldDuration
                : 1f;

        normalizedTime = Mathf.Clamp01(normalizedTime);

        float curvedLiftAmount = Mathf.Clamp01(
            liftCurve.Evaluate(normalizedTime)
        );

        /*
         * Raise grip from the amount present when this hold began
         * toward maximumGrip.
         */
        CurrentGrip = Mathf.Lerp(
             gripAtStartOfHold,
            maximumGrip,
            curvedLiftAmount
        );

        CurrentGrip = Mathf.Clamp(
            CurrentGrip,
            0f,
            maximumGrip
        );
    }

    private void UpdateGripDecay()
    {
        CurrentGrip = Mathf.MoveTowards(
            CurrentGrip,
            0f,
            gripDecayPerSecond * Time.deltaTime
        );
    }
    private void UpdateReleaseTimer()
    {
        if (interactHeld)
        {
            releaseTimer = 0f;
            return;
        }

        if (!liftBurstExhausted)
        {
            return;
        }

        releaseTimer += Time.deltaTime;

        /*
         * The next pulse becomes available only after the
         * button has genuinely been released for a short time.
         */
        if (releaseTimer >= minimumReleaseDuration)
        {
            releaseTimer = minimumReleaseDuration;
            liftBurstExhausted = false;
        }
    }


    private void UpdateCarryPointDroop()
    {
        //Vector2 droopedPos = ogCarryPoint + maxDroopOffset;

        //// NormalizedGrip is 1 at full strength, 0 at empty, so Lerp from drooped -> original
        //carrypoint.localPosition = Vector2.Lerp(droopedPos, ogCarryPoint, NormalizedGrip);

        //// Optional: Tilt the box slightly downward as grip weakens
        //float currentAngle = Mathf.Lerp(maxDroopAngle, 0f, NormalizedGrip);
        //carrypoint.localRotation = Quaternion.Euler(0f, 0f, currentAngle);

        if (carryPoint == null)
        {
            return;
        }

        Vector2 fullyDroopedPosition =
            ogCarryPoint +
            maxDroopOffset;

        /*
         * Zero grip places the carrying point at the fully
         * drooped position. Maximum grip returns it to its
         * original position.
         */
        carryPoint.localPosition = Vector2.Lerp(
            fullyDroopedPosition,
            ogCarryPoint,
            NormalizedGrip
        );

        float droopAngle = Mathf.Lerp(
            maxDroopAngle,
            0f,
            NormalizedGrip
        );

        carryPoint.localRotation =
            Quaternion.identity *
            Quaternion.Euler(0f, 0f, droopAngle);
    }
    

    public void OnInteract(InputAction.CallbackContext context)
    {
        if (!isActiveAndEnabled)
            return;

        if (context.started)
        {
            StartInteraction();
        }

        if (context.canceled)
        {
            EndInteraction();
        }

        //if (carriedBox == null)
        //{
        //    if (TryPickUpBox())
        //    {
        //        CurrentGrip = Mathf.Clamp(
        //            startingGrip,
        //            0f,
        //            maximumGrip
        //        );
        //        UpdateCarryPointDroop(); // Snap immediately to starting grip height
        //    }

        //    return;
        //}


        //CurrentGrip = Mathf.Clamp(
        //    CurrentGrip + gripPerTap,
        //    0f,
        //    maximumGrip
        //);
    }

    public void OnExitInteraction(InputAction.CallbackContext context)
    {
        if (carriedBox != null)
        {
            Analytics.Instance?.RecordIntentionalDrop(carriedBox.name);
            DropCarriedBox();
        }
      
    }

    private void StartInteraction()
    {
        interactHeld = true;
        releaseTimer = 0f;
        /*
         * If no box is currently carried, the initial press
         * attempts to pick one up.
         */
        if (carriedBox == null)
        {
            if (!TryPickUpBox())
            {
                return;
            }

            CurrentGrip = Mathf.Clamp(
                startingGrip,
                0f,
                maximumGrip
            );

            ResetBurst();
            UpdateCarryPointDroop();
        }

        //StartLifting();
        StartLiftBurst(); 

    }
    private void StartLiftBurst()
    {
        if (carriedBox == null || liftBurstExhausted)
        {
            return;
        }

        liftBurstTimer = 0f;
        liftBurstActive = true;
    }

    private void StartLifting()
    {
        if (carriedBox == null)
        {
            return;
        }

        interactHeld = true;
        holdTimer = 0f;

        /*
         * This allows another hold to recover grip smoothly
         * from its current amount.
         */
        gripAtStartOfHold = CurrentGrip;
    }

    private void EndInteraction()
    {
        interactHeld = false;
        //holdTimer = 0f;
        //gripAtStartOfHold = CurrentGrip;
        liftBurstActive = false;
        liftBurstTimer = 0f;
        releaseTimer = 0f;
    }

    private void ResetLiftState()
    {
        interactHeld = false;
        holdTimer = 0f;
        gripAtStartOfHold = 0f;
    }

    private void ResetCarryPoint()
    {
        if (carryPoint == null)
        {
            return;
        }

        carryPoint.localPosition =
            ogCarryPoint;

        carryPoint.localRotation =
            Quaternion.identity;
    }

    private void ResetBurst()
    {
        liftBurstActive = false;
        liftBurstExhausted = false;
        liftBurstTimer = 0f;
        releaseTimer = 0f;
    }

    private void ResetInputState()
    {
        interactHeld = false;
        ResetBurst();
    }






    protected override void DropCarriedBox()
    {
        base.DropCarriedBox();
        CurrentGrip = 0f;

        ResetLiftState();
        ResetCarryPoint();

        // Reset carrypoint here so manual drops also reset the position
        //carrypoint.localPosition = ogCarryPoint;
        //carrypoint.localRotation = Quaternion.identity;
    }
}