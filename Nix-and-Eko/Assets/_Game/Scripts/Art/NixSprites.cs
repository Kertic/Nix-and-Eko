using System.Collections.Generic;
using UnityEngine;

namespace NixAndEko.Art
{
    public enum NixClip
    {
        Idle, Run, Jump, Fall, Land, Crouch, Sneak, Glide, WallSlide, Hurt, Roll,
        StrikeSwing, StrikeThrust, StrikeOverhead, Catch, CatchHold, CatchLand, Reach,
    }

    public enum NixLook { Normal, Lit, Phantom }

    /// <summary>What her arms are doing on top of a locomotion clip.</summary>
    public enum NixArms { Clip, Drawn, Loosed }

    /// <summary>
    /// Nix's animation library. The strike and catch clips are the style kit's own frames; the rest
    /// are authored on the same rig. Sprites are drawn on first use and cached.
    /// </summary>
    public static class NixSprites
    {
        public const float Fps = 12.5f;
        /// <summary>Aim is redrawn at this many elevations from straight down to straight up.</summary>
        public const int AimSteps = 17;

        static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>Skittish default stance: weight on the front foot, head ahead of her hips.</summary>
        static NixPose Stance() => new NixPose
        {
            hip = V(-1, -11.3f), chest = V(1, -18.8f), head = V(3.6f, -26.2f),
            frontFoot = V(4.6f, 0), backFoot = V(-4.6f, 0), near = V(7, -11.5f), far = V(13, -13),
            bow = BowHold.Ready, bowValue = -38, capeBack = V(-8, -8), capeFront = V(3, -8),
        };

        static NixPose Breathe(float b, float sway)
        {
            var p = Stance();
            p.chest.y += b; p.head.y += b; p.near.y += b; p.far.y += b;
            p.capeBack = V(-8 - sway, -8 + b); p.capeFront.y += b;
            return p;
        }

        static NixPose Pose(Vector2 hip, Vector2 chest, Vector2 head, Vector2 near, Vector2 far, BowHold bow, float deg,
                            Vector2 ff, Vector2 fb, Vector2 capeBack, Vector2 capeFront,
                            float? held = null, bool smile = false) => new NixPose
        {
            hip = hip, chest = chest, head = head, near = near, far = far, bow = bow, bowValue = deg,
            frontFoot = ff, backFoot = fb, capeBack = capeBack, capeFront = capeFront,
            arrow = held.HasValue ? ArrowHold.Held : ArrowHold.None, arrowDeg = held ?? 0, smile = smile,
        };

        static NixPose Run(int i)
        {
            float a = i * Mathf.PI / 4f, bob = 1.8f * Mathf.Sin(a) * Mathf.Sin(a);
            Vector2 Foot(float t) => V(10f * Mathf.Cos(t), Mathf.Min(0, 9f * Mathf.Sin(t)));
            var p = Stance();
            p.hip = V(0, -11.5f - bob); p.chest = V(6, -17.5f - bob); p.head = V(11, -24.5f - bob);
            p.frontFoot = Foot(a); p.backFoot = Foot(a + Mathf.PI);
            p.near = V(10 + 1.2f * Mathf.Cos(a), -11 - bob); p.far = V(18, -12 - bob); p.bowValue = -24;
            // The cloak lags a frame or two behind the bob.
            p.capeBack = V(-13, -14.5f + 2.2f * Mathf.Sin(2 * a - 1.2f)); p.capeFront = V(1, -10 - bob);
            return p;
        }

        static NixPose Sneak(int i)
        {
            float a = i * Mathf.PI / 2f;
            Vector2 Foot(float t) => V(6.5f * Mathf.Cos(t), Mathf.Min(0, 4f * Mathf.Sin(t)));
            var p = CrouchPose(0);
            p.frontFoot = Foot(a); p.backFoot = Foot(a + Mathf.PI);
            return p;
        }

        static NixPose CrouchPose(float b) => Pose(V(-1, -8), V(2, -14 + b), V(5.5f, -18.5f + b), V(7, -8), V(13, -8),
            BowHold.Ready, -28, V(6, 0), V(-6, 0), V(-9, -4), V(4, -5));

