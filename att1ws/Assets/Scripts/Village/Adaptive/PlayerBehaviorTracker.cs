using System.Collections.Generic;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    public enum VillageZone
    {
        Road,
        Gate,
        Square,
        WardenHouse,
        PostOffice,
        NorthHouse,
        Graveyard,
        AbandonedHouse,
        Alley,
        Backyard
    }

    /// <summary>
    /// Central player telemetry hub used by all 6 adaptive AI mechanics.
    /// Tracks noise/sprint behavior, rolling sprint ratio, exploration, lore reads, and task stall time.
    /// </summary>
    public class PlayerBehaviorTracker : MonoBehaviour
    {
        public static PlayerBehaviorTracker Instance { get; private set; }

        [Header("Noise Model")]
        [SerializeField] private float sprintGainPerSecond = 0.20f;
        [SerializeField] private float walkGainPerSecond = 0.02f;
        [SerializeField] private float calmDecayPerSecond = 0.12f;
        [SerializeField] private float loudSurfaceStepBonus = 0.04f;
        [SerializeField] private float sprintWindowSeconds = 30f;

        public PlayerController Player { get; private set; }
        public float NoiseLevel { get; private set; }
        public float SprintRatio { get; private set; }
        public float TimeSinceTaskProgress { get; private set; }
        public int LoreReadCount { get; private set; }
        public int ExplorationCount { get; private set; }
        public int CurrentAct { get; private set; } = 1;
        public bool IsFinalChaseActive { get; private set; }
        public bool IsStalkingPhaseActive { get; private set; }
        public Vector3 LastLoudPosition { get; private set; }
        public float LastLoudTime { get; private set; } = -999f;
        public VillageZone CurrentZone { get; private set; } = VillageZone.Road;

        private readonly Queue<(float time, bool sprinting)> sprintSamples = new Queue<(float, bool)>();
        private readonly HashSet<string> countedLore = new HashSet<string>();
        private readonly HashSet<string> countedExploration = new HashSet<string>();
        private float sampleTimer;

        private void Awake()
        {
            Instance = this;
        }

        public void Initialize(PlayerController player)
        {
            if (Player != null)
                Player.OnFootstep -= HandleFootstep;

            Player = player;
            if (Player != null)
            {
                Player.OnFootstep += HandleFootstep;
                LastLoudPosition = Player.transform.position;
            }
        }

        private void OnEnable()
        {
            Interactable.OnAnyInteracted += HandleAnyInteracted;
            if (MainManager.Instance != null)
                MainManager.Instance.OnTaskChanged += HandleTaskChanged;
        }

        private void Start()
        {
            if (Player == null && MainManager.Instance != null)
                Initialize(MainManager.Instance.Player);

            if (MainManager.Instance != null)
            {
                MainManager.Instance.OnTaskChanged -= HandleTaskChanged;
                MainManager.Instance.OnTaskChanged += HandleTaskChanged;
            }
        }

        private void OnDisable()
        {
            if (Player != null)
                Player.OnFootstep -= HandleFootstep;

            Interactable.OnAnyInteracted -= HandleAnyInteracted;
            if (MainManager.Instance != null)
                MainManager.Instance.OnTaskChanged -= HandleTaskChanged;
        }

        private void Update()
        {
            if (MainManager.Instance == null || MainManager.Instance.IsPaused || Player == null)
                return;

            float dt = Time.deltaTime;
            CurrentZone = ClassifyZone(Player.transform.position);

            if (!MainManager.Instance.IsExecutingTriggers && MainManager.Instance.PlayerBlockLayers == 0)
            {
                TimeSinceTaskProgress += dt;

                switch (Player.CurrentState)
                {
                    case PlayerState.Sprint:
                        NoiseLevel = Mathf.Clamp01(NoiseLevel + sprintGainPerSecond * dt);
                        LastLoudPosition = Player.transform.position;
                        LastLoudTime = Time.time;
                        break;
                    case PlayerState.Walk:
                        NoiseLevel = Mathf.Clamp01(NoiseLevel + walkGainPerSecond * dt);
                        break;
                    default:
                        NoiseLevel = Mathf.Clamp01(NoiseLevel - calmDecayPerSecond * dt);
                        break;
                }

                sampleTimer += dt;
                if (sampleTimer >= 0.25f)
                {
                    sampleTimer = 0f;
                    float now = Time.time;
                    sprintSamples.Enqueue((now, Player.CurrentState == PlayerState.Sprint));
                    while (sprintSamples.Count > 0 && now - sprintSamples.Peek().time > sprintWindowSeconds)
                        sprintSamples.Dequeue();

                    int sprintCount = 0;
                    foreach (var s in sprintSamples)
                        if (s.sprinting) sprintCount++;

                    SprintRatio = sprintSamples.Count > 0 ? (float)sprintCount / sprintSamples.Count : 0f;
                }
            }
        }

        private void HandleFootstep(PlayerState state, SurfaceType surface)
        {
            if (state != PlayerState.Sprint) return;

            if (surface == SurfaceType.Gravel || surface == SurfaceType.Rock || surface == SurfaceType.Wood || surface == SurfaceType.Metal)
            {
                NoiseLevel = Mathf.Clamp01(NoiseLevel + loudSurfaceStepBonus);
            }
            LastLoudPosition = Player.transform.position;
            LastLoudTime = Time.time;
        }

        private void HandleTaskChanged(string task, bool added)
        {
            TimeSinceTaskProgress = 0f;
        }

        private void HandleAnyInteracted(Interactable item)
        {
            if (item == null) return;
            string n = item.gameObject.name;
            string parentName = item.transform.parent != null ? item.transform.parent.name : "";

            // Story-managed locations register their own canonical IDs in VillageStoryController (avoid double-counting)
            if (n == "UnmarkedGraveSpot" || n == "BoardedDoor" || (n == "Door" && parentName == "House_North"))
                return;

            if (n.Contains("Notice") || n.Contains("Diary") || n.Contains("Note") || n.Contains("Letter"))
            {
                if (countedLore.Add(n))
                    LoreReadCount++;
            }
            else if (n.Contains("Car") || n.Contains("Boarded") || n.Contains("Grave") || n.Contains("Door"))
            {
                if (countedExploration.Add(!string.IsNullOrEmpty(parentName) ? parentName + "/" + n : n))
                    ExplorationCount++;
            }
        }

        public void RegisterLoreRead(string id)
        {
            if (countedLore.Add(id))
                LoreReadCount++;
        }

        public void RegisterExploration(string id)
        {
            if (countedExploration.Add(id))
                ExplorationCount++;
        }

        public void SetAct(int act)
        {
            if (act > CurrentAct)
            {
                CurrentAct = act;
                TimeSinceTaskProgress = 0f;
            }
        }

        public void SetStalkingPhase(bool active) => IsStalkingPhaseActive = active;
        public void SetFinalChase(bool active) => IsFinalChaseActive = active;
        public void ResetTaskProgressTimer() => TimeSinceTaskProgress = 0f;
        public void ForceNoiseLevel(float value) => NoiseLevel = Mathf.Clamp01(value);

        public static VillageZone ClassifyZone(Vector3 pos)
        {
            if (pos.z < -25f) return VillageZone.Road;
            if (pos.z < -17f) return VillageZone.Gate;
            if (pos.x >= 5.2f && pos.x <= 7.6f && pos.z >= 10f && pos.z <= 26.5f) return VillageZone.Alley;
            if (pos.x > 7.2f && pos.z > 10.5f) return VillageZone.Backyard;
            if (pos.x < -14f && pos.z > 22f) return VillageZone.Graveyard;
            if (pos.x < -6f && pos.z > 13f) return VillageZone.AbandonedHouse;
            if (pos.x >= -3f && pos.x <= 6f && pos.z > 13f) return VillageZone.NorthHouse;
            if (pos.x < -8.5f && pos.z > -4f && pos.z < 6f) return VillageZone.WardenHouse;
            if (pos.x > 8.5f && pos.z > -4f && pos.z < 6f) return VillageZone.PostOffice;
            return VillageZone.Square;
        }
    }
}
