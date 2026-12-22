using System.Collections.Generic;
using NixAndEko.Art;
using UnityEngine;

namespace NixAndEko.Util
{
    /// <summary>
    /// The two forest creatures, drawn as ASCII pixel art in kit colours: dark bark bodies with one
    /// bloom-pink glow at the weak point. A humped beetle that patrols, and a knotted seed that slams.
    /// </summary>
    public static class EnemySprites
    {
        static readonly Dictionary<char, Color> Pal = new Dictionary<char, Color>
        {
            ['k'] = Glowroot.Void[1], ['d'] = Glowroot.Soil[0], ['b'] = Glowroot.Soil[1], ['m'] = Glowroot.Soil[2],
            ['h'] = Glowroot.Soil[3], ['l'] = Glowroot.Soil[4],
            ['g'] = Glowroot.Bloom[2], ['G'] = Glowroot.Bloom[3], ['W'] = Glowroot.Bloom[4],
        };

        // ---- Walker: a shelled beetle with a glowing face, facing right ----
        static readonly string[] Shell =
        {
            "................",
            ".....hhhh.......",
            "...hhmmmmhh.....",
            "..hmmmbmmmmh....",
            ".hmmbmmmbmmmh...",
            ".mmbbmmbbmmbm...",
            ".mbbmbbbmbbbmkk.",
            "dmbbbdbbbdbbkGGk",
            "dbbdbbbdbbbdkWGk",
            "dbdddbdddbddkGgk",
            ".dddddddddddkkk.",
        };
        static readonly string[] Legs0 =
        {
            "..kd..kd..kd.k..",
            ".kd...kd...kd...",
            ".k....k.....k...",
        };
        static readonly string[] Legs1 =
        {
            "...kd.kd.kd..k..",
            "...kd..kd.kd....",
            "....k...k.k.....",
        };

        // ---- Slammer: a knotted seed ----
        static readonly string[] Idle =
        {
            "................",
            ".......ll.......",
            "......hlh.......",
            "....hhmmmhh.....",
            "...hmmmbmmmh....",
            "..hmbmmbmmbmh...",
            "..mmbkkkkkbmm...",
            ".hmbkgGGGgkbmh..",
            ".mmbkGWWGGkbmm..",
            ".mbbkgGGGgkbbm..",
            ".dbbbkkkkkbbbd..",
            "..dbbdbbbdbbd...",
            "...ddbbdbbdd....",
            ".....ddddd......",
        };
        static readonly string[] Wind =
        {
            "................",
            "................",
            "................",
            "................",
            ".......lll......",
            "....hhhmmhhh....",
            "..hhmmmbmmmmhh..",
            ".hmmbkkkkkkbmmh.",
            ".mmbkGWWWWGkbmm.",
            "hmbbkgGGGGgkbbmh",
            "mbbbbkkkkkkbbbbm",
            "dbbdbbbdbbbdbbbd",
            ".ddbbdbbbbdbbdd.",
            "...dddddddddd...",
        };
        static readonly string[] Slam =
        {
            ".......l........",
            "......hlh.......",
            ".....hmmmh......",
            "....hmmbmmh.....",
            "....mmbbbmm.....",
            "...hmbkkkbmh....",
            "...mbkGWGkbm....",
            "...mbkGWGkbm....",
            "...mbkgGgkbm....",
            "...dbbkkkbbd....",
            "..ddbbdbdbbdd...",
            "..dhddbbbddhd...",
            "..h..dhdhd..h...",
            ".....h...h......",
        };

        static string[] Join(string[] a, string[] b) { var r = new List<string>(a); r.AddRange(b); return r.ToArray(); }

        // Feet sit on the bottom of the collider, so the pivot is measured up from there.
        static Sprite F(string[] rows, float feetBelowCentre) =>
            PixelArt.FromRows(rows, Pal, SpriteFactory.PPU, new Vector2(.5f, feetBelowCentre / rows.Length));

        static Sprite[] _walk;
        static Sprite _idle, _wind, _slam;

        static bool Lost(Sprite s) => s == null;

        public static Sprite[] WalkerFrames
        {
            get
            {
                if (_walk == null || Lost(_walk[0])) _walk = new[] { F(Join(Shell, Legs0), 8), F(Join(Shell, Legs1), 8) };
                return _walk;
            }
        }
        public static Sprite SlammerIdle => Lost(_idle) ? _idle = F(Idle, 7) : _idle;
        public static Sprite SlammerWind => Lost(_wind) ? _wind = F(Wind, 7) : _wind;
        public static Sprite SlammerSlam => Lost(_slam) ? _slam = F(Slam, 7) : _slam;
    }
}
