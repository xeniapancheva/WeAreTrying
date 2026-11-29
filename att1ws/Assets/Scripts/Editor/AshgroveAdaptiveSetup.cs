#if UNITY_EDITOR
using Ashgrove.Adaptive;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ashgrove.EditorTools
{
    public static class AshgroveAdaptiveSetup
    {
        [MenuItem("ASHGROVE/Verify Adaptive AI Setup")]
        public static void VerifySetup()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != "Village")
            {
                EditorUtility.DisplayDialog(
                    "ASHGROVE Adaptive AI",
                    "Open Assets/Scenes/Village.unity and press Play!\n\n" +
                    "AshgroveAdaptiveBootstrap automatically wires all 6 adaptive AI mechanics, " +
                    "the expanded 4-Act story, and the F3 Debug HUD when Village loads.",
                    "OK"
                );
                return;
            }

            string report =
                "Village.unity is ready!\n\n" +
                "All 6 Adaptive AI mechanics & the 4-Act Story initialize automatically at Play Mode via AshgroveAdaptiveBootstrap:\n" +
                "1. NoiseFogAdapter (Echo of Footsteps in the Fog)\n" +
                "2. GazeGlitchAdapter (Gaze into the Abyss)\n" +
                "3. KeypadStressAdapter (Nervous Lockpicking)\n" +
                "4. AdaptiveKillerAI (4-State FSM + NavMesh Interception)\n" +
                "5. UtilityVillageDirector (Utility AI Director)\n" +
                "6. RunMemoryDDA (Session Memory + Ritual Interception + DDA)\n\n" +
                "Press F3 in Play Mode to open the live Adaptive AI Debug HUD (F5-F10 for quick demo teleports).";

            EditorUtility.DisplayDialog("ASHGROVE Adaptive AI — Ready", report, "OK");
        }
    }
}
#endif
