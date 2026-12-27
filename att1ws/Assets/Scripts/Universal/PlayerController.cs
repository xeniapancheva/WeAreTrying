using Glitch;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

public enum PlayerState
{
    Idle,
    Walk,
    Sprint,
    CrouchIdle,
    CrouchWalk,
}

public enum SurfaceType
{
    DirtyGround,
    Grass,
    Gravel,
    Leaves,
    Metal,
    Mud,
    Rock,
    Sand,
    Snow,
    Tile,
    Water,
    Wood,
}

[System.Serializable]
public class SurfaceSound
{
    public SurfaceType SurfaceTag;
    public AudioClip[] WalkSounds;
    public AudioClip[] SprintSounds;
}

public class PlayerCanDo
{
    public bool Look = true;
    public bool Move = true;
    public bool Sprint = true;
    public bool Jump = true;
    public bool Crouch = true;
    public bool Interact = true;
}

// Runs before Cinemachine's input controllers (execution order -50) so the look gain set here applies in the same frame.
[DefaultExecutionOrder(-60)]
public class PlayerController : MonoBehaviour
{
    // Mouse delta is already "per frame", so Cinemachine must not scale it by deltaTime again
    // (that turned every long frame / hitch into a huge camera spin and made sensitivity depend on FPS).
    // Sensitivity setting (1..100, default 50) maps to degrees per mouse pixel through this factor.
    private const float LookGainPerSensitivity = 0.006f;
    // A single-frame mouse delta above this (pixels) is treated as a cursor warp / focus glitch and ignored.
    private const float LookSpikeThreshold = 350f;
    private CursorLockMode lastCursorLockMode;
    private int lookSuppressFrames = 3;

    [Header("Player")]
    [SerializeField] private Transform playerCam;
    [SerializeField] private Transform playerHold;
    [SerializeField] private Transform playerBody;

    [Header("Layers")]
    [SerializeField] private LayerMask physicalLayer;
    [SerializeField] private LayerMask ignoreLayer;

    [Header("Footstep Sounds")]
    [SerializeField] private SurfaceSound[] surfaceSounds;

    private AudioSource playerAd;

    private CharacterController controller;

    private CinemachinePanTilt camPanTilt;
    private CinemachineBasicMultiChannelPerlin camBob;
    private CinemachineInputAxisController camController;
    private InputAxisControllerBase<CinemachineInputAxisController.Reader>.Controller camX;
    private InputAxisControllerBase<CinemachineInputAxisController.Reader>.Controller camY;

    private AnalogGlitchController analogGlitchController;
    private DigitalGlitchController digitalGlitchController;

    private Interactable curItem;
    private Interactable newItem;

    private GameInput input;

    private InputAction lookAction;
    private InputAction moveAction;
    private InputAction sprintAction;
    private InputAction jumpAction;
    private InputAction crouchAction;
    private InputAction interactAction;

    private Vector2 moveInput = Vector2.zero;
    private Vector2 lookInput = Vector2.zero;
    private bool sprintInput = false;
    private bool jumpInput = false;
    private bool crouchInput = false;
    private bool interactInput = false;

    private Vector3 move = Vector3.zero;

    private float walkSpeed = 3f;
    private float sprintSpeed = 6f;
    private float crouchSpeed = 1.5f;

    private float curSpeed = 0f;

    private float camHeight = 1.52f;
    private float standHeight = 1.76f;
    private float crouchHeight = 0.95f;
    private float standCamHeight = 1.52f;
    private float crouchCamHeight = 0.80f;
    private float crouchProgress = 0f;

    private float jumpStrength = 3.8f;
    private float gravity = -12f;
    private float groundGravity = -2f;

    private float reachRange = 2.15f;
    private float sensitivity = 5f;

    public PlayerCanDo CanDo = new PlayerCanDo();

    public bool isCrouched { get; private set; } = false;
    public float MovementSpeedMultiplier { get; set; } = 1f;
    public PlayerState CurrentState => state;
    public Transform PlayerCamera => playerCam;
    public Transform PlayerHold => playerHold;
    public Vector3 HorizontalVelocity => new Vector3(move.x, 0f, move.z);
    public LayerMask PhysicalLayer => physicalLayer;

