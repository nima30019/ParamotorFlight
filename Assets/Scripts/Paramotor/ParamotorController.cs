using DroneVision;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Paramotor Flight Controller using the Naval Game's Steering-Wheel control model
/// (DroneVisionInput steeringWheelMode = true: left/right wheel tilt + proportional throttle by widening wheel),
/// seamlessly merged with Keyboard (A/D or Arrows + W/Up throttle) and On-Screen Touch buttons.
/// Features authentic pendulum banking/yaw aerodynamics, dynamic engine audio, and optional future vertical axis toggle.
/// </summary>
public class ParamotorController : MonoBehaviour
{
    [Header("Flight Corridor (Steering Wheel Mode — Horizontal + Throttle)")]
    [SerializeField] private float xLimit = 7.4f;
    [SerializeField] private float edgeCushionWidth = 1.25f;
    [SerializeField] private float lateralAcceleration = 54f;
    [SerializeField] private float lateralAirDrag = 4.2f;
    [SerializeField] private float maxLateralSpeed = 14.2f;
    [SerializeField] private float inputResponsiveness = 13.0f;

    [Header("Vertical Dodge Flight (Disabled — Pure Left/Right Flight)")]
    [SerializeField] private bool enableVerticalFlight = false;
    [SerializeField] private float verticalSpeed = 0f;
    [SerializeField] private float minAltitudeOffset = 0f;
    [SerializeField] private float maxAltitudeOffset = 0f;

    [Header("Pendulum Paramotor Aerodynamics")]
    [SerializeField] private float maxBankRollDeg = 22f;
    [SerializeField] private float maxTurnYawDeg = 13f;
    [SerializeField] private float throttleClimbPitchDeg = -4.5f;
    [SerializeField] private float throttleAltitudeLift = 0.0f;
    [SerializeField] private float thermalBobAmplitude = 0.14f;
    [SerializeField] private float thermalBobFrequency = 1.55f;
    [SerializeField] private float rollStiffness = 46f;
    [SerializeField] private float rollDamping = 10.5f;
    [SerializeField] private float yawSmoothRate = 7.5f;
    [SerializeField] private float pitchSmoothRate = 5.5f;

    [Header("Canopy Wing & Ground Launch / Landing")]
    [SerializeField] private Transform canopyWingTransform;
    [SerializeField] private Transform canopyRigPivot;
    [SerializeField] private float canopyLagRollDeg = 4.5f;
    [SerializeField] private float groundAltitudeY = 0.36f;
    [SerializeField] private float cruiseAltitudeY = 12.0f;
    [SerializeField] private float takeoffDuration = 2.35f;
    [SerializeField] private Vector3 canopyFlightLocalPos = new Vector3(0f, 0.78f, -0.04f);
    [SerializeField] private Vector3 canopyStowedLocalPos = new Vector3(0f, 0.28f, -0.48f);
    [SerializeField] private Vector3 canopyStowedEuler = new Vector3(-87.5f, 0f, 0f);
    [SerializeField] private Vector3 canopyStowedScale = new Vector3(1.04f, 1.12f, 0.26f);

    [Header("Audio")]
    [SerializeField] private AudioClip engineLoopClip;
    [SerializeField] private float idleEngineVolume = 0.13f;
    [SerializeField] private float cruiseEngineVolume = 0.23f;
    [SerializeField] private float idleEnginePitch = 0.78f;
    [SerializeField] private float cruiseEnginePitch = 1.02f;

    [Header("References")]
    [SerializeField] private WorldMovementManager worldMovement;
    [SerializeField] private SpeedPowerUpController speedPowerUp;

    public Vector2 Input { get; private set; }
    public float CurrentThrottle { get; private set; }
    public float CurrentSteerNormalized => smoothedSteer;
    public float CurrentWheelVisualAngleDeg { get; private set; }
    public float CurrentLateralNormalized =>
        maxLateralSpeed > 0.01f ? Mathf.Clamp(lateralVelocity / maxLateralSpeed, -1f, 1f) : 0f;

