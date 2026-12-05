
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class BGMManager : MonoBehaviour
{
    [Header("Music Clips")]
    [SerializeField] private AudioClip defaultBGM;
    [SerializeField] private AudioClip bossBGM;

    [Header("Boss Room")]
    [SerializeField] private RoomSystem bossRoom;

    [Header("Audio Settings")]
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.35f;

    [Header("Debug")]
    [SerializeField] private bool showDebugLog = true;

    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.loop = true;
        audioSource.spatialBlend = 0f;
        audioSource.volume = volume;
    }

    private void OnEnable()
    {
        if (bossRoom != null)
        {
            RoomSystem.CurrentRoomChanged += HandleRoomChanged;
        }

        if (bossRoom != null &&
            RoomSystem.CurrentRoom == bossRoom &&
            bossBGM != null)
        {
            PlayBGM(bossBGM);
        }
        else
        {
            PlayBGM(defaultBGM);
        }
    }

    private void OnDisable()
    {
        RoomSystem.CurrentRoomChanged -= HandleRoomChanged;

        if (audioSource != null)
        {
            audioSource.Stop();
        }
    }

    private void HandleRoomChanged(RoomSystem room)
    {
        // 통로에서는 기존 음악을 유지합니다.
        if (room == null)
        {
            return;
        }

        if (room == bossRoom && bossBGM != null)
        {
            PlayBGM(bossBGM);
        }
        else
        {
            PlayBGM(defaultBGM);
        }
    }

    private void PlayBGM(AudioClip clip)
    {
        if (clip == null)
        {
            return;
        }

        // 같은 음악이 재생 중이라면
        // 처음부터 다시 재생하지 않습니다.
        if (audioSource.clip == clip &&
            audioSource.isPlaying)
        {
            return;
        }

        audioSource.Stop();
        audioSource.clip = clip;
        audioSource.Play();

        if (showDebugLog)
        {
            Debug.Log($"[BGMManager] BGM 재생: {clip.name}", this);
        }
    }

    public void SetVolume(float newVolume)
    {
        volume = Mathf.Clamp01(newVolume);
        audioSource.volume = volume;
    }
}
