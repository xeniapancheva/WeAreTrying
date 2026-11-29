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

    public bool IsOpened => opened;
    public bool IsMoving => isMoving;
    public bool IsLocked { get; set; } = false;

    public event System.Action<BinaryMovement, bool> OnStateChanged;
    public event System.Action<BinaryMovement> OnLockedAttempt;

    private void Awake()
    {
        effectsPlayer = GetComponent<AudioSource>();

        if (Mathf.Abs(deltaScale.x * deltaScale.y * deltaScale.z) < 0.01f)
            Debug.LogError("Delta Scale of Binary Movement Cannot Be Zero: " + gameObject.name);
    }

    public void Interact()
    {
        if (IsLocked)
        {
            OnLockedAttempt?.Invoke(this);
            return;
        }

        if (!isMoving)
        {
            StartCoroutine(StartMoving());
            StartCoroutine(PlaySounds());
        }
    }

    public void ForceClose()
    {
        if (opened && !isMoving)
        {
            StartCoroutine(StartMoving());
            StartCoroutine(PlaySounds());
        }
    }

    public void ForceOpen()
    {
        if (!opened && !isMoving)
        {
            StartCoroutine(StartMoving());
            StartCoroutine(PlaySounds());
        }
    }

    private IEnumerator StartMoving()
    {
        isMoving = true;

        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        Vector3 startScale = transform.localScale;

        Vector3 endPosition = startPosition + deltaPosition * (!opened ? 1 : -1);
        Quaternion endRotation = startRotation * (!opened ? deltaRotation : Quaternion.Inverse(deltaRotation));
        Vector3 endScale = Vector3.Scale(startScale, !opened ? deltaScale :
            new Vector3(1f / deltaScale.x, 1f / deltaScale.y, 1f / deltaScale.z));

        float t = 0;
        float length = !opened ? openLength : closeLength;
        while (t < length)
        {
            transform.position = Vector3.Lerp(startPosition, endPosition, t / length);
            transform.rotation = Quaternion.Lerp(startRotation, endRotation, t / length);
            transform.localScale = Vector3.Lerp(startScale, endScale, t / length);
            t += Time.deltaTime;
            yield return null;
        }

        transform.position = endPosition;
        transform.rotation = endRotation;
        transform.localScale = endScale;

        opened = !opened;
        isMoving = false;
        OnStateChanged?.Invoke(this, opened);
    }

    private IEnumerator PlaySounds()
    {
        bool opened = this.opened;

        yield return new WaitForSeconds(!opened ? openDelay : closeDelay);

        if (effectsPlayer != null)
            effectsPlayer.PlayOneShot(!opened ? openEffect : closeEffect);
    }

}