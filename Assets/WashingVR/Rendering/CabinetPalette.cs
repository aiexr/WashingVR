using UnityEngine;

namespace WashingVR.Rendering
{
    // The enclosure takes packed RGB paint codes. Its display uses the same
    // colors as vertex tints and HUD text.
    static class CabinetPalette
    {
        public const int Enamel = 0xfff8ed, Glass = 0x202327, Paint = 0xff493d,
            Lamp = 0x00c9c8, Prize = 0xffcc32;

        public static Color32 Tint(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        public static readonly Color32 Pearl = Tint(Enamel);
        public static readonly Color32 Charcoal = Tint(Glass);
        public static readonly Color32 Vermilion = Tint(Paint);
        public static readonly Color32 Aqua = Tint(Lamp);
        public static readonly Color32 Gold = Tint(Prize);
        public static readonly Color32 Ink = Tint(0x101416);
        public static readonly Color32 Rail = Tint(0x434b4d);
        public static readonly Color32 Paper = Tint(0xd5d8ce);
        public static readonly Color32 Coral = Tint(0xff8673);
    }
}
