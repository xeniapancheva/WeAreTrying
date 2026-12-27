using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Mechanic 2 (Simple): "Gaze into the Abyss".
    /// Detects sustained direct line-of-sight gaze at active apparitions (Dot + Linecast).
    /// Escalates PS1 analog/digital glitches and whispers; at peak duration, static apparitions lunge closer and vanish.
    /// </summary>
    public class GazeGlitchAdapter : MonoBehaviour
    {
        [Header("Gaze Detection")]
        [SerializeField] private float maxDistance = 26f;
        [SerializeField, Range(0.5f, 0.99f)] private float minLookDot = 0.88f;
        [SerializeField] private float startGlitchDelay = 0.6f;
        [SerializeField] private float peakGazeSeconds = 2.2f;
        [SerializeField] private float decayMultiplier = 2.5f;

        [Header("Reaction")]
        [SerializeField] private float maxScanLineJitter = 0.28f;
        [SerializeField] private float maxColorDrift = 0.35f;
        [SerializeField] private float maxDigitalGlitch = 0.18f;
        [SerializeField] private float staticLungeDistance = 2.5f;
        [SerializeField] private AudioClip shortGlitchClip;
        [SerializeField] private AudioClip whisperClip;

        public float CurrentGazeTime { get; private set; }
        public bool IsStaringAtTarget { get; private set; }
        public ApparitionGazeTarget ActiveTarget { get; private set; }
        public float AppliedGlitchNormalized { get; private set; }

        [Header("Scene Targets")]
        [SerializeField] private List<ApparitionGazeTarget> targets = new List<ApparitionGazeTarget>();

        private AudioSource whisperSource;
        private bool ownsGlitchOverride;
        private bool isBurstRunning;

        private void Start()
        {
            EnsureWhisperSource();
        }

        private void EnsureWhisperSource()
        {
            if (whisperSource == null)
            {
                whisperSource = gameObject.AddComponent<AudioSource>();
                whisperSource.loop = true;
                whisperSource.spatialBlend = 0f;
                whisperSource.playOnAwake = false;
                whisperSource.volume = 0f;
            }
            if (MainManager.Instance != null && MainManager.Instance.EffectsMixerGroup != null)
                whisperSource.outputAudioMixerGroup = MainManager.Instance.EffectsMixerGroup;
            whisperSource.clip = whisperClip;
        }

        public void Configure(IEnumerable<ApparitionGazeTarget> gazeTargets, AudioClip shortGlitch, AudioClip whisper)
        {
            targets.Clear();
            if (gazeTargets != null)
                targets.AddRange(gazeTargets);
            shortGlitchClip = shortGlitch;
            whisperClip = whisper;
            EnsureWhisperSource();
        }

        public void RegisterTarget(ApparitionGazeTarget target)
        {
            if (target != null && !targets.Contains(target))
                targets.Add(target);
        }

        private void OnDisable()
        {
            ClearGazeEffects(PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null);
        }

        private void ClearGazeEffects(PlayerController player)
        {
            if (ownsGlitchOverride)
            {
                ownsGlitchOverride = false;
                if (player != null)
                {
                    player.SetScanLineJitter(0f);
                    player.SetColorDrift(0f);
                    player.SetDigitalGlitch(0f);
                }
            }
            CurrentGazeTime = 0f;
            AppliedGlitchNormalized = 0f;
            IsStaringAtTarget = false;
            ActiveTarget = null;
            if (whisperSource != null && whisperSource.isPlaying)
                whisperSource.Stop();
        }

        private void Update()
        {
            var tracker = PlayerBehaviorTracker.Instance;
            if (MainManager.Instance == null || MainManager.Instance.IsPaused || tracker == null || tracker.Player == null)
                return;

            var player = tracker.Player;
            Transform cam = player.PlayerCamera;
            if (cam == null) return;

            if (isBurstRunning)
                return;

            if (MainManager.Instance.IsExecutingTriggers)
            {
                if (ownsGlitchOverride || (whisperSource != null && whisperSource.isPlaying))
                    ClearGazeEffects(player);
                return;
            }

            ApparitionGazeTarget lookedTarget = FindLookedTarget(cam, player.PhysicalLayer);
            IsStaringAtTarget = lookedTarget != null;

            if (IsStaringAtTarget)
            {
                ActiveTarget = lookedTarget;
                CurrentGazeTime += Time.deltaTime;
            }
            else
            {
                CurrentGazeTime = Mathf.Max(0f, CurrentGazeTime - Time.deltaTime * decayMultiplier);
                if (CurrentGazeTime <= 0.01f)
                    ActiveTarget = null;
            }

            float normalized = Mathf.InverseLerp(startGlitchDelay, peakGazeSeconds, CurrentGazeTime);
            AppliedGlitchNormalized = normalized;

            if (normalized > 0.001f)
            {
                ownsGlitchOverride = true;
                player.SetScanLineJitter(normalized * maxScanLineJitter);
                player.SetColorDrift(normalized * maxColorDrift);
                player.SetDigitalGlitch(normalized * maxDigitalGlitch);

                if (whisperSource != null && whisperClip != null)
                {
                    if (!whisperSource.isPlaying) whisperSource.Play();
                    whisperSource.volume = normalized * 0.65f;
                }
            }
            else if (ownsGlitchOverride)
            {
                ownsGlitchOverride = false;
                player.SetScanLineJitter(0f);
                player.SetColorDrift(0f);
                player.SetDigitalGlitch(0f);
                if (whisperSource != null && whisperSource.isPlaying)
                    whisperSource.Stop();
            }

            if (IsStaringAtTarget && ActiveTarget != null && ActiveTarget.isStaticApparition && CurrentGazeTime >= peakGazeSeconds)
            {
                StartCoroutine(StaticApparitionLungeAndVanish(ActiveTarget, player));
            }
        }

        private ApparitionGazeTarget FindLookedTarget(Transform cam, LayerMask physicalLayer)
        {
            ApparitionGazeTarget best = null;
            float bestDot = minLookDot;

            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;

                Vector3 targetPos = t.GetLookTargetPosition();
                Vector3 toTarget = targetPos - cam.position;
                float dist = toTarget.magnitude;
                if (dist > maxDistance || dist < 0.4f) continue;

                float dot = Vector3.Dot(cam.forward, toTarget / dist);
                if (dot < bestDot) continue;

                // Ensure no solid wall blocks line of sight
                if (Physics.Linecast(cam.position, targetPos, physicalLayer))
                    continue;

                bestDot = dot;
                best = t;
            }
            return best;
        }

        private IEnumerator StaticApparitionLungeAndVanish(ApparitionGazeTarget target, PlayerController player)
        {
            isBurstRunning = true;
            CurrentGazeTime = 0f;
            AppliedGlitchNormalized = 1f;

            Vector3 towardsPlayer = (player.transform.position - target.transform.position);
            towardsPlayer.y = 0f;
            if (towardsPlayer.sqrMagnitude > 0.01f)
            {
                float step = Mathf.Min(staticLungeDistance, Mathf.Max(0f, towardsPlayer.magnitude - 1.8f));
                target.transform.position += towardsPlayer.normalized * step;
            }

            player.SetDigitalGlitch(0.55f);
            player.SetScanLineJitter(0.35f);
            if (shortGlitchClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(shortGlitchClip);

            yield return new WaitForSeconds(0.25f);

            if (target != null)
                target.gameObject.SetActive(false);

            player.SetDigitalGlitch(0f);
            player.SetScanLineJitter(0f);
            player.SetColorDrift(0f);
            ownsGlitchOverride = false;
            ActiveTarget = null;
            AppliedGlitchNormalized = 0f;

            if (whisperSource != null && whisperSource.isPlaying)
                whisperSource.Stop();

            isBurstRunning = false;
        }
    }
}
