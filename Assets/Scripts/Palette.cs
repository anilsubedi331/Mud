using UnityEngine;

/// <summary>Every colour in the game comes from here, so the look can be changed in one place.</summary>
public static class Palette
{
    public static readonly Color Shirt = Hex(0xF8F5EE);
    public static readonly Color Trousers = Hex(0xEDE6D4);
    public static readonly Color Skin = Hex(0xE8B08A);
    public static readonly Color Blush = Hex(0xE08F75);
    public static readonly Color Hair = Hex(0x4B2E25);
    public static readonly Color Ink = Hex(0x2A2025);
    public static readonly Color Shoes = Hex(0x8A4B2B);
    public static readonly Color Accent = Hex(0xD63F3A);

    // The other guests.
    public static readonly Color Blue = Hex(0x3D78C9);
    public static readonly Color Gold = Hex(0xE8A92F);
    public static readonly Color Plum = Hex(0x8A4FA3);
    public static readonly Color DeepSkin = Hex(0x8C5A3C);
    public static readonly Color PaleSkin = Hex(0xF3CBAE);
    public static readonly Color TanSkin = Hex(0xC98A60);
    public static readonly Color BlackHair = Hex(0x2B2428);
    public static readonly Color GingerHair = Hex(0xB5602E);
    public static readonly Color FairHair = Hex(0xD9AE62);

    public static readonly Color Mud = Hex(0x54351F);
    public static readonly Color LawnLight = Hex(0x8DB95C);
    public static readonly Color LawnDark = Hex(0x7DAA50);
    public static readonly Color Hedge = Hex(0x47763F);
    public static readonly Color Stone = Hex(0xD8CCB4);

    public static readonly Color Sun = Hex(0xFFF0D6);
    public static readonly Color Sky = Hex(0xA9D3EA);
    public static readonly Color Horizon = Hex(0xDCE8DC);
    public static readonly Color Bounce = Hex(0x8C9A68);

    static Color Hex(int rgb) =>
        new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
}
