using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Central visceral jumpscare & horror sting engine for ASHGROVE.
    /// Delivers sharp multi-frame strobe flashes, aggressive PS1 VHS breakdown,
    /// camera FOV punch, and layered audio stings for Keypad, Phone, Graveyard, and Killer jumpscares.
    /// </summary>
    public class ScareEffectsController : MonoBehaviour
    {
        public static ScareEffectsController Instance { get; private set; }

        [Header("Scene & UI References")]
        [SerializeField] private Image flashOverlay;
        [SerializeField] private GameObject phoneFigure;
        [SerializeField] private KillerAI killerAI;

        [Header("Scare Audio Clips")]
        [SerializeField] private AudioClip jumpscareHitClip;
        [SerializeField] private AudioClip droneStingClip;
        [SerializeField] private AudioClip tvStaticClip;
        [SerializeField] private AudioClip whisperClip;

        private AudioSource scareAudio;
        private CinemachineCamera playerVcam;
        private float defaultFov = 60f;
        private bool fovModified;
        private bool phoneFigureWasActive;
        private Coroutine activeScareRoutine;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            BindRuntimeComponents();
        }

        private void BindRuntimeComponents()
        {
            if (killerAI != null)
            {
                killerAI.OnPlayerCaught -= HandleKillerCaught;
                killerAI.OnPlayerCaught += HandleKillerCaught;
            }

            if (scareAudio == null)
            {
                scareAudio = gameObject.AddComponent<AudioSource>();
                scareAudio.spatialBlend = 0f;
                scareAudio.playOnAwake = false;
                scareAudio.volume = 1f;
            }
            if (MainManager.Instance != null && MainManager.Instance.EffectsMixerGroup != null)
                scareAudio.outputAudioMixerGroup = MainManager.Instance.EffectsMixerGroup;

            if (flashOverlay == null)
                CreateFlashOverlay();

            var player = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;
            if (player == null && MainManager.Instance != null) player = MainManager.Instance.Player;
            if (player != null && player.PlayerCamera != null)
            {
                playerVcam = player.PlayerCamera.GetComponent<CinemachineCamera>();
                if (playerVcam != null)
                    defaultFov = playerVcam.Lens.FieldOfView;
            }
        }

        public void Configure(
            GameObject pFigure,
            KillerAI killer,
            AudioClip hitClip,
            AudioClip droneClip,
            AudioClip staticClip,
            AudioClip whispers)
        {
            if (killerAI != null)
                killerAI.OnPlayerCaught -= HandleKillerCaught;

            phoneFigure = pFigure;
            killerAI = killer;
            jumpscareHitClip = hitClip;
            droneStingClip = droneClip;
            tvStaticClip = staticClip;
            whisperClip = whispers;

            BindRuntimeComponents();
        }

        private void OnDisable()
        {
            if (killerAI != null)
                killerAI.OnPlayerCaught -= HandleKillerCaught;
            RestoreFovIfModified();
            SetFlashColor(Color.clear);
        }

        private void RestoreFovIfModified()
        {
            if (fovModified && playerVcam != null)
            {
                var lens = playerVcam.Lens;
                lens.FieldOfView = defaultFov;
                playerVcam.Lens = lens;
            }
            fovModified = false;
        }

        private void Update()
        {
            // Enhance the existing Post Office PhoneFigure jumpscare automatically when it activates
            if (phoneFigure != null)
            {
                bool activeNow = phoneFigure.activeInHierarchy;
                if (activeNow && !phoneFigureWasActive)
                {
                    TriggerSharpScare(0.75f, 0.55f, true, false);
                }
                phoneFigureWasActive = activeNow;
            }
        }

        private void HandleKillerCaught()
        {
            TriggerSharpScare(1.0f, 0.85f, true, true);
        }

        /// <summary>
        /// Triggers a sharp visceral horror jumpscare (strobe flash, VHS glitch spike, FOV punch, layered audio).
        /// </summary>
        public void TriggerSharpScare(float intensity = 0.9f, float duration = 0.65f, bool playHitAudio = true, bool skipFovPunch = false)
        {
            if (activeScareRoutine != null)
            {
                StopCoroutine(activeScareRoutine);
                activeScareRoutine = null;
                RestoreFovIfModified();
                SetFlashColor(Color.clear);
            }
            activeScareRoutine = StartCoroutine(SharpScareRoutine(intensity, duration, playHitAudio, skipFovPunch));
        }

        private IEnumerator SharpScareRoutine(float intensity, float duration, bool playHitAudio, bool skipFovPunch)
        {
            var player = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;

            // Layered audio punch
            if (scareAudio != null)
            {
                if (playHitAudio && jumpscareHitClip != null)
                    scareAudio.PlayOneShot(jumpscareHitClip, 1.0f);
                if (tvStaticClip != null)
                    scareAudio.PlayOneShot(tvStaticClip, 0.72f * intensity);
                if (droneStingClip != null)
                    scareAudio.PlayOneShot(droneStingClip, 0.80f * intensity);
            }

            // Violent PS1/VHS visual breakdown
            if (player != null)
            {
                player.SetDigitalGlitch(0.75f * intensity);
                player.SetScanLineJitter(0.65f * intensity);
                player.SetColorDrift(0.70f * intensity);
                player.SetHorizontalShake(0.42f * intensity);
                player.SetVerticalJump(0.28f * intensity);
                player.SetHorizontalRipple(0.28f * intensity);
            }

            // Instant sharp FOV punch
            if (!skipFovPunch && playerVcam != null)
            {
                fovModified = true;
                var lens = playerVcam.Lens;
                lens.FieldOfView = Mathf.Max(36f, defaultFov - 13f * intensity);
                playerVcam.Lens = lens;
            }

            // Rapid multi-frame strobe flash (cold white -> pitch black -> deep blood crimson -> black -> fade)
            Color[] strobe =
            {
                new Color(0.85f, 0.92f, 1.0f, 0.58f * intensity),
                new Color(0f, 0f, 0f, 0.75f),
                new Color(0.72f, 0.02f, 0.02f, 0.72f * intensity),
                new Color(0f, 0f, 0f, 0.60f),
                new Color(0.55f, 0.0f, 0.02f, 0.50f * intensity)
            };

            float stepTime = 0.045f;
            for (int i = 0; i < strobe.Length; i++)
            {
                SetFlashColor(strobe[i]);
                yield return new WaitForSeconds(stepTime);
            }

            // Rapid decay back to normal
            float remaining = Mathf.Max(0.15f, duration - strobe.Length * stepTime);
            float t = 0f;
            Color startCol = strobe[strobe.Length - 1];
            while (t < remaining)
            {
                t += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(t / remaining);
                SetFlashColor(new Color(startCol.r, startCol.g, startCol.b, startCol.a * k));

                if (!skipFovPunch && playerVcam != null)
                {
                    var lens = playerVcam.Lens;
                    lens.FieldOfView = Mathf.Lerp(defaultFov, Mathf.Max(36f, defaultFov - 13f * intensity), k * k);
                    playerVcam.Lens = lens;
                }

                if (player != null)
                {
                    player.SetDigitalGlitch(0.65f * intensity * k);
                    player.SetScanLineJitter(0.55f * intensity * k);
                    player.SetColorDrift(0.60f * intensity * k);
                    player.SetHorizontalShake(0.35f * intensity * k);
                    player.SetVerticalJump(0.20f * intensity * k);
                    player.SetHorizontalRipple(0.20f * intensity * k);
                }
                yield return null;
            }

            SetFlashColor(Color.clear);
            RestoreFovIfModified();
            if (player != null)
            {
                player.SetDigitalGlitch(0f);
                player.SetScanLineJitter(0f);
                player.SetColorDrift(0f);
                player.SetHorizontalShake(0f);
                player.SetVerticalJump(0f);
                player.SetHorizontalRipple(0f);
            }
            activeScareRoutine = null;
        }

        private void SetFlashColor(Color c)
        {
            if (flashOverlay != null)
                flashOverlay.color = c;
        }

        private void CreateFlashOverlay()
        {
            if (flashOverlay != null) return;
            GameObject canvas = GameObject.Find("Canvas");
            if (canvas == null) return;

            GameObject go = new GameObject("ScareFlashOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            go.transform.SetAsLastSibling();

            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;

            flashOverlay = go.GetComponent<Image>();
            flashOverlay.color = Color.clear;
            flashOverlay.raycastTarget = false;
        }
    }
}