    public event System.Action<PlayerState, SurfaceType> OnFootstep;

    private float velocityY = -1f;

    private PlayerState state = PlayerState.Idle;

    private float stepT = 0f;
    private float camBobbingT = 0f;
    private Vector3 playerHoldPosition = new Vector3(0.15f, -0.1f, 0.2f);

    float[] bobAmplitudes = { 0.08f, 0.15f, 0.3f, 0.05f, 0.12f };
    float[] bobFrequencies = { 0.08f, 0.15f, 0.3f, 0.05f, 0.12f };
    float curBobAmplitude = 0.08f;
    float curBobFrequency = 0.08f;
    float[] bobSteps = { 0.002f, 0.004f, 0.01f, 0.002f, 0.003f };
    float[] bobSpeeds = { 0.6f, 4f, 8f, 0.6f, 3f };
    float swayStep = 0.02f;
    float maxSwayStep = 0.15f;

    float transitionSpeed = 7f;

    private void Awake()
    {
        playerAd = GetComponent<AudioSource>();
        controller = GetComponent<CharacterController>();
        controller.height = standHeight;
        controller.center = Vector3.up * standHeight * 0.5f;
        if (playerCam != null)
            playerCam.localPosition = Vector3.up * standCamHeight;
        camPanTilt = playerCam.GetComponent<CinemachinePanTilt>();
        camBob = playerCam.GetComponent<CinemachineBasicMultiChannelPerlin>();
        camController = playerCam.GetComponent<CinemachineInputAxisController>();

        analogGlitchController = Camera.main.GetComponent<AnalogGlitchController>();
        digitalGlitchController = Camera.main.GetComponent<DigitalGlitchController>();

        foreach (InputAxisControllerBase<CinemachineInputAxisController.Reader>.Controller controller in camController.Controllers)
        {
            if (controller.Name == "Look X (Pan)") camX = controller;
            else if (controller.Name == "Look Y (Tilt)") camY = controller;
            else Debug.LogError("Unknown Cinemachine Controller Name: " + controller.Name);
        }
        if (camX != null) camX.Input.CancelDeltaTime = true;
        if (camY != null) camY.Input.CancelDeltaTime = true;
        lastCursorLockMode = Cursor.lockState;

        input = new GameInput();
        lookAction = input.Player.Look;
        moveAction = input.Player.Move;
        sprintAction = input.Player.Sprint;
        jumpAction = input.Player.Jump;
        crouchAction = input.Player.Crouch;
        interactAction = input.Player.Interact;
    }

    private void OnEnable()
    {
        input.Enable();
    }

    private void OnDisable()
    {
        input.Disable();
    }

    private void OnDestroy()
    {
        input?.Dispose();
    }

    private void Update()
    {
        if (MainManager.Instance.IsPaused) return;

        GetInput();
        UpdateState();
        UpdateSensitivity();
        CameraBobbing();

        if (MainManager.Instance.PlayerBlockLayers > 0)
        {
            if (curItem != null) curItem.SetFocused(false);
            newItem = null;
            curItem = null;
            return;
        }

        HandleMove();
        HandleJump();
        HandleCrouch();
        HandleInteractions();

        MovePlayer();
        FootstepSounds();
    }

    private void GetInput()
    {
        moveInput = moveAction.ReadValue<Vector2>();
        lookInput = lookAction.ReadValue<Vector2>();
        sprintInput = sprintAction.IsPressed();
        jumpInput = jumpAction.IsPressed();
        crouchInput = crouchAction.IsPressed();
        interactInput = interactAction.WasPressedThisFrame();
    }

    private void UpdateState()
    {
        if (moveInput.magnitude > 0.01f && CanDo.Move && MainManager.Instance.PlayerBlockLayers == 0)
        {
            if (isCrouched) state = PlayerState.CrouchWalk;
            else if (sprintInput && CanDo.Sprint) state = PlayerState.Sprint;
            else state = PlayerState.Walk;
        }
        else
        {
            if (isCrouched) state = PlayerState.CrouchIdle;
            else state = PlayerState.Idle;
        }
    }

