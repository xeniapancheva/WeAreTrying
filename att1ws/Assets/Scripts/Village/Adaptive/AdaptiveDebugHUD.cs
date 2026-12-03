using UnityEngine;
using UnityEngine.InputSystem;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Live debug overlay (toggle with F3) visualizing all 6 adaptive AI mechanics in real time,
    /// plus quick demonstration hotkeys (F5-F10) for presenting every mechanic without a full playthrough.
    /// Uses the New Input System (Keyboard.current).
    /// </summary>
    public class AdaptiveDebugHUD : MonoBehaviour
    {
        [SerializeField] private bool showOnStart = false;

        private bool visible;
        private bool fastDemoLostTimer;

        private NoiseFogAdapter noiseFog;
        private GazeGlitchAdapter gazeGlitch;
        private KeypadStressAdapter keypadStress;
        private AdaptiveKillerAI killerFsm;
        private UtilityVillageDirector director;
        private RunMemoryDDA runMemory;
        private ExpandedStoryController story;
        private GameObject roadFigure;

        private GUIStyle boxStyle;
        private GUIStyle textStyle;

        public void Configure(
            NoiseFogAdapter m1,
            GazeGlitchAdapter m2,
            KeypadStressAdapter m3,
            AdaptiveKillerAI m4,
            UtilityVillageDirector m5,
            RunMemoryDDA m6,
            ExpandedStoryController storyCtrl,
            GameObject rFig)
        {
            noiseFog = m1;
            gazeGlitch = m2;
            keypadStress = m3;
            killerFsm = m4;
            director = m5;
            runMemory = m6;
            story = storyCtrl;
            roadFigure = rFig;
            visible = showOnStart;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f3Key.wasPressedThisFrame)
                visible = !visible;

            if (!visible || MainManager.Instance == null || MainManager.Instance.IsPaused)
                return;

            var tracker = PlayerBehaviorTracker.Instance;
            var player = tracker != null ? tracker.Player : null;
            if (player == null) return;

            // F5: Teleport to Square & toggle fast Lost-timer (15s vs 45s)
            if (kb.f5Key.wasPressedThisFrame)
            {
                player.SetPosition(new Vector3(-2f, 0.1f, -6f));
                fastDemoLostTimer = !fastDemoLostTimer;
                if (director != null)
                    director.LostThresholdSeconds = fastDemoLostTimer ? 15f : 45f;
                if (roadFigure != null)
                {
                    roadFigure.transform.position = new Vector3(-2f, 0.05f, 6f);
                    roadFigure.SetActive(true);
                }
            }

            // F6: Teleport to Shed Keypad (Mechanic 3)
            if (kb.f6Key.wasPressedThisFrame)
            {
                player.SetPosition(new Vector3(13.2f, 0.12f, 22.0f));
            }

            // F7: Activate Killer FSM on the Square (Mechanic 4)
            if (kb.f7Key.wasPressedThisFrame && killerFsm != null)
            {
                player.SetPosition(new Vector3(-4f, 0.1f, -6f));
                killerFsm.transform.position = new Vector3(4f, 0.05f, 10f);
                killerFsm.IsAct3StalkMode = true;
                killerFsm.gameObject.SetActive(true);
                killerFsm.ForceState(KillerFsmState.Stalk);
            }

            // F8: Give Doll & teleport near Gate (Mechanic 6 Ritual Interception)
            if (kb.f8Key.wasPressedThisFrame)
            {
                if (!MainManager.Instance.HasItem("Doll"))
                    MainManager.Instance.AddItem("Doll");
                player.SetPosition(new Vector3(0f, 0.1f, -15.5f));
            }

            // F9: Cycle DeathCount (0 -> 1 -> 2 -> 3 -> 0) to demonstrate DDA & Death Memory
            if (kb.f9Key.wasPressedThisFrame)
            {
                int next = (RunMemoryState.DeathCount + 1) % 4;
                RunMemoryState.DebugSetState(next, tracker.CurrentZone);
                runMemory?.RefreshFromDebug();
            }

            // F10: Grant True Ending items & teleport to Well
            if (kb.f10Key.wasPressedThisFrame)
            {
                if (!MainManager.Instance.HasItem(ExpandedStoryController.ItemCrowbar))
                    MainManager.Instance.AddItem(ExpandedStoryController.ItemCrowbar);
                if (!MainManager.Instance.HasItem(ExpandedStoryController.ItemCouncilKey))
                    MainManager.Instance.AddItem(ExpandedStoryController.ItemCouncilKey);
                if (!MainManager.Instance.HasItem(ExpandedStoryController.ItemLocket))
                    MainManager.Instance.AddItem(ExpandedStoryController.ItemLocket);
                if (!MainManager.Instance.HasItem(ExpandedStoryController.ItemWellHatchKey))
                    MainManager.Instance.AddItem(ExpandedStoryController.ItemWellHatchKey);
                player.SetPosition(new Vector3(0f, 0.1f, -4.5f));
            }
        }

        private void OnGUI()
        {
            if (!visible) return;

            if (boxStyle == null)
            {
                boxStyle = new GUIStyle(GUI.skin.box);
                boxStyle.normal.background = MakeTex(2, 2, new Color(0.05f, 0.07f, 0.11f, 0.86f));
                textStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    richText = true,
                    wordWrap = true
                };
                textStyle.normal.textColor = new Color(0.88f, 0.92f, 0.95f);
            }

            var tracker = PlayerBehaviorTracker.Instance;
            if (tracker == null) return;

            Rect panel = new Rect(12, 12, 470, 355);
            GUI.Box(panel, GUIContent.none, boxStyle);

            string killerState = killerFsm != null && killerFsm.gameObject.activeInHierarchy
                ? $"{killerFsm.CurrentState} | spd={killerFsm.CurrentTargetSpeed:0.00} | LOS={killerFsm.HasLineOfSight} | dist={killerFsm.DistanceToPlayer:0.0}m"
                : "Inactive";

            string info =
                $"<b><color=#ffd27d>ASHGROVE — ADAPTIVE AI HUD [F3]</color></b>\n" +
                $"Act: <b>{tracker.CurrentAct}</b> | Zone: <b>{tracker.CurrentZone}</b> | State: {(tracker.Player != null ? tracker.Player.CurrentState.ToString() : "-")}\n" +
                $"<color=#8ecae6>M1 [Noise->Fog/Lamp]:</color> Noise={tracker.NoiseLevel:0.00} | Active={noiseFog?.IsTriggered} | FogEnd={RenderSettings.fogEndDistance:0.0}m | LampOut={noiseFog?.ExtinguishedLampName}\n" +
                $"<color=#8ecae6>M2 [Gaze->Glitch]:</color> Staring={gazeGlitch?.IsStaringAtTarget} | Time={gazeGlitch?.CurrentGazeTime:0.00}s | Glitch={gazeGlitch?.AppliedGlitchNormalized:0.00}\n" +
                $"<color=#8ecae6>M3 [Keypad Stress]:</color> Wrong={keypadStress?.WrongAttempts} | Locked={keypadStress?.IsLockedOut}\n" +
                $"<color=#ffb703>M4 [Killer FSM]:</color> {killerState}\n" +
                $"<color=#ffb703>M5 [Utility Director]:</color> <b>{director?.CurrentArchetype}</b> | U(G={director?.UtilityGuide:0.00}, S={director?.UtilitySlowdown:0.00}, P={director?.UtilitySuspense:0.00}) | CD={director?.CooldownRemaining:0}s\n" +
                $"    Last: {director?.LastActionDescription} (LostTimer={tracker.TimeSinceTaskProgress:0}s / {director?.LostThresholdSeconds:0}s)\n" +
                $"<color=#ffb703>M6 [Memory & DDA]:</color> Deaths={RunMemoryState.DeathCount} | LastDeath={RunMemoryState.LastDeathZone} | -{runMemory?.ActiveDdaSpeedPenalty:0.00} spd\n" +
                $"    {runMemory?.StatusNote}\n" +
                $"<color=#a8dadc>Story:</color> Thomas={story?.ThomasSpoken} | AbandOpen={story?.AbandonedOpened} | WellFreed={story?.WellFreed}\n" +
                $"<color=#999999>Demo Keys: [F5] Square+15s Lost | [F6] Keypad | [F7] Spawn FSM | [F8] Doll+Gate | [F9] Deaths+1 | [F10] True End Items</color>";

            GUI.Label(new Rect(panel.x + 10, panel.y + 8, panel.width - 20, panel.height - 16), info, textStyle);
        }

        private static Texture2D MakeTex(int width, int height, Color col)
        {
            Color[] pix = new Color[width * height];
            for (int i = 0; i < pix.Length; i++) pix[i] = col;
            Texture2D res = new Texture2D(width, height);
            res.SetPixels(pix);
            res.Apply();
            return res;
        }
    }
}
