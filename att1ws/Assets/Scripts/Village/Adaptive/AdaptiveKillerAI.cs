using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Ashgrove.Adaptive
{
    public enum KillerFsmState
    {
        Stalk,
        Chase,
        CutOff,
        GlitchLunge
    }

    /// <summary>
    /// Mechanic 4 (Complex): "Hunt of the Drowned" — 4-state adaptive FSM for KillerAI.
    /// Analyzes distance, line-of-sight, player stealth/noise, gaze-at-killer, and escape trajectory
    /// to switch between Stalk, Chase, CutOff (NavMesh interception), and GlitchLunge.
    /// </summary>
    [RequireComponent(typeof(KillerAI))]
    public class AdaptiveKillerAI : MonoBehaviour
    {
        [Header("Speeds")]
        [SerializeField] private float stalkSpeed = 3.2f;
        [SerializeField] private float baseChaseSpeed = 4.5f;
        [SerializeField] private float maxRubberBandSpeed = 5.1f;
        [SerializeField] private float cutOffSpeed = 5.2f;
        [SerializeField] private float lungeSpeed = 7.5f;

        [Header("Perception")]
        [SerializeField] private float sightRange = 22f;
        [SerializeField] private float hearingSprintRange = 18f;
        [SerializeField] private float loseSightToStalkSeconds = 4.0f;
        [SerializeField] private float gazeTriggerSeconds = 1.2f;
        [SerializeField] private float lungeDuration = 0.8f;
        [SerializeField] private float lungeCooldownSeconds = 7.0f;
        [SerializeField] private float interceptLeadTime = 1.8f;

        [Header("Audio")]
        [SerializeField] private AudioClip staticBurstClip;

        [Header("Dialogue Freeze Toggle")]
        [Tooltip("If true, Mira pauses during ALL TriggerSequences (including non-blocking chase subtitles). If false, she only pauses when the player is locked (PlayerBlockLayers > 0).")]
        [SerializeField] private bool pauseDuringNonBlockingTriggers = false;

        public KillerFsmState CurrentState { get; private set; } = KillerFsmState.Stalk;
        public bool PauseDuringNonBlockingTriggers
        {
            get => pauseDuringNonBlockingTriggers;
            set => pauseDuringNonBlockingTriggers = value;
        }
        public bool HasLineOfSight { get; private set; }
        public float DistanceToPlayer { get; private set; }
        public float CurrentTargetSpeed { get; private set; }
        public Vector3 LastKnownPlayerPos { get; private set; }
        public Vector3 CurrentDestination { get; private set; }
        public float DdaSpeedPenalty { get; set; } = 0f;
        public bool IsAct3StalkMode { get; set; } = false;

        private KillerAI baseKiller;
        private NavMeshAgent agent;
        private Animator animator;
        private Transform playerTransform;
        private PlayerController playerController;

        private float timeWithoutLOS;
        private float straightSprintTimer;
        private float gateRunOrCircleTimer;
        private float stareAtKillerTimer;
        private float lungeCooldown;
        private float lungeTimer;
        private float cutOffTimer;
        private float startDelayTimer;
        private float lastPlayerZ;
        private int patrolIndex;
        private bool ownsShake;
        private bool ownsDigitalGlitch;

        private static readonly Vector3[] PatrolPoints =
        {
            new Vector3(-7f, 0.05f, 10f),
            new Vector3(0f, 0.05f, -9f),
            new Vector3(-16f, 0.05f, 16f),
            new Vector3(8f, 0.05f, 6f),
            new Vector3(-6f, 0.05f, 22f)
        };

        private void Awake()
        {
            baseKiller = GetComponent<KillerAI>();
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            baseKiller.ExternalControl = true;
        }

        public void Configure(AudioClip tvStatic)
        {
            staticBurstClip = tvStatic;
            if (baseKiller != null)
            {
                baseKiller.ExternalControl = true;
                playerTransform = baseKiller.TargetPlayer;
            }
            if (PlayerBehaviorTracker.Instance != null)
                playerController = PlayerBehaviorTracker.Instance.Player;
            if (playerTransform != null)
            {
                LastKnownPlayerPos = playerTransform.position;
                lastPlayerZ = playerTransform.position.z;
            }
        }

        public void ApplyHeadStartDelay(float seconds)
        {
            startDelayTimer = Mathf.Max(startDelayTimer, seconds);
        }

        public void SetInitialPatrolTarget(Vector3 pos)
        {
            LastKnownPlayerPos = pos;
        }

        public void ForceState(KillerFsmState newState)
        {
            CurrentState = newState;
            cutOffTimer = 0f;
            lungeTimer = newState == KillerFsmState.GlitchLunge ? lungeDuration : 0f;
        }

        private void OnEnable()
        {
            if (baseKiller != null)
            {
                baseKiller.ExternalControl = true;
                playerTransform = baseKiller.TargetPlayer;
            }
            if (playerController == null && PlayerBehaviorTracker.Instance != null)
                playerController = PlayerBehaviorTracker.Instance.Player;

            if (playerTransform != null)
            {
                LastKnownPlayerPos = playerTransform.position;
                lastPlayerZ = playerTransform.position.z;
            }

            CurrentState = IsAct3StalkMode ? KillerFsmState.Stalk : KillerFsmState.Chase;
            timeWithoutLOS = 0f;
            straightSprintTimer = 0f;
            gateRunOrCircleTimer = 0f;
            stareAtKillerTimer = 0f;
            lungeTimer = 0f;
            cutOffTimer = 0f;
        }

        private void OnDisable()
        {
            ClearHorizontalShake();
            ClearDigitalGlitch();
        }

        private void Update()
        {
            if (MainManager.Instance == null || MainManager.Instance.IsPaused || baseKiller == null || baseKiller.IsKilling)
                return;

            if (playerTransform == null) playerTransform = baseKiller.TargetPlayer;
            if (playerController == null && PlayerBehaviorTracker.Instance != null)
                playerController = PlayerBehaviorTracker.Instance.Player;
            if (playerTransform == null || agent == null || !agent.isOnNavMesh)
                return;

            // Always pause if player controls are locked (notes/keypad/cutscenes);
            // optionally also pause during non-blocking flash subtitles when pauseDuringNonBlockingTriggers is enabled.
            bool shouldFreeze = MainManager.Instance.PlayerBlockLayers > 0 ||
                                (pauseDuringNonBlockingTriggers && MainManager.Instance.IsExecutingTriggers);
            if (shouldFreeze)
            {
                agent.isStopped = true;
                return;
            }

            float dt = Time.deltaTime;

            if (startDelayTimer > 0f)
            {
                startDelayTimer -= dt;
                agent.isStopped = true;
                return;
            }
            agent.isStopped = false;

            if (lungeCooldown > 0f)
                lungeCooldown -= dt;

            UpdateSensors(dt);
            EvaluateTransitions(dt);
            ExecuteCurrentState(dt);
            UpdateAtmosphereFeedback();
        }

        private void UpdateSensors(float dt)
        {
            Vector3 killerEye = transform.position + Vector3.up * 1.75f;
            Vector3 playerEye = playerController != null && playerController.PlayerCamera != null
                ? playerController.PlayerCamera.position
                : playerTransform.position + Vector3.up * 1.6f;

            Vector3 toPlayer = playerEye - killerEye;
            DistanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);

            LayerMask mask = playerController != null ? playerController.PhysicalLayer : Physics.DefaultRaycastLayers;
            bool clearRay = DistanceToPlayer <= sightRange && !Physics.Linecast(killerEye, playerEye, mask);
            if (CurrentState == KillerFsmState.Stalk)
            {
                // While stalking (e.g. right after climbing out of the well facing the gate),
                // Mira only spots the player inside her forward vision cone (or within 3.5m behind her).
                Vector3 flatToPlayer = new Vector3(toPlayer.x, 0f, toPlayer.z);
                bool inFrontCone = flatToPlayer.sqrMagnitude < 0.01f ||
                                   Vector3.Dot(transform.forward, flatToPlayer.normalized) > 0.15f;
                HasLineOfSight = clearRay && (inFrontCone || DistanceToPlayer < 3.5f);
            }
            else
            {
                HasLineOfSight = clearRay;
            }

            if (HasLineOfSight)
            {
                LastKnownPlayerPos = playerTransform.position;
                timeWithoutLOS = 0f;
            }
            else
            {
                timeWithoutLOS += dt;
            }

            // Detect player staring back at the Drowned
            bool lookingAtKiller = false;
            if (HasLineOfSight && playerController != null && playerController.PlayerCamera != null)
            {
                Vector3 toKiller = (killerEye - playerEye).normalized;
                lookingAtKiller = Vector3.Dot(playerController.PlayerCamera.forward, toKiller) > 0.78f;
            }

            if (lookingAtKiller)
                stareAtKillerTimer += dt;
            else
                stareAtKillerTimer = Mathf.Max(0f, stareAtKillerTimer - dt * 2f);

            // Detect sustained sprinting / fleeing toward the gate or kiting around the well
            bool sprinting = playerController != null && playerController.CurrentState == PlayerState.Sprint;
            if (sprinting)
                straightSprintTimer += dt;
            else
                straightSprintTimer = Mathf.Max(0f, straightSprintTimer - dt * 1.5f);

            float deltaZ = playerTransform.position.z - lastPlayerZ;
            lastPlayerZ = playerTransform.position.z;

            bool headingToGate = deltaZ < -0.02f && playerTransform.position.z < 12f;
            bool circlingSquare = new Vector2(playerTransform.position.x, playerTransform.position.z).magnitude < 11f && sprinting;

            if (headingToGate || circlingSquare)
                gateRunOrCircleTimer += dt;
            else
                gateRunOrCircleTimer = Mathf.Max(0f, gateRunOrCircleTimer - dt * 1.2f);
        }

        private void EvaluateTransitions(float dt)
        {
            var tracker = PlayerBehaviorTracker.Instance;
            bool heardSprint = playerController != null && playerController.CurrentState == PlayerState.Sprint && DistanceToPlayer <= hearingSprintRange;
            bool heardLoudNoise = tracker != null && (Time.time - tracker.LastLoudTime < 2.5f) && Vector3.Distance(transform.position, tracker.LastLoudPosition) <= hearingSprintRange;
            bool isCrouched = playerController != null && playerController.isCrouched;

            switch (CurrentState)
            {
                case KillerFsmState.Stalk:
                    if ((HasLineOfSight && DistanceToPlayer < 16f) || heardSprint)
                    {
                        CurrentState = KillerFsmState.Chase;
                    }
                    else if (heardLoudNoise && tracker != null)
                    {
                        LastKnownPlayerPos = tracker.LastLoudPosition;
                    }
                    break;

                case KillerFsmState.Chase:
                    if (stareAtKillerTimer >= gazeTriggerSeconds && DistanceToPlayer >= 5.5f && DistanceToPlayer <= 15f && lungeCooldown <= 0f)
                    {
                        CurrentState = KillerFsmState.GlitchLunge;
                        lungeTimer = lungeDuration;
                        lungeCooldown = lungeCooldownSeconds;
                        TriggerLungeGlitch();
                    }
                    else if (DistanceToPlayer >= 9f && DistanceToPlayer <= 24f && gateRunOrCircleTimer >= 2.8f)
                    {
                        CurrentState = KillerFsmState.CutOff;
                        cutOffTimer = 0f;
                    }
                    else if (!HasLineOfSight && timeWithoutLOS >= loseSightToStalkSeconds && (isCrouched || IsAct3StalkMode))
                    {
                        CurrentState = KillerFsmState.Stalk;
                    }
                    break;

                case KillerFsmState.CutOff:
                    cutOffTimer += dt;
                    if (DistanceToPlayer < 7f || cutOffTimer >= 3.6f || (!agent.pathPending && agent.remainingDistance < 1.5f))
                    {
                        CurrentState = KillerFsmState.Chase;
                        gateRunOrCircleTimer = 0f;
                    }
                    break;

                case KillerFsmState.GlitchLunge:
                    lungeTimer -= dt;
                    if (lungeTimer <= 0f)
                    {
                        CurrentState = KillerFsmState.Chase;
                        stareAtKillerTimer = 0f;
                        ClearDigitalGlitch();
                    }
                    break;
            }
        }

        private void ExecuteCurrentState(float dt)
        {
            Vector3 targetPos = playerTransform.position;
            float desiredSpeed = baseChaseSpeed;

            switch (CurrentState)
            {
                case KillerFsmState.Stalk:
                    desiredSpeed = stalkSpeed;
                    if (Vector3.Distance(transform.position, LastKnownPlayerPos) > 1.8f)
                    {
                        targetPos = LastKnownPlayerPos;
                    }
                    else
                    {
                        // Patrol village landmarks while searching
                        targetPos = PatrolPoints[patrolIndex % PatrolPoints.Length];
                        if (Vector3.Distance(transform.position, targetPos) < 2.2f)
                            patrolIndex = (patrolIndex + 1) % PatrolPoints.Length;
                    }
                    break;

                case KillerFsmState.Chase:
                    float rubberBonus = Mathf.InverseLerp(3f, 8f, straightSprintTimer) * (maxRubberBandSpeed - baseChaseSpeed);
                    desiredSpeed = (IsAct3StalkMode ? baseChaseSpeed - 0.25f : baseChaseSpeed) + rubberBonus;
                    targetPos = playerTransform.position;
                    break;

                case KillerFsmState.CutOff:
                    desiredSpeed = cutOffSpeed;
                    Vector3 vel = playerController != null ? playerController.HorizontalVelocity : Vector3.zero;
                    Vector3 predicted = playerTransform.position + vel * interceptLeadTime;
                    if (playerTransform.position.z < -4f && vel.z < -1.5f)
                    {
                        // Bias interception toward the village gate choke point
                        predicted = Vector3.Lerp(predicted, new Vector3(0f, 0.05f, -18.5f), 0.45f);
                    }
                    if (NavMesh.SamplePosition(predicted, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                        targetPos = hit.position;
                    else
                        targetPos = playerTransform.position;
                    break;

                case KillerFsmState.GlitchLunge:
                    desiredSpeed = lungeSpeed;
                    targetPos = playerTransform.position;
                    break;
            }

            CurrentTargetSpeed = Mathf.Max(2.6f, desiredSpeed - DdaSpeedPenalty);
            agent.speed = CurrentTargetSpeed;
            CurrentDestination = targetPos;
            agent.SetDestination(targetPos);

            if (animator != null)
                animator.speed = Mathf.Clamp(CurrentTargetSpeed / 4.5f, 0.7f, 1.55f);
        }

        private void TriggerLungeGlitch()
        {
            if (playerController != null && !MainManager.Instance.IsExecutingTriggers)
            {
                playerController.SetDigitalGlitch(0.45f);
                ownsDigitalGlitch = true;
            }
            if (staticBurstClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(staticBurstClip);
        }

        private void ClearDigitalGlitch()
        {
            if (ownsDigitalGlitch && playerController != null)
            {
                playerController.SetDigitalGlitch(0f);
                ownsDigitalGlitch = false;
            }
        }

        private void UpdateAtmosphereFeedback()
        {
            if (playerController == null || MainManager.Instance.IsExecutingTriggers) return;

            if (DistanceToPlayer < 8.5f && CurrentState != KillerFsmState.Stalk)
            {
                float intensity = Mathf.InverseLerp(8.5f, 2.2f, DistanceToPlayer) * 0.07f;
                playerController.SetHorizontalShake(intensity);
                ownsShake = true;
            }
            else if (ownsShake)
            {
                ClearHorizontalShake();
            }
        }

        private void ClearHorizontalShake()
        {
            if (ownsShake && playerController != null)
            {
                playerController.SetHorizontalShake(0f);
                ownsShake = false;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = HasLineOfSight ? Color.red : Color.yellow;
            if (playerTransform != null)
                Gizmos.DrawLine(transform.position + Vector3.up * 1.75f, playerTransform.position + Vector3.up * 1.6f);

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(LastKnownPlayerPos, 0.6f);

            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(CurrentDestination, 0.75f);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.5f, CurrentDestination + Vector3.up * 0.5f);
        }
    }
}