    private void UpdateSensitivity()
    {
        // Locking/unlocking the cursor (pause, focus views, alt-tab) warps it and produces one huge delta: skip a few frames.
        if (Cursor.lockState != lastCursorLockMode)
        {
            lastCursorLockMode = Cursor.lockState;
            lookSuppressFrames = 3;
        }
        bool spike = lookInput.sqrMagnitude > LookSpikeThreshold * LookSpikeThreshold;
        bool suppress = lookSuppressFrames > 0 || spike;
        if (lookSuppressFrames > 0) lookSuppressFrames--;

        sensitivity = (CanDo.Look && MainManager.Instance.PlayerBlockLayers == 0) ? MainManager.Instance.Data.sensitivity : 0;
        float gain = suppress ? 0f : sensitivity * LookGainPerSensitivity;
        camX.Input.Gain = gain;
        camY.Input.Gain = -gain;
    }

    private void CameraBobbing()
    {
        camBobbingT += Time.deltaTime;

        int curState = (controller.isGrounded && MainManager.Instance.PlayerBlockLayers == 0) ? (int)state : (int)PlayerState.Idle;

        float bobAmplitude = bobAmplitudes[curState];
        float bobFrequency = bobFrequencies[curState];

        curBobAmplitude = Mathf.Lerp(curBobAmplitude, bobAmplitude, Time.deltaTime * transitionSpeed);
        curBobFrequency = Mathf.Lerp(curBobFrequency, bobFrequency, Time.deltaTime * transitionSpeed);

        camBob.AmplitudeGain = curBobAmplitude;
        camBob.FrequencyGain = curBobFrequency;

        float bobStep = bobSteps[curState];
        float bobSpeed = bobSpeeds[curState];

        Vector3 offset = Vector3.zero;

        offset.x = (Mathf.Cos(camBobbingT * bobSpeed) * bobStep);
        offset.y = (Mathf.Sin(camBobbingT * 2f * bobSpeed) * bobStep);

        offset.x += Mathf.Clamp(-swayStep * lookInput.x * sensitivity / 1000f, -maxSwayStep, maxSwayStep);
        offset.y += Mathf.Clamp(-swayStep * lookInput.y * sensitivity / 1000f, -maxSwayStep, maxSwayStep);

        playerHold.localPosition = Vector3.Lerp(playerHold.localPosition, playerHoldPosition + offset, Time.deltaTime * transitionSpeed);
    }

    private void HandleMove()
    {
        if (CanDo.Move)
        {
            float baseMoveSpeed = (state == PlayerState.Sprint && MovementSpeedMultiplier >= 0.99f) ? sprintSpeed : walkSpeed;
            curSpeed = Mathf.Lerp(baseMoveSpeed, crouchSpeed, crouchProgress) * MovementSpeedMultiplier;

            Quaternion yRot = Quaternion.Euler(0f, playerCam.eulerAngles.y, 0f);
            Vector3 camForward = yRot * Vector3.forward;
            Vector3 camRight = yRot * Vector3.right;

            move = (camRight * moveInput.x + camForward * moveInput.y).normalized * curSpeed;

            if (move.magnitude > 0.01f &&
                Physics.SphereCast(
                    transform.position + Vector3.up * (controller.height - controller.radius),
                    controller.radius,
                    move.normalized,
                    out RaycastHit hit,
                    controller.skinWidth + controller.radius * 0.1f,
                    physicalLayer
                ) &&
                hit.normal.y < -0.01f &&
                hit.normal.y > -0.99f)
            {
                Vector3 slideDirection = Vector3.Cross(Vector3.up, hit.normal).normalized;
                move = slideDirection * Vector3.Dot(move, slideDirection);
            }
        }
        else
        {
            move = Vector2.zero;
        }
    }

