using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Binds the scene-placed Brightness slider in the Pause OptionsPanel and supports live keyboard adjustment
    /// via '[' and ']' (or '-' and '=') during gameplay. Persists to PlayerPrefs via MainManager.
    /// </summary>
    public class BrightnessSettingsController : MonoBehaviour
    {
        [SerializeField] private Slider brightnessSlider;

        private float toastTimer;
        private string activeToastText;

        private void Start()
        {
            if (MainManager.Instance == null) return;
            MainManager.Instance.ApplyBrightness(MainManager.Instance.Data.brightness);

            if (brightnessSlider != null)
            {
                brightnessSlider.minValue = 0.75f;
                brightnessSlider.maxValue = 1.85f;
                brightnessSlider.wholeNumbers = false;
                brightnessSlider.SetValueWithoutNotify(MainManager.Instance.Data.brightness);
                brightnessSlider.onValueChanged.AddListener(OnSliderChanged);
            }
        }

        private void OnDestroy()
        {
            if (brightnessSlider != null)
                brightnessSlider.onValueChanged.RemoveListener(OnSliderChanged);
        }

        private void OnSliderChanged(float value)
        {
            if (MainManager.Instance != null)
                MainManager.Instance.SaveBrightness(value);
        }

        private void Update()
        {
            if (MainManager.Instance == null) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            float delta = 0f;
            if (kb.rightBracketKey.wasPressedThisFrame || kb.equalsKey.wasPressedThisFrame) delta = 0.1f;
            else if (kb.leftBracketKey.wasPressedThisFrame || kb.minusKey.wasPressedThisFrame) delta = -0.1f;

            if (Mathf.Abs(delta) > 0.001f)
            {
                float next = Mathf.Clamp(MainManager.Instance.Data.brightness + delta, 0.75f, 1.85f);
                MainManager.Instance.SaveBrightness(next);
                if (brightnessSlider != null)
                    brightnessSlider.SetValueWithoutNotify(next);

                int pct = Mathf.RoundToInt(next * 100f);
                activeToastText = $"Brightness: {pct}%  ([ / ] or Pause -> Options)";
                MainManager.Instance.SetPrompt(activeToastText, new Color(0.85f, 0.85f, 0.82f), true, false);
                toastTimer = 2.0f;
            }

            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f)
                {
                    if (!string.IsNullOrEmpty(activeToastText) && MainManager.Instance.CurrentSubprompt == activeToastText)
                        MainManager.Instance.SetPrompt("", Color.white, true, false);
                    activeToastText = null;
                }
            }
        }
    }
}
