using UnityEngine;

namespace NixAndEko.Art
{
    /// <summary>
    /// The Glowroot style kit's 58 colours as ramps, dark to light, index 0 upward. Every generated
    /// sprite takes its colours from here by ramp and index — never invent a hex value elsewhere.
    /// <c>Ember</c> and <c>Spirit</c> mean "light or interactable" and are never a plain surface.
    /// </summary>
    public static class Glowroot
    {
        public const int ScreenW = 640, ScreenH = 360, PPU = 16;

        public static readonly Color32[] Void   = Ramp(0x07090f, 0x0d1220, 0x151d33, 0x1f2b47);
        public static readonly Color32[] Mist   = Ramp(0x2a4460, 0x3a6780, 0x5893a2, 0x8ac4c3, 0xc8efe3);
        public static readonly Color32[] Moss   = Ramp(0x10292b, 0x1b4a3c, 0x2f7048, 0x5d9f4b, 0xa8d160);
        public static readonly Color32[] Soil   = Ramp(0x1d141c, 0x382329, 0x5a3834, 0x855640, 0xb98556);
        public static readonly Color32[] Clay   = Ramp(0x34131f, 0x662230, 0xa03a34, 0xd4643a, 0xf2a25a);
        public static readonly Color32[] Blood  = Ramp(0x260914, 0x560d22, 0x9c1530, 0xdb2f3f, 0xff7f70);
        public static readonly Color32[] Stone  = Ramp(0x1b2030, 0x323b50, 0x525f76, 0x808fa0, 0xb9c4c6);
        public static readonly Color32[] Tide   = Ramp(0x0c2140, 0x12406e, 0x1a6c9e, 0x2ea6c4, 0x7ce0dc);
        public static readonly Color32[] Bloom  = Ramp(0x28123a, 0x512060, 0x8f3486, 0xd45a9c, 0xffa6bd);
        public static readonly Color32[] Sand   = Ramp(0x453040, 0x7a5650, 0xb08a62, 0xdcbf83, 0xf7e8b5);
        public static readonly Color32[] Skin   = Ramp(0xa87f86, 0xecd3c8, 0xfff4ea);
        public static readonly Color32[] Ember  = Ramp(0xff7a2f, 0xffb347, 0xffe08a);
        public static readonly Color32[] Spirit = Ramp(0x5fd8f5, 0xb4f3ff, 0xffffff);

        static readonly float[] B4 = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        /// <summary>4x4 Bayer threshold, 0..1. For sky seams and mist only — never sprites or tiles.</summary>
        public static float Bayer(int x, int y) => B4[(y & 3) * 4 + (x & 3)] / 16f;

        public static Color Alpha(Color32 c, float a) { Color k = c; k.a = a; return k; }

        static Color32[] Ramp(params int[] hex)
        {
            var r = new Color32[hex.Length];
            for (int i = 0; i < hex.Length; i++)
                r[i] = new Color32((byte)(hex[i] >> 16), (byte)(hex[i] >> 8), (byte)hex[i], 255);
            return r;
        }
    }
}