        static NixPose Glide(int i) => Pose(V(-2, -12), V(2, -19), V(6, -25), V(9, -14), V(15, -15), BowHold.Ready, -30,
            V(-1, 1), V(-7, -1 + i), V(-20, -23 + 2 * i), V(-3, -13 - i));

        static readonly Dictionary<NixClip, NixPose[]> Clips = Build();

        static Dictionary<NixClip, NixPose[]> Build()
        {
            const BowHold R = BowHold.Ready, S = BowHold.Strike;

            // --- the kit's bow strike, frame for frame
            var windUp   = Pose(V(-1, -12), V(-2, -20), V(-2, -26), V(5, -16), V(0, -26), R, -120, V(6, 0), V(-6, 0), V(-10, -10), V(1, -12));
            var windBack = Pose(V(-2, -11), V(-5, -18), V(-5, -24), V(5, -18), V(-8, -26), S, -160, V(7, 0), V(-7, 0), V(-12, -9), V(-1, -11));
            var smear    = Pose(V(2, -11), V(6, -18), V(9, -24), V(-5, -17), V(18, -20), S, -10, V(12, 0), V(-10, 0), V(-13, -19), V(1, -13));
            var trail    = Pose(V(2, -10), V(6, -17), V(9, -22), V(-6, -16), V(18, -15), S, 10, V(12, 0), V(-11, 0), V(-13, -15), V(1, -12));
            var hold     = Pose(V(2, -10), V(6, -17), V(9, -22), V(-5, -15), V(17, -14), S, 15, V(12, 0), V(-11, 0), V(-11, -9), V(1, -10));
            var recover  = Pose(V(2, -11), V(5, -18), V(7, -24), V(-2, -15), V(16, -14), S, 8, V(10, 0), V(-9, 0), V(-9, -8), V(3, -10));
            var ready    = Pose(V(1, -12), V(2, -20), V(4, -26), V(4, -15), V(15, -15), R, -30, V(7, 0), V(-6, 0), V(-8, -9), V(4, -11));
            // --- a lunge between the two swings
            var cock     = Pose(V(-1, -10), V(-2, -17), V(1, -23), V(-5, -16), V(4, -16), S, -4, V(8, 0), V(-8, 0), V(-11, -8), V(1, -9));
            var thrust   = Pose(V(4, -10), V(10, -16), V(15, -21), V(-1, -17), V(25, -17), S, 0, V(15, 0), V(-12, 0), V(-11, -18), V(4, -11));
            var thrust2  = Pose(V(3, -10), V(9, -16), V(13, -21), V(-1, -15), V(23, -16), S, 3, V(14, 0), V(-12, 0), V(-11, -13), V(3, -10));

            // --- the kit's jump and phantom-shot catch
            var crouch1 = Pose(V(-1, -9), V(0, -16), V(1, -22), V(6, -12), V(12, -11), R, -50, V(5, 0), V(-5, 0), V(-9, -7), V(5, -8));
            var crouch2 = Pose(V(-1, -8), V(1, -15), V(3, -20), V(6, -10), V(12, -9), R, -42, V(5, 0), V(-5, 0), V(-9, -6), V(5, -7));
            var rise1   = Pose(V(-1, -11.3f), V(1, -22), V(3, -28), V(6, -15), V(10, -13), R, -55, V(1, 3), V(-4, 4), V(-6, -6), V(3, -8));
            var rise2   = Pose(V(-1, -11.3f), V(1, -21), V(2, -27), V(7, -15), V(12, -14), R, -45, V(5, -3), V(-4, 2), V(-7, -7), V(3, -9));
            var rise3   = Pose(V(-1, -11.3f), V(0, -21), V(2, -27), V(7, -15), V(13, -15), R, -38, V(6, -4), V(-4, 1), V(-8, -9), V(3, -11));

            NixPose Contact() => Pose(V(-2, -12), V(-4, -19), V(-3, -25), V(9, -19), V(-9, -14), R, -28,
                                      V(7, -6), V(1, 0), V(-15, -18), V(-2, -13), 180);
            NixPose Hang(int f) => Pose(V(0, -13), V(1, -21), V(3, -27), V(15, -27), V(13, -15), R, -50,
                                        V(5, -4 + (f > 2 ? 1 : 0)), V(-4, 1), V(-9, -11 - f), V(4, -12 - f / 2), -72, true);
            NixPose FallPose(Vector2 back, Vector2 front, float footY) => Pose(V(0, -13), V(1, -21), V(3.5f, -27), V(8, -16), V(14, -16),
                                        R, -46, V(5, footY), V(-4, footY + 3), back, front);

            return new Dictionary<NixClip, NixPose[]>
            {
                [NixClip.Idle] = new[] { Breathe(0, 0), Breathe(0, 1), Breathe(1, 1), Breathe(1, 0) },
                [NixClip.Run] = new[] { Run(0), Run(1), Run(2), Run(3), Run(4), Run(5), Run(6), Run(7) },
                [NixClip.Jump] = new[] { rise1, rise2, rise3 },
                [NixClip.Fall] = new[]
                {
                    FallPose(V(-9, -11), V(4, -12), -4), FallPose(V(-12, -19), V(5, -15), 0), FallPose(V(-12, -22), V(6, -16), 0),
                },
                [NixClip.Land] = new[] { crouch2, crouch1 },
                [NixClip.Crouch] = new[] { CrouchPose(0), CrouchPose(.8f) },
                [NixClip.Sneak] = new[] { Sneak(0), Sneak(1), Sneak(2), Sneak(3) },
                [NixClip.Glide] = new[] { Glide(0), Glide(1) },
                [NixClip.WallSlide] = new[]     // back to the wall, one hand dragging on it
                {
                    Pose(V(-3, -11), V(-3, -19), V(0, -25), V(-8, -25), V(9, -14), R, -45, V(3, -2), V(-7, -5), V(-7, -17), V(3, -13)),
                    Pose(V(-3, -11), V(-3, -19), V(0, -25), V(-8, -26), V(9, -14), R, -45, V(3, -1), V(-7, -5), V(-7, -20), V(4, -15)),
                },
                [NixClip.Hurt] = new[]
                {
                    Pose(V(0, -12), V(-4, -19), V(-5, -25), V(4, -23), V(10, -20), R, -80, V(9, -5), V(3, -1), V(-10, -9), V(0, -10)),
                    Pose(V(0, -12), V(-3, -19), V(-3, -25), V(5, -20), V(11, -18), R, -65, V(8, -3), V(1, 0), V(-11, -12), V(1, -11)),
                },
                [NixClip.Roll] = new[] { Tuck(0), Tuck(60), Tuck(120), Tuck(180), Tuck(240), Tuck(300) },
                [NixClip.StrikeSwing] = new[] { windBack, smear, trail, hold, recover, ready },
                [NixClip.StrikeThrust] = new[] { cock, thrust, thrust, thrust2, recover, ready },
                [NixClip.StrikeOverhead] = new[] { windUp, smear, trail, hold, recover, ready },
                [NixClip.Catch] = new[]
                {
                    Contact(), Contact(), Contact(),
                    Pose(V(-2, -12), V(-4, -19), V(-4, -25), V(-1, -31), V(-11, -15), R, -35, V(7, -7), V(2, -1), V(-12, -19), V(-1, -13), 232),
                    Pose(V(-2, -12), V(-4, -18), V(-4, -24), V(-10, -25), V(6, -14), R, -45, V(7, -6), V(-1, -1), V(-11, -13), V(1, -12), 165),
                    Pose(V(-1, -11.3f), V(-3, -20), V(-1, -25), V(-7, -19), V(9, -15), R, -55, V(6, -4), V(-4, 0), V(-10, -9), V(3, -11), 150, true),
                    Hang(0), Hang(1), Hang(2), Hang(3), Hang(4),
                },
                [NixClip.Reach] = new[]         // bow sweeps back, near hand stretches out for the arrow
                {
                    Pose(V(-1, -11.3f), V(1, -21), V(2, -27), V(9, -19), V(5, -12), R, -35, V(5, -3), V(-4, 2), V(-7, -7), V(3, -9)),
                    Pose(V(-1, -11.3f), V(0, -21), V(2, -27), V(12, -21), V(-3, -13), R, -20, V(6, -4), V(-4, 1), V(-8, -9), V(3, -11)),
                },
                [NixClip.CatchHold] = new[]
                {
                    Pose(V(0, -13), V(1, -21), V(3, -27), V(15, -27), V(13, -15), R, -50, V(5, 0), V(-4, 3), V(-12, -19), V(5, -15), -68, true),
                    Pose(V(0, -13), V(1, -21), V(3, -27), V(15, -25), V(13, -16), R, -50, V(5, 1), V(-4, 3), V(-12, -22), V(6, -16), -62, true),
                },
                [NixClip.CatchLand] = new[]
                {
                    Pose(V(-1, -8), V(0, -14), V(3, -19), V(9, -17), V(14, -9), R, -35, V(6, 0), V(-7, 0), V(-11, -11), V(6, -9), -50, true),
                    Pose(V(-1, -8), V(0, -14), V(3, -19), V(8, -15), V(14, -9), R, -35, V(6, 0), V(-7, 0), V(-10, -5), V(6, -6), -50, true),
                    Pose(V(0, -11), V(0, -18), V(2, -24), V(6, -15), V(13, -13), R, -55, V(6, 0), V(-5, 0), V(-8, -8), V(5, -10), -70, true),
                    Tucking(),
                },
            };
        }

