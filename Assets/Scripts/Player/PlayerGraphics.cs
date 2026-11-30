using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class PlayerGraphics : MonoBehaviour
{
    [SerializeField, Min(1f)] private float idleFramesPerSecond = 6f;
    [SerializeField, Min(1f)] private float walkFramesPerSecond = 10f;
    [SerializeField, Min(0f)] private float movementThreshold = 0.001f;
    [SerializeField, Min(0.01f)] private float effectFrameDuration = 0.035f;

    private SpriteRenderer bodyRenderer;
    private SpriteRenderer weaponRenderer;
    private SpriteRenderer effectRenderer;
    private PlayerHealth health;
    private PlayerWeaponController weaponController;
    private Sprite[] idleFrames;
    private Sprite[] walkFrames;
    private Sprite[] deathFrames;
    private readonly Dictionary<string, Sprite> weaponSprites = new Dictionary<string, Sprite>();
    private readonly Dictionary<string, Sprite[]> effectFrames = new Dictionary<string, Sprite[]>();
    private WeaponData displayedWeapon;
    private Vector3 previousPosition;
    private float animationTime;
    private int animationFrame;
    private bool wasDead;

    private void Awake()
    {
        bodyRenderer = GetComponent<SpriteRenderer>();
        health = GetComponent<PlayerHealth>();
        weaponController = GetComponent<PlayerWeaponController>();
        Transform weaponTransform = transform.Find("Weapon Aim Pivot/Test Weapon Visual");
        if (weaponTransform != null) weaponRenderer = weaponTransform.GetComponent<SpriteRenderer>();
        previousPosition = transform.position;

        idleFrames = LoadFrames("PlayerGraphics/Idle_Aim", "Player_Idle_Aim_");
        walkFrames = LoadFrames("PlayerGraphics/Walk_Aim", "Player_Walk_Aim_");
        deathFrames = LoadFrames("PlayerGraphics/Death", "Player_Death_");
        LoadWeaponSprites();
        LoadEffectFrames();
        CreateEffectRenderer();
    }

    private void Update()
    {
        bool dead = health != null && health.IsDead;
        if (dead)
        {
            if (!wasDead)
            {
                wasDead = true;
                animationFrame = 0;
                animationTime = 0f;
                bodyRenderer.sprite = FrameAt(deathFrames, 0);
            }
            else if (animationFrame < deathFrames.Length - 1)
            {
                AdvanceAnimation(deathFrames, 8f, false);
            }
        }
        else
        {
            Vector3 position = transform.position;
            bool moving = (position - previousPosition).sqrMagnitude > movementThreshold * movementThreshold;
            previousPosition = position;
            Sprite[] frames = moving ? walkFrames : idleFrames;
            AdvanceAnimation(frames, moving ? walkFramesPerSecond : idleFramesPerSecond, true);
        }

        UpdateWeaponSprite();
    }

    private void AdvanceAnimation(Sprite[] frames, float framesPerSecond, bool loop)
    {
        if (frames == null || frames.Length == 0 || bodyRenderer == null) return;
        animationTime += Time.deltaTime;
        float frameDuration = 1f / Mathf.Max(1f, framesPerSecond);
        while (animationTime >= frameDuration)
        {
            animationTime -= frameDuration;
            if (animationFrame + 1 < frames.Length) animationFrame++;
            else if (loop) animationFrame = 0;
        }
        bodyRenderer.sprite = frames[Mathf.Clamp(animationFrame, 0, frames.Length - 1)];
    }

    private void UpdateWeaponSprite()
    {
        if (weaponRenderer == null || weaponController == null) return;
        WeaponData current = weaponController.CurrentWeapon;
        if (current == displayedWeapon) return;

        displayedWeapon = current;
        if (current == null)
        {
            weaponRenderer.enabled = false;
            return;
        }

        weaponRenderer.enabled = true;
        string spriteName = GetWeaponSpriteName(current.WeaponName);
        weaponSprites.TryGetValue(spriteName, out Sprite weaponSprite);
        weaponRenderer.sprite = weaponSprite;
    }

    public void PlayAttackEffect(string weaponName)
    {
        string effectName = GetEffectName(weaponName);
        if (effectRenderer == null || !effectFrames.TryGetValue(effectName, out Sprite[] frames) || frames.Length == 0) return;
        StopAllCoroutines();
        effectRenderer.enabled = true;
        StartCoroutine(AnimateEffect(frames));
    }

    private IEnumerator AnimateEffect(Sprite[] frames)
    {
        foreach (Sprite frame in frames)
        {
            effectRenderer.sprite = frame;
            yield return new WaitForSeconds(effectFrameDuration);
        }
        effectRenderer.enabled = false;
    }

    private void CreateEffectRenderer()
    {
        Transform aimPivot = transform.Find("Weapon Aim Pivot");
        if (aimPivot == null) return;
        GameObject effect = new GameObject("Weapon Attack Effect");
        effect.transform.SetParent(aimPivot, false);
        effect.transform.localPosition = new Vector3(0.75f, 0f, 0f);
        effect.transform.localScale = Vector3.one * 0.7f;
        effectRenderer = effect.AddComponent<SpriteRenderer>();
        effectRenderer.sortingOrder = 12;
        effectRenderer.enabled = false;
    }

    private void LoadWeaponSprites()
    {
        foreach (Sprite sprite in Resources.LoadAll<Sprite>("WeaponGraphics/Sprites"))
            weaponSprites[sprite.name] = sprite;
    }

    private void LoadEffectFrames()
    {
        Sprite[] allEffects = Resources.LoadAll<Sprite>("WeaponGraphics/Effects");
        foreach (var group in allEffects
            .Where(sprite => sprite.name.Contains("_Frame_"))
            .GroupBy(sprite => sprite.name.Substring(0, sprite.name.LastIndexOf("_Frame_"))))
        {
            effectFrames[group.Key] = group.OrderBy(sprite => sprite.name, System.StringComparer.Ordinal).ToArray();
        }
    }

    private static Sprite[] LoadFrames(string folder, string prefix)
    {
        return Resources.LoadAll<Sprite>(folder)
            .Where(sprite => sprite.name.StartsWith(prefix))
            .OrderBy(sprite => sprite.name, System.StringComparer.Ordinal)
            .ToArray();
    }

    private static Sprite FrameAt(Sprite[] frames, int index)
    {
        return frames != null && frames.Length > 0 ? frames[Mathf.Clamp(index, 0, frames.Length - 1)] : null;
    }

    private static string GetWeaponSpriteName(string weaponName)
    {
        if (weaponName == "Swiss Dagger") return "Crowbar_WeaponSprite";
        if (weaponName == "Guided Missile") return "Homing_Missile_Launcher_WeaponSprite";
        if (weaponName == "Fire Ball") return "Fireball_Staff_WeaponSprite";
        return weaponName.Replace(" ", "_") + "_WeaponSprite";
    }

    private static string GetEffectName(string weaponName)
    {
        switch (weaponName)
        {
            case "AK47": return "AK47_MuzzleFlash";
            case "M249": return "M249_MuzzleFlash";
            case "Shotgun": return "Shotgun_MuzzleFlash";
            case "Rocket Launcher": return "Rocket_Launcher_LaunchFlash";
            case "Guided Missile": return "Homing_Missile_Launcher_LaunchFlash";
            case "Axe": return "Axe_SwingTrail";
            case "Swiss Dagger": return "Crowbar_SwingTrail";
            case "Fire Ball": return "Fireball_Staff_CastEffect";
            case "Black Hole Gun": return "Black_Hole_Gun_EnergyPulse";
            case "Magic Gatling": return "Magic_Gatling_EnergyPulse";
            default: return string.Empty;
        }
    }
}