    private void HandleJump()
    {
        if (controller.isGrounded) velocityY = groundGravity;
        else velocityY += gravity * Time.deltaTime;

        if (controller.isGrounded && jumpInput && crouchProgress < 0.1f && CanDo.Jump)
            velocityY = jumpStrength;
    }

    private void HandleCrouch()
    {
        float checkRadius = Mathf.Max(0.05f, controller.radius * 0.85f);
        Vector3 capsuleBottom = transform.position + Vector3.up * Mathf.Max(checkRadius, crouchHeight - checkRadius);
        Vector3 capsuleTop = transform.position + Vector3.up * (standHeight - checkRadius);
        bool hasCeiling = Physics.CheckCapsule(
                    capsuleBottom,
                    capsuleTop,
                    checkRadius,
                    physicalLayer,
                    QueryTriggerInteraction.Ignore
                );

        if (hasCeiling && isCrouched && !crouchInput)
            isCrouched = true;
        else if (crouchInput && controller.isGrounded && CanDo.Crouch)
            isCrouched = true;
        else if (!crouchInput || !CanDo.Crouch)
            isCrouched = false;

        float goalProgress = isCrouched ? 1f : 0f;
        crouchProgress = Mathf.Lerp(crouchProgress, goalProgress, Time.deltaTime * transitionSpeed);
        controller.height = isCrouched ? crouchHeight : standHeight;
        controller.center = Vector3.up * controller.height * 0.5f;

        float visualHeight = Mathf.Lerp(standHeight, crouchHeight, crouchProgress);
        Vector3 visualCenter = Vector3.up * visualHeight * 0.5f;
        playerBody.localScale = new Vector3(controller.radius * 2f, visualHeight * 0.5f, controller.radius * 2f) * 1.1f;
        playerBody.localPosition = visualCenter;

        camHeight = Mathf.Lerp(standCamHeight, crouchCamHeight, crouchProgress);
        playerCam.transform.localPosition = Vector3.up * camHeight;
    }

    private void HandleInteractions()
    {
        if (MainManager.Instance != null && MainManager.Instance.ShouldSuppressMouseInteract)
        {
            if (curItem != null) curItem.SetFocused(false);
            newItem = null;
            curItem = null;
            return;
        }

        if (CanDo.Interact &&
            MainManager.Instance.PlayerBlockLayers == 0 &&
            Physics.Raycast(playerCam.position, playerCam.forward, out RaycastHit hit, reachRange, ~ignoreLayer))
        {
            newItem = hit.collider.GetComponentInParent<Interactable>();

            if (newItem == null)
            {
                if (curItem != null) curItem.SetFocused(false);

                curItem = null;
            }
            else
            {
                if (curItem != null && curItem != newItem)
                    curItem.SetFocused(false);

                curItem = newItem;

                if (curItem != null)
                    curItem.SetFocused(true);
            }
        }
        else
        {
            if (curItem != null) curItem.SetFocused(false);
            newItem = null;
            curItem = null;
        }

        if (interactInput && curItem != null)
        {
            bool lmbPressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (lmbPressed && MainManager.Instance != null && MainManager.Instance.ShouldSuppressMouseInteract)
                return;
            curItem.Interact();
        }
    }

    private void MovePlayer()
    {
        CollisionFlags flags = controller.Move((move + Vector3.up * velocityY) * Time.deltaTime);
        if ((flags & CollisionFlags.Above) != 0 && velocityY > 0f) velocityY = groundGravity;
    }

    private void FootstepSounds()
    {
        stepT = Mathf.Clamp(stepT - Time.deltaTime, 0f, Mathf.PI / bobSpeeds[(int)state]);

        if (!controller.isGrounded || state == PlayerState.Idle || state == PlayerState.CrouchIdle || stepT > 0) return;

        stepT = Mathf.PI / bobSpeeds[(int)state];

        if (Physics.SphereCast(transform.position + transform.up * controller.radius, 
            controller.radius, -transform.up, out RaycastHit hit, controller.radius * 0.5f, ~ignoreLayer))
        {
            string surfaceTag = hit.collider.tag;
            foreach (SurfaceSound surfaceSound in surfaceSounds)
            {
                if (surfaceSound.SurfaceTag.ToString() == surfaceTag)
                {
                    AudioClip[] clips = state == PlayerState.Sprint ? surfaceSound.SprintSounds : surfaceSound.WalkSounds;
                    if (clips != null && clips.Length > 0)
                        playerAd.PlayOneShot(clips[Random.Range(0, clips.Length)]);

                    OnFootstep?.Invoke(state, surfaceSound.SurfaceTag);
                    break;
                }
            }
        }
    }

