using UnityEngine;

namespace NixAndEko.Art
{
    /// <summary>
    /// Ordered (Bayer) dithering, worked out per pixel from its position. Everything soft in the
    /// game — sky seams, mist, light — is one of the three functions below, so no gradient is ever
    /// stored as an image. For skies, mist and light only; never sprites or tiles.
    /// </summary>
    public static class Dither
    {
        /// <summary>Bayer threshold, 0 up to just under 1. The matrix is 2^<paramref name="order"/>
        /// pixels square: 1 = 2x2 (coarse), 2 = 4x4 (the kit's), 3 = 8x8 (fine).</summary>
        public static float Bayer(int x, int y, int order = 2)
        {
            int v = 0;
            for (int i = 0; i < order; i++)
            {
                int bx = x >> i & 1, by = y >> i & 1;
                v = v << 2 | (bx ^ by) << 1 | by;
            }
            return v / (float)(1 << 2 * order);
        }

        /// <summary>Pick from a ramp. <paramref name="v"/> 0..1 runs dark to light in flat bands that
        /// break up into each other over <paramref name="seam"/> of a band.</summary>
        public static Color32 Pick(Color32[] ramp, float v, int x, int y, float seam = .26f) =>
            ramp[Mathf.Clamp(Mathf.FloorToInt(v * ramp.Length + (Bayer(x, y) - .5f) * seam), 0, ramp.Length - 1)];

        /// <summary>Step a 0..1 strength into flat bands. Use for alpha: light, shade, glows.</summary>
        public static float Band(float v, int x, int y, int steps = 6, float seam = .5f) =>
            Mathf.Clamp(Mathf.Floor(Mathf.Clamp01(v) * steps + (Bayer(x, y) - .5f) * seam), 0, steps) / steps;

        /// <summary>True on <paramref name="share"/> of pixels, evenly spread. Use to fade one flat
        /// colour out over whatever is behind it.</summary>
        public static bool Cover(float share, int x, int y) => Bayer(x, y) < share;
    }
}
