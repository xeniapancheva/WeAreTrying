using System.Collections;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Mechanic 6 (Complex): "Stubbornness of the Victim" — Session Memory, Ritual Interception & DDA.
    /// 1) Intercepts attempts to flee south with Mira's doll without returning it to the well.
    /// 2) Remembers previous death count and death zone across restarts (relocating apparition + voice memory).
    /// 3) Applies Dynamic Difficulty Adjustment (DDA) after 2+ deaths and compensates if the gate was left closed.
    /// </summary>
    public class RunMemoryDDA : MonoBehaviour
    {
        [Header("DDA Settings")]
        [SerializeField] private float speedPenaltyPerExtraDeath = 0.35f;
        [SerializeField] private float maxSpeedPenalty = 0.70f;
        [SerializeField] private float gateLockDuration = 6.0f;

        [Header("Scene References")]
        [SerializeField] private KillerAI killerAI;
        [SerializeField] private AdaptiveKillerAI adaptiveKiller;
        [SerializeField] private BinaryMovement gateLeaf;
        [SerializeField] private LightFlicker gateLamp;
        [SerializeField] private GameObject roadFigure;
        [SerializeField] private AudioClip bringItBackClip;
        [SerializeField] private AudioClip youCameBackClip;

        public float ActiveDdaSpeedPenalty { get; private set; }
        public bool GateBeaconProtected { get; private set; }
        public bool FleeInterceptionTriggered { get; private set; }
        public string StatusNote { get; private set; } = "First visit";

        private bool ritualCompleted;
        private bool deathMemoryWhisperPlayed;
        private float lingerAtGateTimer;
        private Coroutine interceptRoutine;

        private void Start()
        {
            if (killerAI != null)
            {
                killerAI.OnPlayerCaught -= HandlePlayerCaught;
                killerAI.OnPlayerCaught += HandlePlayerCaught;
            }
            ApplyStartOfRunMemory();
        }

        public void Configure(
            KillerAI killer,
            AdaptiveKillerAI adaptive,
            BinaryMovement gate,
            LightFlicker gLamp,
            GameObject rFigure,
            AudioClip bringBack,
            AudioClip cameBack)
        {
            if (killerAI != null)
                killerAI.OnPlayerCaught -= HandlePlayerCaught;

            killerAI = killer;
            adaptiveKiller = adaptive;
            gateLeaf = gate;
            gateLamp = gLamp;
            roadFigure = rFigure;
            bringItBackClip = bringBack;
            youCameBackClip = cameBack;

            if (killerAI != null)
                killerAI.OnPlayerCaught += HandlePlayerCaught;

            ApplyStartOfRunMemory();
        }

        private void OnDisable()
        {
            if (killerAI != null)
                killerAI.OnPlayerCaught -= HandlePlayerCaught;
        }

        public void MarkRitualCompleted()
        {
            ritualCompleted = true;

            if (interceptRoutine != null)
            {
                StopCoroutine(interceptRoutine);
                interceptRoutine = null;
                var pl = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;
                if (pl != null) pl.SetHorizontalShake(0f);
            }

            // Keep gate beacon lamp lit if DDA is active
            if (GateBeaconProtected && gateLamp != null)
                StartCoroutine(KeepGateBeaconLitRoutine());
        }

        private void ApplyStartOfRunMemory()
        {
            int deaths = RunMemoryState.DeathCount;

            if (deaths == 0)
            {
                ActiveDdaSpeedPenalty = 0f;
                GateBeaconProtected = false;
                StatusNote = "First visit (no prior deaths)";
                return;
            }

            // Rule B: Relocate RoadFigure toward the zone of last death
            if (roadFigure != null)
            {
                Vector3 markPos = GetApparitionPosForZone(RunMemoryState.LastDeathZone);
                roadFigure.transform.position = markPos;
            }

            // Rule C: DDA kicks in at 2+ deaths
            if (deaths >= 2)
            {
                ActiveDdaSpeedPenalty = Mathf.Min(maxSpeedPenalty, (deaths - 1) * speedPenaltyPerExtraDeath);
                GateBeaconProtected = true;
                StatusNote = $"DDA Active: -{ActiveDdaSpeedPenalty:0.00} speed, Gate Beacon ON (Deaths={deaths}, Last={RunMemoryState.LastDeathZone})";
            }
            else
            {
                ActiveDdaSpeedPenalty = 0f;
                GateBeaconProtected = false;
                StatusNote = $"Village Remembers: Last death in {RunMemoryState.LastDeathZone} (Deaths=1)";
            }

            if (adaptiveKiller != null)
                adaptiveKiller.DdaSpeedPenalty = ActiveDdaSpeedPenalty;
        }

        public void RefreshFromDebug()
        {
            ApplyStartOfRunMemory();
        }

        private void Update()
        {
            var tracker = PlayerBehaviorTracker.Instance;
            if (MainManager.Instance == null || MainManager.Instance.IsPaused || tracker == null || tracker.Player == null)
                return;

            Vector3 p = tracker.Player.transform.position;

            // Whisper memory upon re-entering village gate after a prior death
            if (!deathMemoryWhisperPlayed && RunMemoryState.DeathCount >= 1 && p.z > -21f && p.z < -16f)
            {
                deathMemoryWhisperPlayed = true;
                if (youCameBackClip != null)
                    MainManager.Instance.PlayEffect(youCameBackClip);
            }

            // Rule A: Intercept player attempting to flee to the car with Mira's doll
            bool hasDoll = MainManager.Instance.HasItem("Doll");
            if (hasDoll && !ritualCompleted && p.z < -14f)
            {
                if (!FleeInterceptionTriggered)
                {
                    FleeInterceptionTriggered = true;
                    if (interceptRoutine != null) StopCoroutine(interceptRoutine);
                    interceptRoutine = StartCoroutine(InterceptDollEscapeRoutine(tracker.Player));
                }
                else if (gateLeaf != null && !gateLeaf.IsLocked)
                {
                    // Keep the gate locked as long as the player tries to flee with the doll
                    if (gateLeaf.IsOpened) gateLeaf.ForceClose();
                    gateLeaf.IsLocked = true;
                }

                lingerAtGateTimer += Time.deltaTime;
                if (lingerAtGateTimer > 5f && adaptiveKiller != null && killerAI != null)
                {
                    if (!killerAI.gameObject.activeSelf)
                    {
                        killerAI.gameObject.SetActive(true);
                        var kAgent = killerAI.GetComponent<UnityEngine.AI.NavMeshAgent>();
                        if (kAgent != null && kAgent.enabled && !kAgent.isOnNavMesh)
                        {
                            if (UnityEngine.AI.NavMesh.SamplePosition(killerAI.transform.position, out UnityEngine.AI.NavMeshHit hit, 5f, UnityEngine.AI.NavMesh.AllAreas))
                                kAgent.Warp(hit.position);
                        }
                    }
                    adaptiveKiller.ForceState(KillerFsmState.Chase);
                }
            }
            else
            {
                lingerAtGateTimer = 0f;
            }
        }

        private IEnumerator InterceptDollEscapeRoutine(PlayerController player)
        {
            StatusNote = "Ritual Violation: Blocked escape with Doll!";

            if (gateLeaf != null)
            {
                if (gateLeaf.IsOpened)
                    gateLeaf.ForceClose();
                gateLeaf.IsLocked = true;
            }

            player.SetHorizontalShake(0.30f);
            if (bringItBackClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(bringItBackClip);

            QueueLine("Her", "Bring it back to me. To the well.", false, true, 2.8f);
            QueueLine("You", "The gate slammed shut... She won't let me leave with the doll.", true, true, 2.5f);

            yield return new WaitForSeconds(0.6f);
            if (player != null)
                player.SetHorizontalShake(0f);

            yield return new WaitForSeconds(gateLockDuration);
            // Never unlock the gate if the Act IV ritual has started (VillageStoryController owns the gate lock)
            // or if the player is still carrying the doll.
            if (!ritualCompleted && gateLeaf != null && (MainManager.Instance == null || !MainManager.Instance.HasItem("Doll")))
                gateLeaf.IsLocked = false;

            interceptRoutine = null;
        }

        private IEnumerator KeepGateBeaconLitRoutine()
        {
            yield return new WaitForSeconds(1.4f);
            if (gateLamp != null)
                gateLamp.TurnOn();
        }

        private void HandlePlayerCaught()
        {
            var tracker = PlayerBehaviorTracker.Instance;
            Vector3 pos = tracker != null && tracker.Player != null ? tracker.Player.transform.position : Vector3.zero;
            VillageZone zone = PlayerBehaviorTracker.ClassifyZone(pos);
            RunMemoryState.RecordDeath(zone, pos);
        }

        private static Vector3 GetApparitionPosForZone(VillageZone zone)
        {
            switch (zone)
            {
                case VillageZone.Graveyard: return new Vector3(-16.5f, 0.05f, 23.5f);
                case VillageZone.Alley: return new Vector3(6.25f, 0.05f, 16.0f);
                case VillageZone.Square: return new Vector3(-2.5f, 0.05f, -5.5f);
                case VillageZone.Gate: return new Vector3(0.4f, 0.05f, -20.5f);
                default: return new Vector3(0.3f, 0.04f, -25.2f);
            }
        }

        private static void QueueLine(string speaker, string text, bool sub, bool flash, float len)
        {
            if (MainManager.Instance == null) return;
            var trig = new Trigger
            {
                triggerType = TriggerType.DisplayDialogue,
                displayDialogueSpeaker = speaker,
                displayDialogueContent = text,
                displayDialogueSub = sub,
                displayDialogueFlash = flash,
                displayDialogueSkippable = !flash,
                displayDialogueFlashLength = len
            };
            MainManager.Instance.AddTrigger(trig);
        }
    }
}