    public void Move(Vector3 dir)
    {
        controller.enabled = false;
        transform.position += dir;
        controller.enabled = true;
    }

    public void SetPosition(Vector3 pos)
    {
        controller.enabled = false;
        transform.position = pos;
        controller.enabled = true;
    }

    public float GetLookYaw() => camPanTilt != null ? camPanTilt.PanAxis.Value : transform.eulerAngles.y;

    public void SetLookYaw(float yaw, float tilt = 0f)
    {
        if (camPanTilt != null)
        {
            camPanTilt.PanAxis.Value = yaw;
            camPanTilt.TiltAxis.Value = tilt;
        }
    }

    private Coroutine lookAtRoutine;
    private bool cameraLockActive;
    private bool lockModifiedMove;
    private bool preLockCanLook = true;
    private bool preLockCanMove = true;

    public void LookAt(Vector3 position, float l)
    {
        if (lookAtRoutine != null) StopCoroutine(lookAtRoutine);
        lookAtRoutine = StartCoroutine(TurnToPositionRoutine(position, Mathf.Max(0.02f, l)));
    }

    /// <summary>
    /// Smoothly snaps and holds the camera locked onto a moving Transform (e.g. Mira during scares/cutscenes or rising soul light).
    /// Suppresses mouse fighting during the lock; pass holdDuration &lt; 0 to hold until ReleaseCameraLock() or next Lock call.
    /// </summary>
    public void LockCameraOnTarget(
        Transform target,
        Vector3 worldOffset,
        float turnDuration,
        float holdDuration,
        bool lockMovement = false,
        bool restoreControlsAfter = true)
    {
        if (target == null) return;
        if (lookAtRoutine != null) StopCoroutine(lookAtRoutine);
        lookAtRoutine = StartCoroutine(CameraLockRoutine(target, Vector3.zero, worldOffset, turnDuration, holdDuration, lockMovement, restoreControlsAfter));
    }

    /// <summary>
    /// Smoothly snaps and holds the camera locked onto a fixed world position.
    /// </summary>
    public void LockCameraOnPosition(
        Vector3 worldPos,
        float turnDuration,
        float holdDuration,
        bool lockMovement = false,
        bool restoreControlsAfter = true)
    {
        if (lookAtRoutine != null) StopCoroutine(lookAtRoutine);
        lookAtRoutine = StartCoroutine(CameraLockRoutine(null, worldPos, Vector3.zero, turnDuration, holdDuration, lockMovement, restoreControlsAfter));
    }

    public void ReleaseCameraLock(bool restoreLook = true, bool restoreMove = true)
    {
        if (lookAtRoutine != null)
        {
            StopCoroutine(lookAtRoutine);
            lookAtRoutine = null;
        }
        if (cameraLockActive)
        {
            cameraLockActive = false;
            if (restoreLook) CanDo.Look = preLockCanLook;
            if (restoreMove && lockModifiedMove) CanDo.Move = preLockCanMove;
            lockModifiedMove = false;
        }
    }

    private void ComputeLookAngles(Vector3 worldTarget, out float tiltX, out float panY)
    {
        Vector3 dir = worldTarget - playerCam.position;
        if (dir.sqrMagnitude < 0.0001f)
        {
            tiltX = camPanTilt.TiltAxis.Value;
            panY = camPanTilt.PanAxis.Value;
            return;
        }
        Vector3 euler = Quaternion.LookRotation(dir.normalized, Vector3.up).eulerAngles;
        float rawX = euler.x > 180f ? euler.x - 360f : euler.x;
        tiltX = Mathf.Clamp(rawX, -80f, 80f);
        panY = euler.y;
    }

