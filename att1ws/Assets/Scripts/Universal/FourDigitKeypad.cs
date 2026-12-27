using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class FourDigitKeypad : MonoBehaviour
{
    [Header("Sounds")]
    [SerializeField] private AudioClip correctEffect;
    [SerializeField] private AudioClip wrongEffect;
    [SerializeField] private AudioClip typeEffect;

    [Header("Events")]
    [SerializeField] private UnityEvent correctEvent;
    [SerializeField] private UnityEvent wrongEvent;

    [Header("Displays")]
    [SerializeField] private TextMeshPro[] displays;
    [SerializeField] private int[] correctCode = { 0, 0, 0, 0 };
    private int displayIndex = -1;
    private int[] displayNumbers = { -1, -1, -1, -1 };

    public int WrongAttempts { get; private set; } = 0;
    public bool IsTemporarilyLocked { get; private set; } = false;

    public event System.Action<int> OnWrongAttempt;
    public event System.Action OnCorrectAttempt;
    

    [Header("Keys")]
    [SerializeField] private GameObject[] digitKeys;
    [SerializeField] private GameObject submitKey;
    [SerializeField] private GameObject deleteKey;
    [SerializeField] private bool autoSubmitOnFourthDigit = true;

    private FocusOnObject focusOn;
    public FocusOnObject FocusController => focusOn;

    private GameInput input;
    private InputAction submitAction;
    private InputAction deleteAction;
    private InputAction[] digitActions;

    private AudioSource effectsPlayer;

    private bool playSound;
    private Coroutine autoSubmitRoutine;

    private void Awake()
    {
        focusOn = GetComponent<FocusOnObject>();

        input = new GameInput();
        submitAction = input.Game.Submit;
        deleteAction = input.Game.Delete;

        digitActions = new InputAction[]
        {
            input.Game.Digit0,
            input.Game.Digit1,
            input.Game.Digit2,
            input.Game.Digit3,
            input.Game.Digit4,
            input.Game.Digit5,
            input.Game.Digit6,
            input.Game.Digit7,
            input.Game.Digit8,
            input.Game.Digit9,
        };

        effectsPlayer = GetComponent<AudioSource>();
    }

    private void OnEnable()
    {
        input.Enable();
        if (autoSubmitOnFourthDigit && submitKey != null)
            submitKey.SetActive(false);
        if (!IsTemporarilyLocked)
            ClearDisplayDigits();
    }

    private void ClearDisplayDigits()
    {
        for (int i = 0; i < displayNumbers.Length; i++)
            displayNumbers[i] = -1;
        displayIndex = -1;
        if (displays != null)
        {
            for (int i = 0; i < displays.Length; i++)
                if (displays[i] != null) displays[i].text = "";
        }
    }

    private void Start()
    {
        if (autoSubmitOnFourthDigit && submitKey != null)
            submitKey.SetActive(false);
    }

    private void OnDisable()
    {
        input.Disable();
        if (autoSubmitRoutine != null)
        {
            StopCoroutine(autoSubmitRoutine);
            autoSubmitRoutine = null;
            IsTemporarilyLocked = false;
        }
    }

    private void OnDestroy()
    {
        input?.Dispose();
    }

    private void Update()
    {
        if (focusOn != null && !focusOn.IsFocused) return;
        if (MainManager.Instance == null || MainManager.Instance.IsPaused || MainManager.Instance.IsExecutingTriggers || IsTemporarilyLocked) return;

        playSound = false;

        for (int i = 0; i <= 9; i++) if (digitActions[i].WasPressedThisFrame()) PressDigit(i);
        if (deleteAction.WasPressedThisFrame()) PressDelete();
        if (!autoSubmitOnFourthDigit && submitAction.WasPressedThisFrame()) PressSubmit();

        GameObject interactedKey = focusOn.InteractedObject();
        if (interactedKey != null)
        {
            for (int i = 0; i <= 9; i++) if (interactedKey == digitKeys[i]) PressDigit(i);
            if (interactedKey == deleteKey) PressDelete();
            if (!autoSubmitOnFourthDigit && interactedKey == submitKey) PressSubmit();
        }

        if (playSound) effectsPlayer.PlayOneShot(typeEffect);
    }

    private void PressDigit(int num)
    {
        playSound = true;

        if (displayIndex <= 2)
        {
            displayIndex++;
            displayNumbers[displayIndex] = num;
            displays[displayIndex].text = num.ToString();

            if (autoSubmitOnFourthDigit && displayIndex == 3)
            {
                if (autoSubmitRoutine != null) StopCoroutine(autoSubmitRoutine);
                autoSubmitRoutine = StartCoroutine(AutoSubmitAfterBriefPause());
            }
        }
    }

    private IEnumerator AutoSubmitAfterBriefPause()
    {
        IsTemporarilyLocked = true;
        yield return new WaitForSeconds(0.18f);
        autoSubmitRoutine = null;
        IsTemporarilyLocked = false;
        if (focusOn != null && !focusOn.IsFocused) yield break;
        PressSubmit();
    }

    private void PressDelete()
    {
        playSound = true;

        if (displayIndex >= 0)
        {
            displayNumbers[displayIndex] = -1;
            displays[displayIndex].text = "";
            displayIndex--;
        }
    }

    private void PressSubmit()
    {
        playSound = true;

        if (displayNumbers.SequenceEqual(correctCode))
        {
            WrongAttempts = 0;
            correctEvent.Invoke();
            effectsPlayer.PlayOneShot(correctEffect);
            OnCorrectAttempt?.Invoke();
        }
        else
        {
            WrongAttempts++;
            wrongEvent.Invoke();
            effectsPlayer.PlayOneShot(wrongEffect);
            OnWrongAttempt?.Invoke(WrongAttempts);
        }
    }

    public void LockTemporarily(float duration)
    {
        if (!gameObject.activeInHierarchy) return;
        StartCoroutine(TemporaryLockRoutine(duration));
    }

    private IEnumerator TemporaryLockRoutine(float duration)
    {
        IsTemporarilyLocked = true;
        string[] glitchChars = { "E", "R", "R", "!" };
        float elapsed = 0f;
        bool toggle = false;

        while (elapsed < duration)
        {
            toggle = !toggle;
            for (int i = 0; i < displays.Length; i++)
            {
                if (displays[i] != null)
                    displays[i].text = toggle ? glitchChars[i % glitchChars.Length] : "-";
            }
            yield return new WaitForSeconds(0.18f);
            elapsed += 0.18f;
        }

        for (int i = 0; i < displayNumbers.Length; i++)
            displayNumbers[i] = -1;
        displayIndex = -1;

        for (int i = 0; i < displays.Length; i++)
        {
            if (displays[i] != null)
                displays[i].text = "";
        }

        IsTemporarilyLocked = false;
    }
}