        static NixPose Tucking() { var p = Stance(); p.near = V(2, -19); p.smile = true; return p; }
        static NixPose Tuck(float deg) => new NixPose { tucked = true, tuckDeg = deg };

        public static int Count(NixClip clip) => Clips[clip].Length;

        /// <summary>Clips whose arms may be replaced by a drawn bow.</summary>
        public static bool CanAim(NixClip c) => c <= NixClip.Glide || c == NixClip.Catch || c == NixClip.CatchHold || c == NixClip.CatchLand;

        /// <summary>Nearest drawn elevation for an aim direction, given which way she faces.</summary>
        public static int AimStep(Vector2 dir, int facing)
        {
            float deg = Mathf.Atan2(dir.y, dir.x * facing) * Mathf.Rad2Deg;
            return Mathf.RoundToInt((Mathf.Clamp(deg, -90, 90) + 90) / 180f * (AimSteps - 1));
        }

        static readonly Dictionary<int, Sprite> Cache = new Dictionary<int, Sprite>();

        public static Sprite Get(NixClip clip, int frame, NixLook look = NixLook.Normal,
                                 NixArms arms = NixArms.Clip, int aimStep = (AimSteps - 1) / 2)
        {
            frame = Mathf.Clamp(frame, 0, Clips[clip].Length - 1);
            if (arms == NixArms.Clip) aimStep = 0;
            int key = (int)clip | frame << 5 | (int)look << 9 | (int)arms << 11 | aimStep << 13;
            // A sprite can be destroyed under the cache when play mode ends without a domain reload.
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            s = NixRig.ToSprite(Canvas(clip, frame, look, arms, aimStep));
            s.name = $"Nix {clip} {frame}";
            return Cache[key] = s;
        }

        public static PixelCanvas Canvas(NixClip clip, int frame, NixLook look, NixArms arms, int aimStep)
        {
            NixPose p = Clips[clip][frame];
            float deg = aimStep * 180f / (AimSteps - 1) - 90f;
            if (arms != NixArms.Clip)
            {
                p.bow = BowHold.Draw;
                p.bowValue = arms == NixArms.Drawn ? 1f : 0f;
                p.arrow = arms == NixArms.Drawn ? ArrowHold.Nocked : ArrowHold.None;
                p.smile = false;
            }
            var a = NixRig.Draw(p, look != NixLook.Normal && look != NixLook.Phantom, deg, frame);
            return look == NixLook.Phantom ? NixRig.Phantom(a) : a;
        }
    }
}
