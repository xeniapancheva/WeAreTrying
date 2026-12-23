using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Smoothly balances exploration WindAmbience volume/pitch against high-intensity Chase music.
    /// Assigned directly on --- SYSTEMS ---/VillageDirector in Village.unity.
    /// </summary>
    public class VillageAmbienceController : MonoBehaviour
    {
        [Header("Audio References")]
        [SerializeField] private AudioSource ambienceSource;
        [SerializeField] private AudioClip explorationWindClip;

        [Header("Mix Settings")]
        [SerializeField] private float explorationVolume = 0.65f;
        [SerializeField] private float explorationPitch = 0.96f;
        [SerializeField] private float chaseVolume = 1.0f;
        [SerializeField] private float chasePitch = 1.0f;

        private void Start()
        {
            if (ambienceSource != null && explorationWindClip != null)
            {
                if (ambienceSource.clip == null || ambienceSource.clip.name.Contains("Ambience"))
                {
                    ambienceSource.clip = explorationWindClip;
                    ambienceSource.volume = explorationVolume;
                    ambienceSource.pitch = explorationPitch;
                    if (!ambienceSource.isPlaying)
                        ambienceSource.Play();
                }
            }
        }

        private void Update()
        {
            if (ambienceSource == null || !ambienceSource.isPlaying || ambienceSource.clip == null)
                return;

            bool isChase = ambienceSource.clip.name.Contains("Chase");
            float targetVol = isChase ? chaseVolume : explorationVolume;
            float targetPitch = isChase ? chasePitch : explorationPitch;

            ambienceSource.volume = Mathf.MoveTowards(ambienceSource.volume, targetVol, Time.deltaTime * 0.8f);
            ambienceSource.pitch = Mathf.MoveTowards(ambienceSource.pitch, targetPitch, Time.deltaTime * 0.5f);
        }
    }
}
