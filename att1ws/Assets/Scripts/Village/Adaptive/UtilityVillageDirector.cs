using System.Collections;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    public enum PlayerArchetype
    {
        Balanced,
        Cautious,
        Rushed,
        Lost
    }

    /// <summary>
    /// Mechanic 5 (Complex): "The Village That Remembers" — Utility AI Horror Director.
    /// Profiles player behavior across 4 metrics and computes Utility scores [0..1] for
    /// Guide (diegetic hints), Slowdown (door slams / extra alley loop), and Suspense (shutters / breathing / window flicker).
    /// </summary>
    public class UtilityVillageDirector : MonoBehaviour
    {
        [Header("Timing & Thresholds")]
        [SerializeField] private float evaluationInterval = 2.0f;
        [SerializeField] private float directorCooldownSeconds = 24.0f;
        [SerializeField] private float lostThresholdSeconds = 45.0f;
        [SerializeField] private float minUtilityToAct = 0.60f;

        public PlayerArchetype CurrentArchetype { get; private set; } = PlayerArchetype.Balanced;
        public float UtilityGuide { get; private set; }
        public float UtilitySlowdown { get; private set; }
        public float UtilitySuspense { get; private set; }
        public float CooldownRemaining { get; private set; }
        public string LastActionDescription { get; private set; } = "Observing...";
        public float LostThresholdSeconds { get => lostThresholdSeconds; set => lostThresholdSeconds = Mathf.Max(5f, value); }

        [Header("Scene References")]
        [SerializeField] private BinaryMovement gateLeaf;
        [SerializeField] private BinaryMovement wardenDoor;
        [SerializeField] private BinaryMovement wardenShutter;
        [SerializeField] private AudioSource distantBellSource;
        [SerializeField] private AudioClip bellClip;
        [SerializeField] private AudioClip breathingClip;
        [SerializeField] private AudioClip whisperClip;
        [SerializeField] private AudioClip tvStaticClip;
        [SerializeField] private Transform streetLampsRoot;
        [SerializeField] private GameObject litWindowsRoot;

        private float evalTimer;
        private bool extraAlleyLoopUsed;

        public void Configure(
            BinaryMovement gate,
            BinaryMovement wDoor,
            BinaryMovement shutter,
            AudioSource bellSrc,
            AudioClip bell,
            AudioClip breathing,
            AudioClip whispers,
            AudioClip tvStatic,
            Transform lamps,
            GameObject litWindows)
        {
            gateLeaf = gate;
            wardenDoor = wDoor;
            wardenShutter = shutter;
            distantBellSource = bellSrc;
            bellClip = bell;
            breathingClip = breathing;
            whisperClip = whispers;
            tvStaticClip = tvStatic;
            streetLampsRoot = lamps;
            litWindowsRoot = litWindows;
        }

        private void Update()
        {
            var tracker = PlayerBehaviorTracker.Instance;
            if (MainManager.Instance == null || MainManager.Instance.IsPaused || tracker == null || tracker.Player == null)
                return;

            float dt = Time.deltaTime;
            if (CooldownRemaining > 0f)
                CooldownRemaining = Mathf.Max(0f, CooldownRemaining - dt);

            evalTimer += dt;
            if (evalTimer < evaluationInterval) return;
            evalTimer = 0f;

            EvaluateProfileAndUtilities(tracker);

            if (CooldownRemaining > 0f || tracker.IsFinalChaseActive || MainManager.Instance.IsExecutingTriggers)
                return;

            ExecuteBestUtilityAction(tracker);
        }

        private void EvaluateProfileAndUtilities(PlayerBehaviorTracker tracker)
        {
            // Utility AI scoring [0..1]
            UtilityGuide = Mathf.Clamp01(tracker.TimeSinceTaskProgress / lostThresholdSeconds);

            float lorePenalty = tracker.LoreReadCount == 0 ? 0.25f : 0f;
            float exploreOffset = tracker.ExplorationCount >= 2 ? -0.20f : 0f;
            UtilitySlowdown = Mathf.Clamp01(tracker.SprintRatio * 1.35f + lorePenalty + exploreOffset);

            float calmFactor = (1f - tracker.SprintRatio) * 0.50f;
            float loreBonus = Mathf.Min(tracker.LoreReadCount, 2) * 0.16f;
            float exploreBonus = Mathf.Min(tracker.ExplorationCount, 3) * 0.12f;
            UtilitySuspense = Mathf.Clamp01(calmFactor + loreBonus + exploreBonus);

            // Classify dominant player archetype
            if (tracker.TimeSinceTaskProgress >= lostThresholdSeconds * 0.85f)
                CurrentArchetype = PlayerArchetype.Lost;
            else if (tracker.SprintRatio >= 0.45f && (tracker.LoreReadCount == 0 || tracker.ExplorationCount == 0))
                CurrentArchetype = PlayerArchetype.Rushed;
            else if (tracker.SprintRatio < 0.25f && (tracker.LoreReadCount >= 1 || tracker.ExplorationCount >= 2))
                CurrentArchetype = PlayerArchetype.Cautious;
            else
                CurrentArchetype = PlayerArchetype.Balanced;
        }

        private void ExecuteBestUtilityAction(PlayerBehaviorTracker tracker)
        {
            float maxU = Mathf.Max(UtilityGuide, Mathf.Max(UtilitySlowdown, UtilitySuspense));
            if (maxU < minUtilityToAct) return;

            // Priority tie-break favors Guide when truly lost
            if (UtilityGuide >= minUtilityToAct && UtilityGuide >= UtilitySlowdown && UtilityGuide >= UtilitySuspense)
            {
                if (TriggerDiegeticGuide(tracker))
                    CooldownRemaining = directorCooldownSeconds;
            }
            else if (UtilitySlowdown >= UtilitySuspense)
            {
                if (TriggerSlowdownEvent(tracker))
                    CooldownRemaining = directorCooldownSeconds;
            }
            else
            {
                if (TriggerSuspenseEvent(tracker))
                    CooldownRemaining = directorCooldownSeconds;
            }
        }

        private bool TriggerDiegeticGuide(PlayerBehaviorTracker tracker)
        {
            Vector3 hintPos = ResolveCurrentObjectivePosition();
            LightFlicker nearestLamp = FindNearestLamp(hintPos);
            if (nearestLamp != null)
                nearestLamp.FlickerBurst(2.0f);

            if (distantBellSource != null && bellClip != null)
            {
                distantBellSource.transform.position = hintPos + Vector3.up * 2.5f;
                distantBellSource.PlayOneShot(bellClip, 0.75f);
            }

            LastActionDescription = $"Guide -> Flicker & sound near {PlayerBehaviorTracker.ClassifyZone(hintPos)}";
            return true;
        }

        private bool TriggerSlowdownEvent(PlayerBehaviorTracker tracker)
        {
            Vector3 p = tracker.Player.transform.position;

            // Extra alley spatial loop when sprinting recklessly into the alley
            if (!extraAlleyLoopUsed && tracker.CurrentZone == VillageZone.Alley && tracker.Player.CurrentState == PlayerState.Sprint && p.z > 18.5f)
            {
                extraAlleyLoopUsed = true;
                StartCoroutine(ExtraAlleyLoopRoutine(tracker.Player));
                LastActionDescription = "Slowdown -> Extra Alley Space Loop";
                return true;
            }

            // Slam open doors/gate shut behind a rushing player
            if (wardenDoor != null && wardenDoor.IsOpened && !wardenDoor.IsMoving)
            {
                float d = Vector3.Distance(p, wardenDoor.transform.position);
                if (d >= 4.5f && d <= 16f)
                {
                    wardenDoor.ForceClose();
                    LastActionDescription = "Slowdown -> Slammed Warden Door shut";
                    return true;
                }
            }

            if (gateLeaf != null && gateLeaf.IsOpened && !gateLeaf.IsMoving && p.z > -15f)
            {
                gateLeaf.ForceClose();
                LastActionDescription = "Slowdown -> Slammed Village Gate shut";
                return true;
            }

            return false;
        }

        private bool TriggerSuspenseEvent(PlayerBehaviorTracker tracker)
        {
            Vector3 p = tracker.Player.transform.position;

            // Breathing sound routed through MainManager AudioMixer when quietly exploring near North House
            if (Vector3.Distance(p, new Vector3(2f, 0f, 15f)) < 9f && breathingClip != null && MainManager.Instance != null)
            {
                MainManager.Instance.PlayEffect(breathingClip);
                LastActionDescription = "Suspense -> Breathing from North House";
                return true;
            }

            // Shutter slam behind a cautious player on the square
            if (wardenShutter != null && !wardenShutter.IsMoving && Vector3.Distance(p, wardenShutter.transform.position) < 16f)
            {
                wardenShutter.Interact();
                LastActionDescription = "Suspense -> Warden Shutter rattled";
                return true;
            }

            // Brief window light dip
            if (litWindowsRoot != null && litWindowsRoot.activeSelf)
            {
                StartCoroutine(DipLitWindowsRoutine());
                LastActionDescription = "Suspense -> Village windows flickered";
                return true;
            }

            return false;
        }

        private IEnumerator ExtraAlleyLoopRoutine(PlayerController player)
        {
            player.SetDigitalGlitch(0.65f);
            player.SetHorizontalShake(0.25f);
            if (tvStaticClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(tvStaticClip);

            yield return new WaitForSeconds(0.22f);
            if (MainManager.Instance == null || MainManager.Instance.PlayerBlockLayers == 0)
                player.SetPosition(new Vector3(6.25f, 0.08f, 12.6f));
            yield return new WaitForSeconds(0.30f);

            player.SetDigitalGlitch(0f);
            player.SetHorizontalShake(0f);
        }

        private IEnumerator DipLitWindowsRoutine()
        {
            // Subtle silent power dip in village windows (no misleading 2D whisper when Mira isn't nearby!)
            litWindowsRoot.SetActive(false);
            yield return new WaitForSeconds(0.32f);
            if (PlayerBehaviorTracker.Instance == null || !PlayerBehaviorTracker.Instance.IsFinalChaseActive)
                litWindowsRoot.SetActive(true);
        }

        private Vector3 ResolveCurrentObjectivePosition()
        {
            var tasks = MainManager.Instance != null ? MainManager.Instance.CurrentTasks : null;
            if (tasks != null && tasks.Count > 0)
            {
                string t = tasks[0].ToLowerInvariant();
                if (t.Contains("warden")) return new Vector3(-13f, 0f, 1f);
                if (t.Contains("post office")) return new Vector3(13f, 0f, 1f);
                if (t.Contains("north")) return new Vector3(2f, 0f, 18f);
                if (t.Contains("shed") || t.Contains("0413")) return new Vector3(16f, 0f, 22f);
                if (t.Contains("grave")) return new Vector3(-16.1f, 0f, 28.75f);
                if (t.Contains("council") || t.Contains("boarded")) return new Vector3(-11f, 0f, 18f);
                if (t.Contains("well") || t.Contains("doll")) return new Vector3(0f, 0f, 0f);
                if (t.Contains("bell")) return new Vector3(-6.2f, 0f, 8.6f);
                if (t.Contains("car") || t.Contains("run")) return new Vector3(0f, 0f, -22f);
            }
            return new Vector3(3.6f, 0f, -7.6f); // Notice board default
        }

        private LightFlicker FindNearestLamp(Vector3 pos)
        {
            if (streetLampsRoot == null) return null;
            LightFlicker best = null;
            float bestD = float.MaxValue;
            foreach (var l in streetLampsRoot.GetComponentsInChildren<LightFlicker>(true))
            {
                if (!l.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(pos, l.transform.position);
                if (d < bestD)
                {
                    bestD = d;
                    best = l;
                }
            }
            return best;
        }
    }
}
