using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

public class KillerAI : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform player;

    [Header("Cameras")]
    [SerializeField] private CinemachineBrain brain;
    [SerializeField] private GameObject jumpscareCamera;

    [Header("Settings")]
    [SerializeField] private float reachRange = 2f;
    [SerializeField] private float jumpscareTime = 0.1f;

    [Header("Sounds")]
    [SerializeField] private AudioClip movingEffect;
    [SerializeField] private AudioClip jumpScareEffect;

    [Header("Kill Event")]
    [SerializeField] private UnityEvent killEvent;

    private bool isKilling = false;

    private NavMeshAgent agent;
    private AudioSource effectsPlayer;

    private CinemachineBlendDefinition blendStyle;

    public bool ExternalControl { get; set; } = false;
    public bool IsKilling => isKilling;
    public Transform TargetPlayer => player;
    public NavMeshAgent Agent => agent;
    public AudioSource EffectsAudio => effectsPlayer;
    public float ReachRange => reachRange;
    public event System.Action OnPlayerCaught;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        effectsPlayer = GetComponent<AudioSource>();

        effectsPlayer.clip = movingEffect;
        effectsPlayer.Play();

        blendStyle = new CinemachineBlendDefinition(
            CinemachineBlendDefinition.Styles.EaseInOut,
            jumpscareTime
        );
    }

    private bool killCancelled = false;

    public void CancelKillAndDisable()
    {
        killCancelled = true;
        isKilling = true;
        StopAllCoroutines();
        if (effectsPlayer != null) effectsPlayer.Stop();
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
        enabled = false;
    }

    private void Update()
    {
        if (MainManager.Instance == null || MainManager.Instance.IsPaused || isKilling || killCancelled) return;
        if (MainManager.Instance.PlayerBlockLayers > 0) return;
        if (agent == null || !agent.enabled || !agent.isOnNavMesh || agent.isStopped) return;

        if (!ExternalControl)
            agent.SetDestination(player.position);

        float dist = Vector3.Distance(transform.position, player.position);
        if (dist >= reachRange) return;

        bool canCatch = !agent.pathPending &&
                        agent.remainingDistance < reachRange &&
                        agent.pathStatus == NavMeshPathStatus.PathComplete;

        if (!canCatch && ExternalControl)
        {
            // During CutOff/Stalk, destination may not be player.position — allow catching if unobstructed in close reach
            Vector3 from = transform.position + Vector3.up * 1.2f;
            Vector3 to = player.position + Vector3.up * 1.2f;
            LayerMask mask = MainManager.Instance.Player != null
                ? MainManager.Instance.Player.PhysicalLayer
                : Physics.DefaultRaycastLayers;
            canCatch = !Physics.Linecast(from, to, mask, QueryTriggerInteraction.Ignore);
        }

        if (canCatch)
            StartCoroutine(Kill());
    }

    private IEnumerator Kill()
    {
        isKilling = true;

        if (agent != null && agent.enabled && agent.isOnNavMesh)
            agent.isStopped = true;

        // If a non-blocking subtitle/dialogue is running, cancel it so the kill triggers immediately instead of stalling
        if (MainManager.Instance != null && MainManager.Instance.IsExecutingTriggers && MainManager.Instance.PlayerBlockLayers == 0)
            MainManager.Instance.CancelActiveDialogue();

        yield return new WaitUntil(() =>
            killCancelled ||
            MainManager.Instance == null ||
            (!MainManager.Instance.IsExecutingTriggers && !MainManager.Instance.IsPaused));

        // Abort if disabled/cancelled, player entered a protected state/ending, or player escaped far away while waiting
        if (killCancelled || !enabled || !gameObject.activeInHierarchy || MainManager.Instance == null ||
            MainManager.Instance.PlayerBlockLayers > 0 ||
            (player != null && Vector3.Distance(transform.position, player.position) > reachRange + 0.85f))
        {
            isKilling = false;
            if (!killCancelled && enabled && agent != null && agent.enabled && agent.isOnNavMesh)
                agent.isStopped = false;
            yield break;
        }

        if (effectsPlayer != null && jumpScareEffect != null)
            effectsPlayer.PlayOneShot(jumpScareEffect);

        if (agent != null && agent.enabled && agent.isOnNavMesh)
            agent.isStopped = true;

        brain.DefaultBlend = blendStyle;
        jumpscareCamera.SetActive(true);
        if (brain.ActiveVirtualCamera is MonoBehaviour activeCam && activeCam != null)
            activeCam.gameObject.SetActive(false);

        MainManager.Instance.BlockPlayer(true);

        OnPlayerCaught?.Invoke();
        killEvent.Invoke();
    }
}