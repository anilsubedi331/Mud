using UnityEngine;

/// <summary>Every colour in the game comes from here, so the look can be changed in one place.</summary>
public static class Palette
{
    // The white clothes everyone is trying to keep clean.
    public static readonly Color Shirt = Hex(0xF7F4EE);
    public static readonly Color Trousers = Hex(0xF0EADD);
    public static readonly Color Button = Hex(0xC9B08C);

    // Each guest's own colours.
    public static readonly Color Accent = Hex(0xDB3B35);
    public static readonly Color Blue = Hex(0x2F7BD6);
    public static readonly Color Gold = Hex(0xF0A623);
    public static readonly Color Plum = Hex(0x9448B8);
    public static readonly Color Skin = Hex(0xEDB690);
    public static readonly Color DeepSkin = Hex(0x8A5638);
    public static readonly Color PaleSkin = Hex(0xF6CDB2);
    public static readonly Color TanSkin = Hex(0xCF9168);
    public static readonly Color Hair = Hex(0x5A3524);
    public static readonly Color BlackHair = Hex(0x2C2226);
    public static readonly Color GingerHair = Hex(0xC4622B);
    public static readonly Color FairHair = Hex(0xE3B865);
    public static readonly Color BrownEyes = Hex(0x8A5226);
    public static readonly Color DarkEyes = Hex(0x5C3420);
    public static readonly Color GreenEyes = Hex(0x4E9A4A);
    public static readonly Color BlueEyes = Hex(0x3E8FCF);
    public static readonly Color Ink = Hex(0x231A1E);
    public static readonly Color Mouth = Hex(0x6E1E22);
    public static readonly Color Tongue = Hex(0xE2696B);

    public static readonly Color Mud = Hex(0x4F311C);
    public static readonly Color Sun = Hex(0xFFE3B8);

    // The garden.
    public static readonly Color WhitePaint = Hex(0xF3EEE2);
    public static readonly Color Timber = Hex(0xA9764A);
    public static readonly Color DarkTimber = Hex(0x6E4A30);
    public static readonly Color Bark = Hex(0x7A5B42);
    public static readonly Color Stone = Hex(0xBDB19C);
    public static readonly Color Straw = Hex(0xE3BC62);
    public static readonly Color Terracotta = Hex(0xC4683F);
    public static readonly Color Linen = Hex(0xFBF7EE);
    public static readonly Color Stripe = Hex(0xD8473F);
    public static readonly Color Icing = Hex(0xFFE9EC);
    public static readonly Color Sponge = Hex(0xF2C46D);
    public static readonly Color Berry = Hex(0xC9203A);
    public static readonly Color Lemonade = Hex(0xF6DD6A);
    public static readonly Color Metal = Hex(0x4A4642);
    public static readonly Color Bulb = Hex(0xFFD892);
    public static readonly Color Leaf = Hex(0x47782F);
    public static readonly Color SunnyLeaf = Hex(0x8FAE4C);
    public static readonly Color HedgeLeaf = Hex(0x3B6B34);
    public static readonly Color SunnyHedge = Hex(0x739A44);

    static Color Hex(int rgb) =>
        new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
}
