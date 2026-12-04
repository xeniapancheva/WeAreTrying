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

    private void Update()
    {
        if (MainManager.Instance.IsPaused || isKilling) return;
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;

        if (!ExternalControl)
            agent.SetDestination(player.position);

        if (agent.remainingDistance < reachRange &&
            agent.pathStatus == NavMeshPathStatus.PathComplete &&
            Vector3.Distance(transform.position, player.position) < reachRange &&
            !agent.pathPending)
            StartCoroutine(Kill());
    }

    private IEnumerator Kill()
    {
        isKilling = true;

        yield return new WaitUntil(() =>
            !MainManager.Instance.IsExecutingTriggers &&
            !MainManager.Instance.IsPaused);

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