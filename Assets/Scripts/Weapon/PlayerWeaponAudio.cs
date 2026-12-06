using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class PlayerWeaponAudio : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float volume = 0.65f;

    private static readonly Dictionary<string, string> ClipNames = new Dictionary<string, string>
    {
        { "AK47", "AK47 발사" },
        { "M249", "M249 발사" },
        { "Rocket Launcher", "로켓런처 발사" },
        { "Shotgun", "샷건 발사" },
        { "Axe", "도끼 공격" },
        { "Swiss Dagger", "쇠지뢰 공격" },
        { "Fire Ball", "파이어볼 발사" },
        { "Guided Missile", "유도 미사일 발사" },
        { "Black Hole Gun", "블랙홀 건 발사" },
        { "Magic Gatling", "마법 게틀링 건 발사" }
    };

    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;
        audioSource.dopplerLevel = 0f;

        foreach (AudioClip clip in Resources.LoadAll<AudioClip>("WeaponAudio"))
            clips[clip.name] = clip;
    }

    public void PlayWeaponSound(string weaponName)
    {
        if (!ClipNames.TryGetValue(weaponName, out string clipName)) return;
        if (clips.TryGetValue(clipName, out AudioClip clip))
            audioSource.PlayOneShot(clip, volume);
    }
}
