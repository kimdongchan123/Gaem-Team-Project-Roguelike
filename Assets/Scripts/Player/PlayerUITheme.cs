using System.Collections.Generic;
using UnityEngine;

// The resource asset references the existing Korean font so builds include its font data.
public class PlayerUITheme : ScriptableObject
{
    [SerializeField] private Font koreanFont;
    [SerializeField] private Sprite ak47Sprite;
    [SerializeField] private Sprite axeSprite;

    private static readonly Dictionary<string, Sprite> FallbackIcons = new Dictionary<string, Sprite>();
    private static Dictionary<string, Sprite> resourceWeaponSprites;

    public static Font GetFont()
    {
        PlayerUITheme theme = Resources.Load<PlayerUITheme>("PlayerUITheme");
        return theme != null && theme.koreanFont != null ? theme.koreanFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    public static string WeaponDisplayNameWithGrade(WeaponData weapon)
    {
        return weapon == null ? string.Empty : $"[{weapon.GradeName}] {weapon.DisplayName}";
    }

    public static Sprite GetWeaponIcon(WeaponData weapon)
    {
        if (weapon == null)
        {
            return null;
        }
        if (weapon.WeaponSprite != null)
        {
            return weapon.WeaponSprite;
        }

        EnsureResourceWeaponSpritesLoaded();
        if (resourceWeaponSprites != null)
        {
            string spriteName = GetWeaponSpriteName(weapon.WeaponName);
            if (!string.IsNullOrEmpty(spriteName) && resourceWeaponSprites.TryGetValue(spriteName, out Sprite found) && found != null)
            {
                return found;
            }
            string idSpriteName = GetWeaponSpriteName(weapon.WeaponId);
            if (!string.IsNullOrEmpty(idSpriteName) && resourceWeaponSprites.TryGetValue(idSpriteName, out Sprite foundById) && foundById != null)
            {
                return foundById;
            }
        }

        PlayerUITheme theme = Resources.Load<PlayerUITheme>("PlayerUITheme");
        if (theme != null)
        {
            if (weapon.WeaponId == "AK47" && theme.ak47Sprite != null)
            {
                return theme.ak47Sprite;
            }
            if (weapon.WeaponId == "Axe" && theme.axeSprite != null)
            {
                return theme.axeSprite;
            }
        }

        string key = $"weapon:{weapon.AttackType}:{(int)weapon.WeaponGrade}:{(weapon.IsMagicWeapon ? 1 : 0)}";
        if (!FallbackIcons.TryGetValue(key, out Sprite sprite) || sprite == null)
        {
            sprite = CreateWeaponFallbackIcon(weapon);
            FallbackIcons[key] = sprite;
        }
        return sprite;
    }

    private static void EnsureResourceWeaponSpritesLoaded()
    {
        if (resourceWeaponSprites != null && resourceWeaponSprites.Count > 0)
        {
            return;
        }

        resourceWeaponSprites = new Dictionary<string, Sprite>();
        foreach (Sprite s in Resources.LoadAll<Sprite>("WeaponGraphics/Sprites"))
        {
            if (s != null)
            {
                resourceWeaponSprites[s.name] = s;
            }
        }
    }

    private static string GetWeaponSpriteName(string weaponName)
    {
        if (string.IsNullOrEmpty(weaponName))
        {
            return string.Empty;
        }
        if (weaponName == "Swiss Dagger") return "Crowbar_WeaponSprite";
        if (weaponName == "Guided Missile") return "Homing_Missile_Launcher_WeaponSprite";
        if (weaponName == "Fire Ball") return "Fireball_Staff_WeaponSprite";
        return weaponName.Replace(" ", "_") + "_WeaponSprite";
    }

    public static Sprite GetConsumableIcon(ConsumableData item)
    {
        if (item == null)
        {
            return null;
        }

        string key = $"consumable:{item.Effect}";
        if (!FallbackIcons.TryGetValue(key, out Sprite sprite) || sprite == null)
        {
            Color fill = item.Effect == ConsumableEffect.Heal
                ? new Color(0.95f, 0.30f, 0.42f, 1f)
                : new Color(0.30f, 0.68f, 1.00f, 1f);
            sprite = CreatePotionFallbackIcon(fill);
            FallbackIcons[key] = sprite;
        }
        return sprite;
    }

    private static Sprite CreateWeaponFallbackIcon(WeaponData weapon)
    {
        Color primary = weapon.IsMagicWeapon
            ? new Color(0.45f, 0.78f, 1f, 1f)
            : weapon.AttackType == WeaponAttackType.Melee
                ? new Color(0.86f, 0.89f, 0.94f, 1f)
                : new Color(0.95f, 0.76f, 0.28f, 1f);
        Color accent = weapon.WeaponGrade == WeaponGrade.Legendary
            ? new Color(1f, 0.84f, 0.22f, 1f)
            : weapon.WeaponGrade == WeaponGrade.Rare
                ? new Color(0.32f, 0.64f, 1f, 1f)
                : weapon.WeaponGrade == WeaponGrade.Mid
                    ? new Color(0.28f, 0.86f, 0.68f, 1f)
                    : new Color(0.55f, 0.58f, 0.64f, 1f);

        Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color[] pixels = new Color[16 * 16];

        if (weapon.AttackType == WeaponAttackType.Melee)
        {
            // Diagonal blade/axe silhouette
            for (int i = 3; i <= 12; i++)
            {
                SetPixelSafe(pixels, i, i, accent);
                SetPixelSafe(pixels, i - 1, i, primary);
                SetPixelSafe(pixels, i, i - 1, primary);
            }
            for (int y = 9; y <= 13; y++)
            {
                for (int x = 8; x <= 13; x++)
                {
                    if (x + y >= 19)
                    {
                        SetPixelSafe(pixels, x, y, primary);
                    }
                }
            }
        }
        else if (weapon.IsMagicWeapon)
        {
            // Staff + glowing orb silhouette
            for (int i = 2; i <= 10; i++)
            {
                SetPixelSafe(pixels, i, i, new Color(0.55f, 0.36f, 0.22f, 1f));
            }
            for (int y = 9; y <= 13; y++)
            {
                for (int x = 9; x <= 13; x++)
                {
                    int dx = x - 11;
                    int dy = y - 11;
                    if (dx * dx + dy * dy <= 4)
                    {
                        SetPixelSafe(pixels, x, y, dx * dx + dy * dy <= 1 ? Color.white : primary);
                    }
                }
            }
        }
        else
        {
            // Firearm barrel + receiver + grip silhouette
            for (int x = 2; x <= 13; x++)
            {
                SetPixelSafe(pixels, x, 9, primary);
                SetPixelSafe(pixels, x, 8, accent);
            }
            for (int x = 3; x <= 8; x++)
            {
                SetPixelSafe(pixels, x, 7, primary);
            }
            for (int y = 4; y <= 6; y++)
            {
                SetPixelSafe(pixels, 4, y, accent);
                SetPixelSafe(pixels, 5, y, accent);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, 16f, 16f), Vector2.one * 0.5f, 16f);
    }

    private static Sprite CreatePotionFallbackIcon(Color liquid)
    {
        Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color[] pixels = new Color[16 * 16];
        Color glass = new Color(0.88f, 0.93f, 0.98f, 0.9f);
        Color cork = new Color(0.76f, 0.54f, 0.30f, 1f);

        for (int x = 6; x <= 9; x++)
        {
            SetPixelSafe(pixels, x, 13, cork);
            SetPixelSafe(pixels, x, 12, cork);
            SetPixelSafe(pixels, x, 11, glass);
        }
        for (int y = 3; y <= 10; y++)
        {
            for (int x = 4; x <= 11; x++)
            {
                bool edge = y == 3 || y == 10 || x == 4 || x == 11;
                SetPixelSafe(pixels, x, y, edge ? glass : (y <= 8 ? liquid : glass));
            }
        }
        SetPixelSafe(pixels, 6, 7, Color.white);

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, 16f, 16f), Vector2.one * 0.5f, 16f);
    }

    private static void SetPixelSafe(Color[] pixels, int x, int y, Color color)
    {
        if (x >= 0 && x < 16 && y >= 0 && y < 16)
        {
            pixels[y * 16 + x] = color;
        }
    }

    public static string DisplayName(string name)
    {
        switch (name)
        {
            case "Rocket Launcher": return "로켓 런처";
            case "Shotgun": return "산탄총";
            case "Axe": return "도끼";
            case "Swiss Dagger": return "스위스 단검";
            case "Fire Ball": return "화염구";
            case "Guided Missile": return "유도 미사일";
            case "Black Hole Gun": return "블랙홀 건";
            case "Magic Gatling": return "마법 개틀링";
            case "Health Potion": return "체력 회복약";
            case "Mana Potion": return "마나 회복약";
            default: return name;
        }
    }

    public static string GradeName(WeaponGrade grade)
    {
        switch (grade)
        {
            case WeaponGrade.Normal: return "일반";
            case WeaponGrade.Rare: return "희귀";
            case WeaponGrade.Legendary: return "전설";
            case WeaponGrade.Mid: return "미드롬";
            default: return "등급 없음";
        }
    }
}
