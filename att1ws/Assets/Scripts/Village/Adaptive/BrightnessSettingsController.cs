using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Adds a Brightness slider directly into the Pause OptionsPanel (cloned from EffectsSlider)
    /// and supports live keyboard adjustment via '[' and ']' (or '-' and '=') during gameplay.
    /// Drives the PS1/GameView shader's _Brightness property and persists to PlayerPrefs.
    /// </summary>
    public class BrightnessSettingsController : MonoBehaviour
    {
        private Slider brightnessSlider;
        private float toastTimer;

        public void SetupInPauseMenu()
        {
            if (MainManager.Instance == null) return;
            MainManager.Instance.ApplyBrightness(MainManager.Instance.Data.brightness);

            GameObject canvas = GameObject.Find("Canvas");
            if (canvas == null) return;

            Transform content = canvas.transform.Find("PausedScreen/OptionsPanel/Viewport/Content");
            if (content == null || content.Find("BrightnessSlider") != null) return;

            Transform effectsLabel = content.Find("Effects");
            Transform effectsSliderT = content.Find("EffectsSlider");
            if (effectsLabel == null || effectsSliderT == null) return;

            // Clone Effects label & slider to match the exact UI style and anchors
            GameObject labelGo = Instantiate(effectsLabel.gameObject, content);
            labelGo.name = "Brightness";
            var labelRt = (RectTransform)labelGo.transform;
            labelRt.anchoredPosition = ((RectTransform)effectsLabel).anchoredPosition + new Vector2(0f, -54f);
            var tmp = labelGo.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null) tmp.text = "Brightness";
            foreach (var loc in labelGo.GetComponentsInChildren<UnityEngine.Localization.Components.LocalizeStringEvent>(true))
                Destroy(loc);

            GameObject sliderGo = Instantiate(effectsSliderT.gameObject, content);
            sliderGo.name = "BrightnessSlider";
            var sliderRt = (RectTransform)sliderGo.transform;
            sliderRt.anchoredPosition = ((RectTransform)effectsSliderT).anchoredPosition + new Vector2(0f, -54f);

            brightnessSlider = sliderGo.GetComponent<Slider>();
            if (brightnessSlider != null)
            {
                brightnessSlider.onValueChanged = new Slider.SliderEvent();
                brightnessSlider.minValue = 0.75f;
                brightnessSlider.maxValue = 1.85f;
                brightnessSlider.wholeNumbers = false;
                brightnessSlider.value = MainManager.Instance.Data.brightness;
                brightnessSlider.onValueChanged.AddListener(OnSliderChanged);
            }

            // Expand scroll content slightly so the Brightness row sits cleanly inside the viewport
            var contentRt = (RectTransform)content;
            contentRt.sizeDelta = new Vector2(contentRt.sizeDelta.x, contentRt.sizeDelta.y + 62f);

            var panelRt = (RectTransform)canvas.transform.Find("PausedScreen/OptionsPanel");
            if (panelRt != null)
                panelRt.sizeDelta = new Vector2(panelRt.sizeDelta.x, Mathf.Min(305f, panelRt.sizeDelta.y + 52f));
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
                MainManager.Instance.SetPrompt($"Brightness: {pct}%  ([ / ] or Pause -> Options)", new Color(0.85f, 0.85f, 0.82f), true, false);
                toastTimer = 2.0f;
            }

            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f)
                    MainManager.Instance.SetPrompt("", Color.white, true, false);
            }
        }
    }
}
