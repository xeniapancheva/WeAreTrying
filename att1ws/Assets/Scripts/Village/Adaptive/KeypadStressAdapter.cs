using System.Collections;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Mechanic 3 (Simple): "Nervous Lockpicking".
    /// Monitors wrong code entries on the shed keypad (FourDigitKeypad).
    /// 2+ mistakes flicker the shed door lamp, temporarily lock/glitch the keypad, and play whispers behind the player.
    /// 3+ mistakes materialize an apparition silhouette at the alley entrance behind the player.
    /// </summary>
    public class KeypadStressAdapter : MonoBehaviour
    {
        [Header("Thresholds")]
        [SerializeField] private int stressThreshold = 2;
        [SerializeField] private int apparitionThreshold = 3;
        [SerializeField] private float lockoutSeconds = 4.5f;
        [SerializeField] private float apparitionDuration = 3.5f;

        public int WrongAttempts { get; private set; }
        public bool IsLockedOut => keypad != null && keypad.IsTemporarilyLocked;

        private FourDigitKeypad keypad;
        private LightFlicker shedDoorLamp;
        private GameObject alleyFigure;
        private AudioClip lampFlickerClip;
        private AudioClip whisperClip;
        private AudioSource behindSource;
        private Coroutine apparitionRoutine;

        public void Configure(FourDigitKeypad kp, LightFlicker doorLamp, GameObject figure, AudioClip flickerClip, AudioClip whispers)
        {
            if (keypad != null)
            {
                keypad.OnWrongAttempt -= HandleWrongAttempt;
                keypad.OnCorrectAttempt -= HandleCorrectAttempt;
            }

            keypad = kp;
            shedDoorLamp = doorLamp;
            alleyFigure = figure;
            lampFlickerClip = flickerClip;
            whisperClip = whispers;

            if (keypad != null)
            {
                keypad.OnWrongAttempt += HandleWrongAttempt;
                keypad.OnCorrectAttempt += HandleCorrectAttempt;
            }

            if (behindSource == null)
            {
                var go = new GameObject("KeypadBehindWhisper");
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(8.5f, 1.5f, 23.8f);
                behindSource = go.AddComponent<AudioSource>();
                behindSource.spatialBlend = 0.85f;
                behindSource.maxDistance = 22f;
                behindSource.playOnAwake = false;
            }
        }

        private void OnDisable()
        {
            if (keypad != null)
            {
                keypad.OnWrongAttempt -= HandleWrongAttempt;
                keypad.OnCorrectAttempt -= HandleCorrectAttempt;
            }
        }

        private void HandleWrongAttempt(int count)
        {
            WrongAttempts = count;
            if (count < stressThreshold) return;

            if (shedDoorLamp != null)
                shedDoorLamp.FlickerBurst(2.2f);

            if (lampFlickerClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(lampFlickerClip);

            if (keypad != null)
                keypad.LockTemporarily(lockoutSeconds);

            if (behindSource != null && whisperClip != null)
                behindSource.PlayOneShot(whisperClip, 0.9f);

            StartCoroutine(BriefGlitchPulse());

            if (count >= apparitionThreshold && alleyFigure != null)
            {
                if (apparitionRoutine != null) StopCoroutine(apparitionRoutine);
                apparitionRoutine = StartCoroutine(ShowAlleySilhouette());
            }
        }

        private void HandleCorrectAttempt()
        {
            WrongAttempts = 0;
            if (apparitionRoutine != null)
            {
                StopCoroutine(apparitionRoutine);
                apparitionRoutine = null;
            }
            if (alleyFigure != null)
                alleyFigure.SetActive(false);
        }

        private IEnumerator BriefGlitchPulse()
        {
            var player = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;
            if (player == null) yield break;

            player.SetScanLineJitter(0.25f);
            yield return new WaitForSeconds(0.55f);
            if (MainManager.Instance != null && !MainManager.Instance.IsExecutingTriggers)
                player.SetScanLineJitter(0f);
        }

        private IEnumerator ShowAlleySilhouette()
        {
            alleyFigure.transform.position = new Vector3(7.4f, 0.05f, 24.2f);
            alleyFigure.SetActive(true);
            yield return new WaitForSeconds(apparitionDuration);
            if (alleyFigure != null)
                alleyFigure.SetActive(false);
            apparitionRoutine = null;
        }
    }
}
