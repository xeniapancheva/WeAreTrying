using System.Collections;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Mechanic 3 (Simple): "Nervous Lockpicking".
    /// Monitors wrong code entries on the shed keypad (FourDigitKeypad).
    /// Immediately on the 1st wrong code: flickers the shed door lamp, glitches/locks the keypad briefly,
    /// exits zoomed focus if needed, and spawns Mira right beside the keypad in the player's field of view!
    /// </summary>
    public class KeypadStressAdapter : MonoBehaviour
    {
        [Header("Thresholds")]
        [SerializeField] private int stressThreshold = 1;
        [SerializeField] private int apparitionThreshold = 1;
        [SerializeField] private float lockoutSeconds = 3.5f;
        [SerializeField] private float apparitionDuration = 3.2f;

        public int WrongAttempts { get; private set; }
        public bool IsLockedOut => keypad != null && keypad.IsTemporarilyLocked;

        [Header("Scene References")]
        [SerializeField] private FourDigitKeypad keypad;
        [SerializeField] private LightFlicker shedDoorLamp;
        [SerializeField] private GameObject alleyFigure;
        [SerializeField] private AudioClip lampFlickerClip;
        [SerializeField] private AudioClip whisperClip;

        private AudioSource sideSource;
        private Coroutine apparitionRoutine;

        private void Start()
        {
            BindKeypadAndAudio();
        }

        private void BindKeypadAndAudio()
        {
            if (keypad != null)
            {
                keypad.OnWrongAttempt -= HandleWrongAttempt;
                keypad.OnCorrectAttempt -= HandleCorrectAttempt;
                keypad.OnWrongAttempt += HandleWrongAttempt;
                keypad.OnCorrectAttempt += HandleCorrectAttempt;
            }

            if (sideSource == null)
            {
                var go = new GameObject("KeypadSideWhisper");
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(13.95f, 1.5f, 20.15f);
                sideSource = go.AddComponent<AudioSource>();
                sideSource.spatialBlend = 0.85f;
                sideSource.maxDistance = 20f;
                sideSource.playOnAwake = false;
            }
            if (MainManager.Instance != null && MainManager.Instance.EffectsMixerGroup != null)
                sideSource.outputAudioMixerGroup = MainManager.Instance.EffectsMixerGroup;
        }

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
            BindKeypadAndAudio();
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
                shedDoorLamp.FlickerBurst(2.4f);

            if (lampFlickerClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(lampFlickerClip);

            if (keypad != null)
                keypad.LockTemporarily(lockoutSeconds);

            if (sideSource != null && whisperClip != null)
                sideSource.PlayOneShot(whisperClip, 1.0f);

            if (count >= apparitionThreshold && alleyFigure != null)
            {
                if (apparitionRoutine != null) StopCoroutine(apparitionRoutine);
                apparitionRoutine = StartCoroutine(ShowMiraBesideKeypad());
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

        private IEnumerator ShowMiraBesideKeypad()
        {
            // Place Mira right beside the keypad (south corner of the shed wall, directly in front-right view of the player)
            Vector3 besideKeypadPos = new Vector3(13.95f, 0.05f, 20.15f);
            alleyFigure.transform.position = besideKeypadPos;
            alleyFigure.SetActive(true);

            // Pull out of zoomed keypad view so the player immediately sees Mira right beside the keypad!
            if (keypad != null && keypad.FocusController != null && keypad.FocusController.IsFocused)
                keypad.FocusController.FocusOff();

            // Wait a tiny beat for camera pull-back to reveal Mira, then hit with a sharp full jumpscare!
            yield return new WaitForSeconds(0.22f);

            var player = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;
            if (player != null)
                player.LockCameraOnTarget(alleyFigure.transform, new Vector3(0f, 1.52f, 0f), 0.16f, 1.15f, true, true);

            if (ScareEffectsController.Instance != null)
                ScareEffectsController.Instance.TriggerSharpScare(0.95f, 0.72f, true, false);

            yield return new WaitForSeconds(apparitionDuration);
            if (alleyFigure != null)
                alleyFigure.SetActive(false);
            apparitionRoutine = null;
        }
    }
}