    private enum FlightPhase
    {
        GroundedStart,
        TakingOff,
        Flying,
        LandingApproach,
        LandedRollout
    }

    private Quaternion initialRotation;
    private Quaternion initialCanopyLocalRot;
    private float baseAltitudeY;
    private float lockedZ;

    private FlightPhase flightPhase = FlightPhase.GroundedStart;
    private float wingDeploy01;
    private float takeoffElapsed;
    private Transform landingPadTarget;
    private float landingStartX;
    private float landingStartY;
    private float landingStartDistZ;
    private float landingEntrySpeed;
    private float landingFallbackTraveled;
    private float rolloutElapsed;

    public bool IsOnGround => flightPhase == FlightPhase.GroundedStart || flightPhase == FlightPhase.LandedRollout;
    public float WingDeploy01 => wingDeploy01;

    private bool canControl;
    private float externalHorizontalInput;
    private float externalVerticalInput;
    private float externalThrottleInput;
    private float smoothedCvHorizontal;
    private float smoothedVertical;
    private float smoothedSteer;
    private float lateralVelocity;
    private float altitudeOffset;
    private float currentRoll;
    private float rollAngularVelocity;
    private float currentYaw;
    private float currentPitch;
    private float thermalPhase;
    private AudioSource engineAudio;

    public void ConfigureReferences(
        WorldMovementManager movement,
        SpeedPowerUpController boost,
        Transform wingTransform,
        AudioClip engineClip,
        Transform rigPivot = null,
        float groundY = 0.36f,
        float cruiseY = 12.0f)
    {
        worldMovement = movement;
        speedPowerUp = boost;
        canopyWingTransform = wingTransform;
        canopyRigPivot = rigPivot;
        groundAltitudeY = groundY;
        cruiseAltitudeY = cruiseY;
        engineLoopClip = engineClip;
    }

    public void ApplyCanopyPose(float deploy01, float swayRollDeg = 0f, float breezePitchDeg = 0f)
    {
        wingDeploy01 = Mathf.Clamp01(deploy01);
        if (canopyRigPivot == null) return;

        float liftT = Mathf.SmoothStep(0f, 1f, wingDeploy01);
        float puffT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((wingDeploy01 - 0.10f) / 0.90f));