    private IEnumerator TurnToPositionRoutine(Vector3 position, float l)
    {
        ComputeLookAngles(position, out float endX, out float endY);
        float startX = camPanTilt.TiltAxis.Value;
        float startY = camPanTilt.PanAxis.Value;

        float t = 0f;
        while (t < l)
        {
            t += Time.deltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / l));
            camPanTilt.TiltAxis.Value = Mathf.Lerp(startX, endX, u);
            camPanTilt.PanAxis.Value = Mathf.LerpAngle(startY, endY, u);
            yield return null;
        }

        camPanTilt.TiltAxis.Value = endX;
        camPanTilt.PanAxis.Value = endY;
        lookAtRoutine = null;
    }

    private IEnumerator CameraLockRoutine(
        Transform target,
        Vector3 fixedWorldPos,
        Vector3 worldOffset,
        float turnDuration,
        float holdDuration,
        bool lockMovement,
        bool restoreControlsAfter)
    {
        if (!cameraLockActive)
        {
            preLockCanLook = CanDo.Look;
            preLockCanMove = CanDo.Move;
            cameraLockActive = true;
        }

        CanDo.Look = false;
        if (lockMovement)
        {
            CanDo.Move = false;
            lockModifiedMove = true;
        }

        float startX = camPanTilt.TiltAxis.Value;
        float startY = camPanTilt.PanAxis.Value;
        float turnLen = Mathf.Max(0.02f, turnDuration);

        float t = 0f;
        while (t < turnLen)
        {
            t += Time.deltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / turnLen));
            Vector3 goalPos = target != null ? (target.position + worldOffset) : fixedWorldPos;
            ComputeLookAngles(goalPos, out float endX, out float endY);
            camPanTilt.TiltAxis.Value = Mathf.Lerp(startX, endX, u);
            camPanTilt.PanAxis.Value = Mathf.LerpAngle(startY, endY, u);
            yield return null;
        }

        // Hold & smoothly track live target motion
        float held = 0f;
        while (holdDuration < 0f || held < holdDuration)
        {
            Vector3 goalPos = target != null ? (target.position + worldOffset) : fixedWorldPos;
            ComputeLookAngles(goalPos, out float endX, out float endY);
            float trackFactor = 1f - Mathf.Exp(-14f * Time.deltaTime);
            camPanTilt.TiltAxis.Value = Mathf.Lerp(camPanTilt.TiltAxis.Value, endX, trackFactor);
            camPanTilt.PanAxis.Value = Mathf.LerpAngle(camPanTilt.PanAxis.Value, endY, trackFactor);
            held += Time.deltaTime;
            yield return null;
        }

        if (restoreControlsAfter)
        {
            cameraLockActive = false;
            CanDo.Look = preLockCanLook;
            if (lockModifiedMove)
            {
                CanDo.Move = preLockCanMove;
                lockModifiedMove = false;
            }
        }
        lookAtRoutine = null;
    }

    public void CanLook(bool can) => CanDo.Look = can;
    public void CanMove(bool can) => CanDo.Move = can;
    public void CanSprint(bool can) => CanDo.Sprint = can;
    public void CanJump(bool can) => CanDo.Jump = can;
    public void CanCrouch(bool can) => CanDo.Crouch = can;
    public void CanInteract(bool can) => CanDo.Interact = can;

    public void SetDigitalGlitch(float intensity) => digitalGlitchController.Intensity = intensity;
    public void SetScanLineJitter(float intensity) => analogGlitchController.ScanLineJitter = intensity;
    public void SetVerticalJump(float intensity) => analogGlitchController.VerticalJump = intensity;
    public void SetHorizontalShake(float intensity) => analogGlitchController.HorizontalShake = intensity;
    public void SetColorDrift(float intensity) => analogGlitchController.ColorDrift = intensity;
    public void SetHorizontalRipple(float intensity) => analogGlitchController.HorizontalRipple = intensity;
}