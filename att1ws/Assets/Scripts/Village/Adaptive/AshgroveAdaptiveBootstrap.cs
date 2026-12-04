using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Automatically initializes and wires all 6 Adaptive AI mechanics and the expanded 4-Act story
    /// whenever the "Village" scene loads (works in Editor Play Mode and standalone builds with zero manual setup).
    /// </summary>
    public static class AshgroveAdaptiveBootstrap
    {
        private const string AdaptiveRootName = "--- ADAPTIVE AI ---";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterSceneHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;

            Scene active = SceneManager.GetActiveScene();
            if (active.name == "Village")
                WireVillageScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "Village")
                WireVillageScene();
        }

        public static void WireVillageScene()
        {
            if (GameObject.Find(AdaptiveRootName) != null)
                return;

            var mainManager = Object.FindFirstObjectByType<MainManager>();
            if (mainManager == null) return;

            GameObject root = new GameObject(AdaptiveRootName);

            // Scene references
            Transform env = FindRootTransform("--- ENVIRONMENT ---");
            Transform mech = FindRootTransform("--- MECHANICS ---");
            Transform lightRoot = FindRootTransform("--- LIGHTING ---");

            Transform houses = env != null ? env.Find("Houses") : null;
            Transform streetLamps = env != null ? env.Find("StreetLamps") : null;
            Transform gateLeafT = env != null ? env.Find("VillageGate/GateLeaf") : null;
            Transform gateLampT = env != null ? env.Find("VillageGate/LampPost") : null;
            Transform wardenDoorT = houses != null ? houses.Find("House_Warden/Door") : null;
            Transform wardenShutterT = houses != null ? houses.Find("House_Warden/Shutter") : null;
            Transform shedLampT = houses != null ? houses.Find("Shed/ShedDoorLamp/Light") : null;

            Transform items = mech != null ? mech.Find("Items") : null;
            Transform apparitions = mech != null ? mech.Find("Apparitions") : null;
            Transform killerT = mech != null ? mech.Find("Killer") : null;
            Transform keypadT = mech != null ? mech.Find("Keypad") : null;
            Transform bellT = mech != null ? mech.Find("Story/DistantBell") : null;
            Transform litWindowsT = lightRoot != null ? lightRoot.Find("LitWindows") : null;

            GameObject roadFigure = apparitions != null && apparitions.Find("RoadFigure") != null ? apparitions.Find("RoadFigure").gameObject : null;
            GameObject alleyFigure = apparitions != null && apparitions.Find("AlleyFigure") != null ? apparitions.Find("AlleyFigure").gameObject : null;
            GameObject phoneFigure = apparitions != null && apparitions.Find("PhoneFigure") != null ? apparitions.Find("PhoneFigure").gameObject : null;

            // Resolve already-loaded AudioClips from the Village scene (with Editor fallback)
            AudioClip lampFlickerClip = FindAudioClip("SFX_LampFlicker");
            AudioClip shortGlitchClip = FindAudioClip("ShortGlitch");
            AudioClip whisperClip = FindAudioClip("SFX_GhostWhispers");
            AudioClip tvStaticClip = FindAudioClip("SFX_TvStatic");
            AudioClip bellClip = FindAudioClip("SFX_BellToll");
            AudioClip breathingClip = FindAudioClip("SFX_BreathingDoor");
            AudioClip bringBackClip = FindAudioClip("Mira_Phone_05_BringItBack");
            AudioClip cameBackClip = FindAudioClip("Mira_Ghost_01_YouCameBack");
            AudioClip itemClip = FindAudioClip("Item");
            AudioClip openDoorClip = FindAudioClip("OpenDoor");
            AudioClip carEscapeClip = FindAudioClip("SFX_CarEscape");
            AudioClip paperClip = FindAudioClip("Paper");
            AudioClip jumpscareHitClip = FindAudioClip("SFX_JumpscareHit");
            AudioClip droneStingClip = FindAudioClip("SFX_DroneSting");
            AudioClip windAmbienceClip = FindAudioClip("WindAmbience");
            AudioClip crowbarPryClip = FindAudioClip("SFX_CrowbarPry");

            // 0. Core Telemetry + Brightness Slider + Atmosphere Dressing (scary well, furnished interiors, clean wind ambience)
            var tracker = root.AddComponent<PlayerBehaviorTracker>();
            tracker.Initialize(mainManager.Player);

            var brightness = root.AddComponent<BrightnessSettingsController>();
            brightness.SetupInPauseMenu();

            var dresser = root.AddComponent<VillageAtmosphereDresser>();
            dresser.ApplyDressing(env, lightRoot, houses, mainManager, windAmbienceClip, openDoorClip, itemClip);

            // 1. Mechanic 1 (Simple): Echo of Footsteps in the Fog
            var m1NoiseFog = root.AddComponent<NoiseFogAdapter>();
            m1NoiseFog.Configure(streetLamps, lampFlickerClip);

            // 2. Mechanic 2 (Simple): Gaze into the Abyss
            var gazeTargets = new List<ApparitionGazeTarget>();
            AddGazeTarget(roadFigure, true, gazeTargets);
            AddGazeTarget(alleyFigure, true, gazeTargets);
            if (killerT != null)
                AddGazeTarget(killerT.gameObject, false, gazeTargets);

            var m2Gaze = root.AddComponent<GazeGlitchAdapter>();
            m2Gaze.Configure(gazeTargets, shortGlitchClip, whisperClip);

            // 3. Mechanic 3 (Simple): Nervous Lockpicking (1st wrong code -> Mira jumpscare beside keypad)
            var m3Keypad = root.AddComponent<KeypadStressAdapter>();
            m3Keypad.Configure(
                keypadT != null ? keypadT.GetComponent<FourDigitKeypad>() : null,
                shedLampT != null ? shedLampT.GetComponent<LightFlicker>() : null,
                alleyFigure,
                lampFlickerClip,
                whisperClip
            );

            // 4. Mechanic 4 (Complex): Hunt of the Drowned (Adaptive 4-state FSM)
            KillerAI baseKiller = killerT != null ? killerT.GetComponent<KillerAI>() : null;
            AdaptiveKillerAI m4KillerFsm = null;
            if (killerT != null && baseKiller != null)
            {
                m4KillerFsm = killerT.GetComponent<AdaptiveKillerAI>();
                if (m4KillerFsm == null)
                    m4KillerFsm = killerT.gameObject.AddComponent<AdaptiveKillerAI>();
                m4KillerFsm.Configure(tvStaticClip);
            }

            // Visceral Jumpscare Enhancer (Phone, Keypad, Graveyard, Killer catch)
            var scares = root.AddComponent<ScareEffectsController>();
            scares.Configure(phoneFigure, baseKiller, jumpscareHitClip, droneStingClip, tvStaticClip, whisperClip);

            // 5. Mechanic 5 (Complex): The Village That Remembers (Utility AI Director)
            BinaryMovement gateLeaf = gateLeafT != null ? gateLeafT.GetComponent<BinaryMovement>() : null;
            var m5Director = root.AddComponent<UtilityVillageDirector>();
            m5Director.Configure(
                gateLeaf,
                wardenDoorT != null ? wardenDoorT.GetComponent<BinaryMovement>() : null,
                wardenShutterT != null ? wardenShutterT.GetComponent<BinaryMovement>() : null,
                bellT != null ? bellT.GetComponent<AudioSource>() : null,
                bellClip,
                breathingClip,
                whisperClip,
                tvStaticClip,
                streetLamps,
                litWindowsT != null ? litWindowsT.gameObject : null
            );

            // 6. Mechanic 6 (Complex): Stubbornness of the Victim (Memory + Ritual Interception + DDA)
            var m6Memory = root.AddComponent<RunMemoryDDA>();
            m6Memory.Configure(
                baseKiller,
                m4KillerFsm,
                gateLeaf,
                gateLampT != null ? gateLampT.GetComponentInChildren<LightFlicker>(true) : null,
                roadFigure,
                bringBackClip,
                cameBackClip
            );

            // Expanded 4-Act Variant B Story Controller (5 physical notes + Graveyard->Council->Well Hatch Key + Mira climb-out)
            Transform carT = env != null ? env.Find("Car") : null;
            var story = root.AddComponent<ExpandedStoryController>();
            story.Configure(
                houses,
                items,
                apparitions,
                mech,
                carT != null ? carT.gameObject : null,
                killerT != null ? killerT.gameObject : null,
                m4KillerFsm,
                m6Memory,
                m2Gaze,
                gateLeaf,
                dresser.WarningBellObject,
                dresser.WellHatch,
                breathingClip,
                bellClip,
                itemClip,
                openDoorClip,
                whisperClip,
                carEscapeClip,
                paperClip,
                crowbarPryClip
            );

            // Live Debug HUD (F3) & Demo Hotkeys (F5-F10)
            var hud = root.AddComponent<AdaptiveDebugHUD>();
            hud.Configure(m1NoiseFog, m2Gaze, m3Keypad, m4KillerFsm, m5Director, m6Memory, story, roadFigure);

            // Update UI hints for LMB note closing and keypad without OK button
            UpdateUiHintsAndKeypad(keypadT);
        }

        private static void UpdateUiHintsAndKeypad(Transform keypadT)
        {
            // Hide Submit (OK) button immediately on keypad even before it is enabled
            if (keypadT != null)
            {
                Transform submitBtn = keypadT.Find("Buttons/Submit");
                if (submitBtn != null)
                    submitBtn.gameObject.SetActive(false);
            }

            // Update NoticeScreen close hint to LMB
            GameObject canvas = GameObject.Find("Canvas");
            if (canvas != null)
            {
                Transform closeHint = canvas.transform.Find("NoticeScreen/CloseHint");
                if (closeHint != null)
                {
                    var tmp = closeHint.GetComponent<TMPro.TextMeshProUGUI>();
                    if (tmp != null) tmp.text = "[LMB] Close";
                }
            }
        }

        private static void AddGazeTarget(GameObject go, bool isStatic, List<ApparitionGazeTarget> list)
        {
            if (go == null) return;
            var target = go.GetComponent<ApparitionGazeTarget>();
            if (target == null)
                target = go.AddComponent<ApparitionGazeTarget>();
            target.isStaticApparition = isStatic;
            list.Add(target);
        }

        private static Transform FindRootTransform(string rootName)
        {
            GameObject go = GameObject.Find(rootName);
            return go != null ? go.transform : null;
        }

        private static AudioClip FindAudioClip(string clipName)
        {
            AudioClip[] loaded = Resources.FindObjectsOfTypeAll<AudioClip>();
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null && loaded[i].name == clipName)
                    return loaded[i];
            }

#if UNITY_EDITOR
            string[] guids = UnityEditor.AssetDatabase.FindAssets($"{clipName} t:AudioClip");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                AudioClip clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null && clip.name == clipName)
                    return clip;
            }
#endif
            return null;
        }
    }
}
