using UnityEngine;

public static class Palette
{
    // Art Bible — Project Soul-Like (Dungeon Demon Hunters)
    // 1. Style: Crisp 16x16 pixel-art dungeon crawler with 1px dark abyss outlines and vibrant neon-magic projectiles against deep stone chambers.
    // 2. Palette: Floor (#2A2D3A), Wall (#464B5E), CharacterPrimary (#38D9A9), CharacterSecondary (#F8F9FA), Props (#E8590C), Shadow (#15171E), Accent (#FCC419).
    // 3. Mood: Dim subterranean torchlight and cool ambient dungeon stone, punctuated by high-contrast glowing bullet hell patterns and bright gold/energy pickups.

    public static readonly Color Floor = new Color32(0x2A, 0x2D, 0x3A, 0xFF);
    public static readonly Color FloorAlt = new Color32(0x23, 0x26, 0x32, 0xFF);
    public static readonly Color Wall = new Color32(0x46, 0x4B, 0x5E, 0xFF);
    public static readonly Color WallTop = new Color32(0x5C, 0x63, 0x7A, 0xFF);
    public static readonly Color CharacterPrimary = new Color32(0x38, 0xD9, 0xA9, 0xFF);
    public static readonly Color CharacterSecondary = new Color32(0xF8, 0xF9, 0xFA, 0xFF);
    public static readonly Color Props = new Color32(0xE8, 0x59, 0x0C, 0xFF);
    public static readonly Color Shadow = new Color32(0x15, 0x17, 0x1E, 0xFF);
    public static readonly Color Accent = new Color32(0xFC, 0xC4, 0x19, 0xFF);

    public static readonly Color HealthRed = new Color32(0xFF, 0x4D, 0x6D, 0xFF);
    public static readonly Color ShieldSilver = new Color32(0x74, 0xC0, 0xFC, 0xFF);
    public static readonly Color EnergyBlue = new Color32(0x4D, 0xAB, 0xF7, 0xFF);
    public static readonly Color EnemyCrimson = new Color32(0xFA, 0x52, 0x52, 0xFF);
    public static readonly Color BossPurple = new Color32(0xBE, 0x4B, 0xDB, 0xFF);
    public static readonly Color PoisonGreen = new Color32(0x82, 0xC9, 0x1E, 0xFF);
    public static readonly Color UiPanelBg = new Color32(0x15, 0x17, 0x1E, 0xE0);
    public static readonly Color UiScrim = new Color32(0x15, 0x17, 0x1E, 0xB8);
    public static readonly Color ClearWhite = new Color32(0xFF, 0xFF, 0xFF, 0xFF);
    public static readonly Color Transparent = new Color32(0x00, 0x00, 0x00, 0x00);
}