        canopyRigPivot.localPosition = Vector3.Lerp(canopyStowedLocalPos, canopyFlightLocalPos, liftT);
        Quaternion stowedQ = Quaternion.Euler(canopyStowedEuler.x + breezePitchDeg, canopyStowedEuler.y, canopyStowedEuler.z);
        Quaternion flightQ = Quaternion.Euler(0f, 0f, swayRollDeg);
        canopyRigPivot.localRotation = Quaternion.Slerp(stowedQ, flightQ, liftT);
        canopyRigPivot.localScale = Vector3.Lerp(canopyStowedScale, Vector3.one, puffT);
    }

    private void Awake()
    {
        initialRotation = transform.rotation;
        baseAltitudeY = cruiseAltitudeY;
        lockedZ = transform.position.z;

        if (canopyWingTransform != null)
            initialCanopyLocalRot = canopyWingTransform.localRotation;

        if (worldMovement == null)
            worldMovement = FindFirstObjectByType<WorldMovementManager>();
        if (speedPowerUp == null)
            speedPowerUp = GetComponent<SpeedPowerUpController>();

        canControl = false;
        flightPhase = canopyRigPivot != null ? FlightPhase.GroundedStart : FlightPhase.Flying;
        if (flightPhase == FlightPhase.GroundedStart)
        {
            Vector3 p = transform.position;
            p.y = groundAltitudeY;
            transform.position = p;
            ApplyCanopyPose(0f);
        }
        else
        {
            wingDeploy01 = 1f;
        }
        SetupEngineAudio();
    }

    private void OnEnable()
    {
        GameEvents.TakeoffStarted += OnTakeoffStarted;
        GameEvents.GameStarted += EnableControl;
        GameEvents.LandingStarted += OnLandingStarted;
        GameEvents.GameOver += DisableControl;
        GameEvents.MissionCompleted += DisableControl;
    }

    private void OnDisable()
    {
        GameEvents.TakeoffStarted -= OnTakeoffStarted;
        GameEvents.GameStarted -= EnableControl;
        GameEvents.LandingStarted -= OnLandingStarted;
        GameEvents.GameOver -= DisableControl;
        GameEvents.MissionCompleted -= DisableControl;
    }

    private void Start()
    {
        // Ensure DroneVision runs in Steering Wheel mode (matching the Naval game)
        if (DroneVisionInput.Instance != null)
        {
            DroneVisionInput.Instance.SetSteeringWheelMode(true);
        }
    }

    private void OnTakeoffStarted()
    {
        flightPhase = FlightPhase.TakingOff;
        takeoffElapsed = 0f;
        canControl = false;
        altitudeOffset = 0f;
        currentRoll = 0f;
        currentYaw = 0f;
        currentPitch = 0f;
    }

    private void EnableControl()
    {
        flightPhase = FlightPhase.Flying;
        ApplyCanopyPose(1f);
        canControl = true;
        Input = Vector2.zero;
        smoothedCvHorizontal = 0f;
        smoothedSteer = 0f;
        lateralVelocity = 0f;
        CurrentThrottle = 0f;
        if (worldMovement != null)
            worldMovement.SetManualThrottle(0f);
    }

    private void OnLandingStarted(Transform padTarget)
    {
        flightPhase = FlightPhase.LandingApproach;
        canControl = false;
        landingPadTarget = padTarget;
        landingStartX = transform.position.x;
        landingStartY = transform.position.y;
        landingStartDistZ = padTarget != null ? Mathf.Clamp(padTarget.position.z - lockedZ, 18f, 65f) : 34f;
        landingEntrySpeed = worldMovement != null ? Mathf.Max(11.5f, worldMovement.WorldSpeed) : 14.5f;
        landingFallbackTraveled = 0f;
        rolloutElapsed = 0f;
        Input = Vector2.zero;
        CurrentThrottle = 0f;
    }

    private void DisableControl()
    {
        canControl = false;
        Input = Vector2.zero;
        smoothedCvHorizontal = 0f;
        CurrentThrottle = 0f;
        if (worldMovement != null && flightPhase != FlightPhase.LandingApproach && flightPhase != FlightPhase.LandedRollout)
            worldMovement.SetManualThrottle(0f);
    }

    public void SetExternalHorizontalInput(float value)
    {
        externalHorizontalInput = Mathf.Clamp(value, -1f, 1f);
    }

    public void SetExternalVerticalInput(float value)
    {
        externalVerticalInput = Mathf.Clamp(value, -1f, 1f);
    }

    public void SetExternalThrottleInput(float value)
    {
        externalThrottleInput = Mathf.Clamp01(value);
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f)
            return;

        switch (flightPhase)
        {
            case FlightPhase.GroundedStart:
                UpdateGroundedStart(dt);
                UpdateEngineAudio(dt);
                return;

            case FlightPhase.TakingOff:
                UpdateTakeoffClimb(dt);
                UpdateEngineAudio(dt);
                return;

            case FlightPhase.LandingApproach:
                UpdateLandingApproach(dt);
                UpdateEngineAudio(dt);
                return;

            case FlightPhase.LandedRollout:
                UpdateLandedRollout(dt);
                UpdateEngineAudio(dt);
                return;
        }

        if (!canControl && GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
            canControl = true;

        if (canControl)
        {
            ReadSteeringWheelAndKeyboardInput(dt);
            UpdateLateralMotion(dt);
        }
        else
        {
            Input = Vector2.zero;
            smoothedSteer = Mathf.Lerp(smoothedSteer, 0f, 6f * dt);
            lateralVelocity = Mathf.Lerp(lateralVelocity, 0f, 6f * dt);
            CurrentThrottle = Mathf.Lerp(CurrentThrottle, 0f, 6f * dt);
            CurrentWheelVisualAngleDeg = Mathf.Lerp(CurrentWheelVisualAngleDeg, 0f, 8f * dt);
            if (worldMovement != null)
                worldMovement.SetManualThrottle(0f);
        }

        UpdateParamotorAttitude(dt);
        UpdateEngineAudio(dt);
    }

    private void UpdateGroundedStart(float dt)
    {
        Vector3 pos = transform.position;
        pos.x = Mathf.Lerp(pos.x, 0f, 8f * dt);
        pos.y = groundAltitudeY;
        pos.z = lockedZ;
        transform.position = pos;
        transform.rotation = Quaternion.Slerp(transform.rotation, initialRotation, 8f * dt);

        // Subtle desert-breeze ripple across the deflated wing resting on the runway behind the trike
        float breeze = Mathf.Sin(Time.time * 1.45f) * 1.15f + Mathf.Sin(Time.time * 2.7f) * 0.45f;
        ApplyCanopyPose(0f, 0f, breeze);
    }

    private void UpdateTakeoffClimb(float dt)
    {
        takeoffElapsed += dt;
        float p = Mathf.Clamp01(takeoffElapsed / Mathf.Max(0.4f, takeoffDuration));

        // 0..44%: Wing kites & inflates overhead while trike accelerates down the concrete launch strip
        float deploy = Mathf.Clamp01(p / 0.44f);
        ApplyCanopyPose(deploy);

        // 38..100%: Smooth aerodynamic liftoff & climb from ground runway to cruise altitude 12.0m
        float climbRaw = Mathf.Clamp01((p - 0.38f) / 0.62f);
        float climbT = Mathf.SmoothStep(0f, 1f, climbRaw);

        Vector3 pos = transform.position;
        pos.x = Mathf.Lerp(pos.x, 0f, 6f * dt);
        pos.y = Mathf.Lerp(groundAltitudeY, cruiseAltitudeY, climbT);
        pos.z = lockedZ;
        transform.position = pos;

        float climbPitch = -11.5f * Mathf.Sin(climbT * Mathf.PI);
        currentPitch = Mathf.Lerp(currentPitch, climbPitch, 1f - Mathf.Exp(-7f * dt));
        currentRoll = Mathf.Lerp(currentRoll, 0f, 6f * dt);
        currentYaw = Mathf.Lerp(currentYaw, 0f, 6f * dt);
        transform.rotation = initialRotation * Quaternion.Euler(currentPitch, currentYaw, currentRoll);
    }

    private void UpdateLandingApproach(float dt)
    {
        float curSpeed = worldMovement != null ? Mathf.Max(7.5f, worldMovement.WorldSpeed) : 11f;
        landingFallbackTraveled += curSpeed * dt;

        float remZ = landingPadTarget != null
            ? (landingPadTarget.position.z - lockedZ)
            : (landingStartDistZ - landingFallbackTraveled);

        float progress = Mathf.Clamp01(1f - remZ / Mathf.Max(10f, landingStartDistZ));

        // Smoothly decelerate glide speed toward gentle touchdown speed
        float targetGlideSpeed = Mathf.Lerp(landingEntrySpeed, 8.2f, Mathf.SmoothStep(0f, 1f, progress));
        if (worldMovement != null)
            worldMovement.SetLandingSpeed(targetGlideSpeed);

        Vector3 pos = transform.position;
        pos.x = Mathf.Lerp(landingStartX, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 1.4f)));
        pos.y = Mathf.Lerp(landingStartY, groundAltitudeY, Mathf.SmoothStep(0f, 1f, progress));
        pos.z = lockedZ;
        transform.position = pos;

        // Authentic glide-down pitch followed by a gentle nose-up landing flare right before wheels touch the H pad!
        float targetPitch = progress < 0.72f
            ? Mathf.Lerp(5.5f, 3.0f, progress / 0.72f)
            : Mathf.Lerp(-5.5f, 0f, (progress - 0.72f) / 0.28f);
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, 1f - Mathf.Exp(-6.5f * dt));
        currentRoll = Mathf.Lerp(currentRoll, 0f, 1f - Mathf.Exp(-6f * dt));
        currentYaw = Mathf.Lerp(currentYaw, 0f, 1f - Mathf.Exp(-6f * dt));
        transform.rotation = initialRotation * Quaternion.Euler(currentPitch, currentYaw, currentRoll);
        ApplyCanopyPose(1f);

        if (remZ <= 0.65f || progress >= 0.992f)
        {
            flightPhase = FlightPhase.LandedRollout;
            rolloutElapsed = 0f;
            pos.y = groundAltitudeY;
            transform.position = pos;
        }
    }

    private void UpdateLandedRollout(float dt)
    {
        rolloutElapsed += dt;
        const float rolloutDuration = 1.45f;
        float r = Mathf.Clamp01(rolloutElapsed / rolloutDuration);

        // Brake smoothly to complete stop on the emerald H landing pad!
        float brakeT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(r / 0.52f));
        if (worldMovement != null)
            worldMovement.SetLandingSpeed(Mathf.Lerp(8.2f, 0f, brakeT));

        Vector3 pos = transform.position;
        pos.x = Mathf.Lerp(pos.x, 0f, 8f * dt);
        pos.y = groundAltitudeY;
        pos.z = lockedZ;
        transform.position = pos;

        currentPitch = Mathf.Lerp(currentPitch, 0f, 9f * dt);
        currentRoll = Mathf.Lerp(currentRoll, 0f, 9f * dt);
        currentYaw = Mathf.Lerp(currentYaw, 0f, 9f * dt);
        transform.rotation = initialRotation * Quaternion.Euler(currentPitch, currentYaw, currentRoll);

        // Settle & lay the paraglider wing smoothly back down onto the tarmac behind the trike!
        float collapseT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - 0.14f) / 0.78f));
        ApplyCanopyPose(1f - collapseT);

        if (r >= 1f && GameManager.Instance != null && GameManager.Instance.State == GameState.Landing)
        {
            GameManager.Instance.CompleteMission();
        }
    }

    private void ReadSteeringWheelAndKeyboardInput(float dt)
    {
        float rawHorizontal = externalHorizontalInput;
        float rawVertical = externalVerticalInput;

        bool leftPressed = false;
        bool rightPressed = false;
        bool throttleKeyPressed = false;
        bool downKeyPressed = false;

        if (Keyboard.current != null)
        {
            leftPressed |= Keyboard.current.aKey.isPressed
                        || Keyboard.current.leftArrowKey.isPressed
                        || Keyboard.current.numpad4Key.isPressed;
            rightPressed |= Keyboard.current.dKey.isPressed
                         || Keyboard.current.rightArrowKey.isPressed
                         || Keyboard.current.numpad6Key.isPressed;
            throttleKeyPressed |= Keyboard.current.wKey.isPressed
                               || Keyboard.current.upArrowKey.isPressed
                               || Keyboard.current.numpad8Key.isPressed;
            downKeyPressed |= Keyboard.current.sKey.isPressed
                           || Keyboard.current.downArrowKey.isPressed
                           || Keyboard.current.numpad2Key.isPressed;
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        leftPressed |= UnityEngine.Input.GetKey(KeyCode.A)
                    || UnityEngine.Input.GetKey(KeyCode.LeftArrow)
                    || UnityEngine.Input.GetKey(KeyCode.Keypad4);
        rightPressed |= UnityEngine.Input.GetKey(KeyCode.D)
                     || UnityEngine.Input.GetKey(KeyCode.RightArrow)
                     || UnityEngine.Input.GetKey(KeyCode.Keypad6);
        throttleKeyPressed |= UnityEngine.Input.GetKey(KeyCode.W)
                           || UnityEngine.Input.GetKey(KeyCode.UpArrow)
                           || UnityEngine.Input.GetKey(KeyCode.Keypad8);
        downKeyPressed |= UnityEngine.Input.GetKey(KeyCode.S)
                       || UnityEngine.Input.GetKey(KeyCode.DownArrow)
                       || UnityEngine.Input.GetKey(KeyCode.Keypad2);
        float legacyH = UnityEngine.Input.GetAxisRaw("Horizontal");
        if (legacyH < -0.1f) leftPressed = true;
        if (legacyH > 0.1f) rightPressed = true;
#endif

        if (leftPressed) rawHorizontal -= 1f;
        if (rightPressed) rawHorizontal += 1f;
        if (enableVerticalFlight)
        {
            if (throttleKeyPressed) rawVertical += 1f;
            if (downKeyPressed) rawVertical -= 1f;
        }

        // Exact Naval Steering-Wheel Computer Vision Reading (DroneVisionInput)
        float rawCvX = 0f;
        float rawCvThrottle = 0f;
        float cvWheelAngle = 0f;
        bool hasCvWheel = false;

        DroneVisionInput vision = DroneVisionInput.Instance;
        if (vision != null && vision.IsLocked && vision.WingsOpen)
        {
            hasCvWheel = true;
            int h = vision.Horizontal;
            if (h != 0)
            {
                float rollScale = Mathf.Lerp(0.75f, 1.0f, Mathf.Clamp01(Mathf.Abs(vision.Roll)));
                rawCvX = Mathf.Sign(h) * rollScale;
            }

            if (vision.steeringWheelMode)
            {
                rawCvThrottle = vision.Throttle;
                cvWheelAngle = vision.WheelAngleDeg;
            }
            else if (enableVerticalFlight && vision.Vertical != 0)
            {
                float pitchScale = Mathf.Lerp(0.75f, 1.0f, Mathf.Clamp01(Mathf.Abs(vision.Pitch)));
                rawVertical += Mathf.Sign(vision.Vertical) * pitchScale;
            }
        }

        smoothedCvHorizontal = Mathf.Lerp(smoothedCvHorizontal, rawCvX, 1f - Mathf.Exp(-14f * dt));
        if (rawCvX == 0f && Mathf.Abs(smoothedCvHorizontal) < 0.002f)
            smoothedCvHorizontal = 0f;

        // Proportional throttle spool-up (widening steering wheel OR climbing UP with W/Up OR touch gas)
        float targetThrottle = Mathf.Clamp01(Mathf.Max(rawCvThrottle, externalThrottleInput, throttleKeyPressed ? 0.85f : 0f));
        float throttleRate = targetThrottle > CurrentThrottle ? 6.2f : 4.0f;
        CurrentThrottle = Mathf.Lerp(CurrentThrottle, targetThrottle, 1f - Mathf.Exp(-throttleRate * dt));
        if (targetThrottle < 0.001f && CurrentThrottle < 0.004f)
            CurrentThrottle = 0f;

        if (worldMovement != null)
            worldMovement.SetManualThrottle(CurrentThrottle);

        rawHorizontal = Mathf.Clamp(rawHorizontal + smoothedCvHorizontal, -1f, 1f);

        float steerLerp = 1f - Mathf.Exp(-inputResponsiveness * dt);
        smoothedSteer = Mathf.Lerp(smoothedSteer, rawHorizontal, steerLerp);
        smoothedVertical = Mathf.Lerp(smoothedVertical, Mathf.Clamp(rawVertical, -1f, 1f), 1f - Mathf.Exp(-10.5f * dt));

        float targetWheelDeg = hasCvWheel ? Mathf.Clamp(cvWheelAngle, -55f, 55f) : (smoothedSteer * 42f);
        CurrentWheelVisualAngleDeg = Mathf.Lerp(CurrentWheelVisualAngleDeg, targetWheelDeg, 1f - Mathf.Exp(-14f * dt));

        Input = new Vector2(smoothedSteer, enableVerticalFlight ? smoothedVertical : 0f);
    }

    private void UpdateLateralMotion(float dt)
    {
        bool boosting = speedPowerUp != null && speedPowerUp.IsActive;
        float agilityMult = boosting ? 1.18f : 1.0f;

        lateralVelocity += smoothedSteer * lateralAcceleration * agilityMult * dt;

        float dragFactor = Mathf.Abs(smoothedSteer) < 0.05f ? lateralAirDrag : lateralAirDrag * 0.45f;
        lateralVelocity *= Mathf.Exp(-dragFactor * dt);
        lateralVelocity = Mathf.Clamp(lateralVelocity, -maxLateralSpeed * agilityMult, maxLateralSpeed * agilityMult);

        Vector3 pos = transform.position;
        pos.x += lateralVelocity * dt;

        // Soft aerodynamic edge cushion near flight corridor boundaries
        float softStart = Mathf.Max(0.5f, xLimit - edgeCushionWidth);
        if (Mathf.Abs(pos.x) > softStart)
        {
            float sign = Mathf.Sign(pos.x);
            if (Mathf.Sign(lateralVelocity) == sign)
            {
                float over = Mathf.InverseLerp(softStart, xLimit, Mathf.Abs(pos.x));
                lateralVelocity *= Mathf.Lerp(1f, 0.25f, over);
            }
        }

        if (pos.x <= -xLimit)
        {
            pos.x = -xLimit;
            if (lateralVelocity < 0f) lateralVelocity = 0f;
        }
        else if (pos.x >= xLimit)
        {
            pos.x = xLimit;
            if (lateralVelocity > 0f) lateralVelocity = 0f;
        }

        if (enableVerticalFlight)
        {
            altitudeOffset = Mathf.Clamp(altitudeOffset + Input.y * verticalSpeed * dt, minAltitudeOffset, maxAltitudeOffset);
        }
        else
        {
            altitudeOffset = Mathf.Lerp(altitudeOffset, CurrentThrottle * throttleAltitudeLift, 1f - Mathf.Exp(-3.5f * dt));
        }

        pos.z = lockedZ;
        transform.position = pos;
    }

    private void UpdateParamotorAttitude(float dt)
    {
        bool boosting = speedPowerUp != null && speedPowerUp.IsActive;
        thermalPhase += thermalBobFrequency * (canControl ? 1.0f : 0.65f) * dt;
        float thermalBob = Mathf.Sin(thermalPhase) * thermalBobAmplitude
                         + Mathf.Sin(thermalPhase * 1.73f) * (thermalBobAmplitude * 0.35f);

        Vector3 pos = transform.position;
        pos.y = baseAltitudeY + altitudeOffset + thermalBob;
        transform.position = pos;

        // Spring-damper pendulum bank roll (authentic paraglider weight-shift feel)
        float turnDrive = Mathf.Lerp(CurrentLateralNormalized, smoothedSteer, 0.55f);
        float thermalRoll = Mathf.Cos(thermalPhase * 0.85f) * (canControl ? 1.8f : 1.1f);
        float targetRoll = -turnDrive * maxBankRollDeg + thermalRoll;

        float rollAccel = (targetRoll - currentRoll) * rollStiffness - rollAngularVelocity * rollDamping;
        rollAngularVelocity += rollAccel * dt;
        currentRoll += rollAngularVelocity * dt;

        // Smooth heading yaw into turns
        float targetYaw = turnDrive * maxTurnYawDeg;
        currentYaw = Mathf.Lerp(currentYaw, targetYaw, 1f - Mathf.Exp(-yawSmoothRate * dt));

        // Smooth climb/dive pitch response for intuitive vertical dodging + boost nose-up
        float climbDivePitch = enableVerticalFlight ? (-Input.y * 9.5f) : (throttleClimbPitchDeg * CurrentThrottle * 0.65f);
        float targetPitch = canControl
            ? (climbDivePitch + throttleClimbPitchDeg * (boosting ? 0.55f : 0f) + Mathf.Sin(thermalPhase * 0.7f) * 1.4f)
            : Mathf.Sin(thermalPhase * 0.6f) * 1.2f;
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, 1f - Mathf.Exp(-pitchSmoothRate * dt));

        transform.rotation = initialRotation * Quaternion.Euler(currentPitch, currentYaw, currentRoll);

        // Subtle overhead canopy sway lag for extra life
        if (canopyRigPivot != null)
        {
            ApplyCanopyPose(1f, -smoothedSteer * canopyLagRollDeg);
        }
        else if (canopyWingTransform != null)
        {
            Quaternion canopyTarget = initialCanopyLocalRot * Quaternion.Euler(0f, 0f, -smoothedSteer * canopyLagRollDeg);
            canopyWingTransform.localRotation = Quaternion.Slerp(canopyWingTransform.localRotation, canopyTarget, 1f - Mathf.Exp(-5f * dt));
        }
    }

    private void SetupEngineAudio()
    {
        engineAudio = GetComponent<AudioSource>();
        if (engineAudio == null)
            engineAudio = gameObject.AddComponent<AudioSource>();

        engineAudio.clip = engineLoopClip;
        engineAudio.loop = true;
        engineAudio.playOnAwake = false;
        // 3D spatialized rear pusher engine (pans naturally during Start Showcase orbit and flight!)
        engineAudio.spatialBlend = 0.85f;
        engineAudio.rolloffMode = AudioRolloffMode.Logarithmic;
        engineAudio.minDistance = 7f;
        engineAudio.maxDistance = 60f;
        engineAudio.dopplerLevel = 0.18f;
        engineAudio.volume = idleEngineVolume;
        engineAudio.pitch = idleEnginePitch;
        if (engineLoopClip != null)
            engineAudio.Play();
    }

    private void UpdateEngineAudio(float dt)
    {
        if (engineAudio == null || engineLoopClip == null)
            return;

        if (engineAudio.clip != engineLoopClip)
            engineAudio.clip = engineLoopClip;

        if (!engineAudio.isPlaying && Time.timeScale > 0.01f && !AudioListener.pause)
        {
            engineAudio.Play();
        }

        GameState st = GameManager.Instance != null ? GameManager.Instance.State : GameState.Waiting;
        bool isPlaying = st == GameState.Playing;
        bool isTakeoff = st == GameState.TakingOff;
        bool isLanding = st == GameState.Landing;
        bool boosting = speedPowerUp != null && speedPowerUp.IsActive;

        float targetPitch = isTakeoff
            ? cruiseEnginePitch + 0.14f
            : (isPlaying
                ? cruiseEnginePitch + CurrentThrottle * 0.20f + (boosting ? 0.24f : 0f) + Mathf.Abs(smoothedSteer) * 0.06f
                : (isLanding && flightPhase == FlightPhase.LandingApproach ? idleEnginePitch + 0.10f : idleEnginePitch));
        float targetVol = Time.timeScale <= 0.01f
            ? 0f
            : (isTakeoff
                ? cruiseEngineVolume + 0.08f
                : (isPlaying
                    ? cruiseEngineVolume + CurrentThrottle * 0.12f + (boosting ? 0.14f : 0f)
                    : (flightPhase == FlightPhase.LandedRollout ? idleEngineVolume * 0.65f : idleEngineVolume)));

        engineAudio.pitch = Mathf.Lerp(engineAudio.pitch, targetPitch, 1f - Mathf.Exp(-6f * dt));
        engineAudio.volume = Mathf.Lerp(engineAudio.volume, targetVol, 1f - Mathf.Exp(-7f * dt));
    }
}
