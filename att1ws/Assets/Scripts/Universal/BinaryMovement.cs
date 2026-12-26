using System.Collections;
using UnityEngine;

public class BinaryMovement : MonoBehaviour
{
    [Header("Animation")]
    [SerializeField] private bool opened = false;
    [SerializeField] private float openLength = 0.6f;
    [SerializeField] private float closeLength = 0.6f;
    [SerializeField] private float openDelay = 0f;
    [SerializeField] private float closeDelay = 0f;

    [Header("Movement")]
    [SerializeField] private Vector3 deltaPosition = Vector3.zero;
    [SerializeField] private Quaternion deltaRotation = Quaternion.identity;
    [SerializeField] private Vector3 deltaScale = Vector3.one;

    [Header("Sounds")]
    [SerializeField] private AudioClip openEffect;
    [SerializeField] private AudioClip closeEffect;

    private bool isMoving = false;
    private AudioSource effectsPlayer;
    private Coroutine moveRoutine;
    private Coroutine soundRoutine;
    private Vector3 closedPosition;
    private Quaternion closedRotation;
    private Vector3 closedScale;
    private bool baseCaptured = false;

    public bool IsOpened => opened;
    public bool IsMoving => isMoving;
    public bool IsLocked { get; set; } = false;

    public event System.Action<BinaryMovement, bool> OnStateChanged;
    public event System.Action<BinaryMovement> OnLockedAttempt;

    private void Awake()
    {
        effectsPlayer = GetComponent<AudioSource>();
        CaptureBaseTransform();

        if (Mathf.Abs(deltaScale.x * deltaScale.y * deltaScale.z) < 0.01f)
            Debug.LogError("Delta Scale of Binary Movement Cannot Be Zero: " + gameObject.name);
    }

    private void CaptureBaseTransform()
    {
        if (baseCaptured) return;
        baseCaptured = true;
        if (!opened)
        {
            closedPosition = transform.position;
            closedRotation = transform.rotation;
            closedScale = transform.localScale;
        }
        else
        {
            closedPosition = transform.position - deltaPosition;
            closedRotation = transform.rotation * Quaternion.Inverse(deltaRotation);
            closedScale = Vector3.Scale(transform.localScale, new Vector3(1f / deltaScale.x, 1f / deltaScale.y, 1f / deltaScale.z));
        }
    }

    public void Interact()
    {
        if (IsLocked)
        {
            OnLockedAttempt?.Invoke(this);
            return;
        }

        if (!isMoving)
            MoveToState(!opened);
    }

    public void ForceClose()
    {
        if (opened || isMoving)
            MoveToState(false);
    }

    public void ForceOpen()
    {
        if (!opened || isMoving)
            MoveToState(true);
    }

    public void SetOpenedImmediate(bool targetOpen)
    {
        CaptureBaseTransform();
        if (moveRoutine != null) { StopCoroutine(moveRoutine); moveRoutine = null; }
        if (soundRoutine != null) { StopCoroutine(soundRoutine); soundRoutine = null; }
        isMoving = false;
        opened = targetOpen;
        transform.position = targetOpen ? closedPosition + deltaPosition : closedPosition;
        transform.rotation = targetOpen ? closedRotation * deltaRotation : closedRotation;
        transform.localScale = targetOpen ? Vector3.Scale(closedScale, deltaScale) : closedScale;
    }

    private void MoveToState(bool targetOpen)
    {
        CaptureBaseTransform();
        if (moveRoutine != null) StopCoroutine(moveRoutine);
        if (soundRoutine != null) StopCoroutine(soundRoutine);
        moveRoutine = StartCoroutine(MoveToTargetRoutine(targetOpen));
        soundRoutine = StartCoroutine(PlaySoundsForTarget(targetOpen));
    }

    private IEnumerator MoveToTargetRoutine(bool targetOpen)
    {
        isMoving = true;

        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        Vector3 startScale = transform.localScale;

        Vector3 endPosition = targetOpen ? closedPosition + deltaPosition : closedPosition;
        Quaternion endRotation = targetOpen ? closedRotation * deltaRotation : closedRotation;
        Vector3 endScale = targetOpen ? Vector3.Scale(closedScale, deltaScale) : closedScale;

        float t = 0f;
        float length = targetOpen ? openLength : closeLength;
        while (t < length)
        {
            float k = length > 0.001f ? t / length : 1f;
            transform.position = Vector3.Lerp(startPosition, endPosition, k);
            transform.rotation = Quaternion.Lerp(startRotation, endRotation, k);
            transform.localScale = Vector3.Lerp(startScale, endScale, k);
            t += Time.deltaTime;
            yield return null;
        }

        transform.position = endPosition;
        transform.rotation = endRotation;
        transform.localScale = endScale;

        opened = targetOpen;
        isMoving = false;
        moveRoutine = null;
        OnStateChanged?.Invoke(this, opened);
    }

    private IEnumerator PlaySoundsForTarget(bool targetOpen)
    {
        yield return new WaitForSeconds(targetOpen ? openDelay : closeDelay);

        if (effectsPlayer != null)
            effectsPlayer.PlayOneShot(targetOpen ? openEffect : closeEffect);
        soundRoutine = null;
    }

}