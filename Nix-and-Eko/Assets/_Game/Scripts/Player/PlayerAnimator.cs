using NixAndEko.Art;
using NixAndEko.Combat;
using UnityEngine;

namespace NixAndEko.Player
{
    /// <summary>
    /// Picks which drawn frame of Nix (or of Eko's copy of her) to show, straight off the locomotion
    /// state machine. Kept as plain code (no Animator asset) so the whole character stays generated.
    ///
    /// On top of the locomotion clip:
    /// <list type="bullet">
    /// <item>Aiming swaps in a drawn bow pointing along the shot, while her legs carry on.</item>
    /// <item>Her trim is lit for exactly as long as she holds Eko's arrow in the air. It snaps on and
    /// off with no fade, because the player is reading a state.</item>
    /// <item>Catching Eko's shot plays the catch. Only the contact beat holds; everything after it can
    /// be interrupted.</item>
    /// </list>
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    [DefaultExecutionOrder(50)]   // after the state machine and the bow have settled this frame
    public class PlayerAnimator : MonoBehaviour
    {
        public PlayerController player;
        [Tooltip("Set on Nix: drives the drawn-bow poses and the lit trim.")]
        public Bow bow;
        [Tooltip("Set on the phantom only: draws Eko's copy of Nix instead.")]
        public Eko eko;

        [Header("Speeds (frames per second)")]
        public float idleFps = 3f;
        public float runFps = 15f;
        [Tooltip("Scale run playback with actual speed, so slow shuffles animate slowly.")]
        public bool scaleRunWithSpeed = true;

        const int ContactFrames = 3;
        const float LooseTime = .16f;

        SpriteRenderer _sr;
        NixClip _clip;
        float _t;                   // frames elapsed in the current clip
        bool _catching;             // the catch clip has not been interrupted yet
        bool _heldCatch;            // came down still holding a caught arrow
        PlayerController.AnimState _last;

        // Gathering the phantom redraws every frame, so it reuses one texture.
        Texture2D _gatherTex;
        Sprite _gatherSprite;

        /// <summary>True while her trim is lit: Eko's arrow in hand, off the ground.</summary>
        public bool Lit => bow != null && bow.HasBlueArrow && !player.Grounded;

        void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            if (player == null) player = GetComponentInParent<PlayerController>();
            if (eko == null && player != null)
                foreach (var e in FindObjectsByType<Eko>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (e.ekoPlayer == player) eko = e;
            if (bow == null && eko == null && player != null) bow = player.GetComponentInChildren<Bow>();
        }

        void OnDestroy()
        {
            if (_gatherTex != null) Destroy(_gatherTex);
            if (_gatherSprite != null) Destroy(_gatherSprite);
        }

        /// <summary>Eko's shot just landed in her hand.</summary>
        public void PlayCatch()
        {
            _catching = true;
            _clip = NixClip.Catch;
            _t = 0;
        }

        void Update()
        {
            if (player == null) return;
            if (eko != null) { ShowPhantom(); return; }

            // Ghost mode (Nix while the player is possessing Eko): a still crouch, whatever the
            // frozen locomotion state underneath says.
            if (player.ForceGhostPose) { _sr.sprite = NixSprites.Get(NixClip.Crouch, 0); return; }

            NixClip clip = Choose(player.Anim);
            if (clip != _clip) { _clip = clip; _t = 0; }
            else _t += Time.deltaTime * FpsFor(clip);
            _last = player.Anim;

            NixLook look = Lit ? NixLook.Lit : NixLook.Normal;
            NixArms arms = NixArms.Clip;
            int step = 0;
            bool contact = clip == NixClip.Catch && _t < ContactFrames;
            if (bow != null && !contact && NixSprites.CanAim(clip))
            {
                if (Time.time - bow.LastFireTime < LooseTime) { arms = NixArms.Loosed; step = NixSprites.AimStep(bow.LastFireDirection, player.Facing); }
                else if (bow.AimPose) { arms = NixArms.Drawn; step = NixSprites.AimStep(bow.AimDirection, player.Facing); }
            }
            _sr.sprite = NixSprites.Get(clip, FrameFor(clip), look, arms, step);
        }

        // ------------------------------------------------------------------ choosing a clip
        NixClip Choose(PlayerController.AnimState state)
        {
            bool airborne = state == PlayerController.AnimState.Jump || state == PlayerController.AnimState.Fall;

            if (airborne && Lit)
            {
                _heldCatch = true;
                if (_catching && (_clip != NixClip.Catch || _t < NixSprites.Count(NixClip.Catch))) return NixClip.Catch;
                _catching = false;
                return NixClip.CatchHold;
            }
            _catching = false;

            bool wasAirborne = _last == PlayerController.AnimState.Jump || _last == PlayerController.AnimState.Fall
                            || _last == PlayerController.AnimState.Glide;
            if (state == PlayerController.AnimState.Idle)
            {
                bool caught = _heldCatch;
                _heldCatch = false;
                if (wasAirborne) return caught ? NixClip.CatchLand : NixClip.Land;
                if ((_clip == NixClip.Land || _clip == NixClip.CatchLand) && _t < NixSprites.Count(_clip)) return _clip;
                return NixClip.Idle;
            }
            if (!airborne || !Lit) _heldCatch = false;

            switch (state)
            {
                case PlayerController.AnimState.Run: return NixClip.Run;
                case PlayerController.AnimState.Jump: return NixClip.Jump;
                case PlayerController.AnimState.Fall: return NixClip.Fall;
                case PlayerController.AnimState.Glide: return NixClip.Glide;
                case PlayerController.AnimState.WallSlide: return NixClip.WallSlide;
                case PlayerController.AnimState.Crouch:
                    return Mathf.Abs(player.Velocity.x) > .3f ? NixClip.Sneak : NixClip.Crouch;
                case PlayerController.AnimState.Hurt: return NixClip.Hurt;
                case PlayerController.AnimState.Roll: return NixClip.Roll;
                default:
                    return player.MeleePose == 1 ? NixClip.StrikeThrust
                         : player.MeleePose == 2 ? NixClip.StrikeOverhead : NixClip.StrikeSwing;
            }
        }

        // ------------------------------------------------------------------ timing
        float FpsFor(NixClip clip)
        {
            switch (clip)
            {
                case NixClip.Idle: case NixClip.Crouch: return idleFps;
                case NixClip.Run:
                    if (!scaleRunWithSpeed) return runFps;
                    float top = player.Config != null ? Mathf.Max(.01f, player.Config.moveSpeed) : 1f;
                    return runFps * Mathf.Clamp(Mathf.Abs(player.Velocity.x) / top, .35f, 1.3f);
                case NixClip.Sneak: return 7f;
                case NixClip.Glide: case NixClip.WallSlide: return 6f;
                case NixClip.Roll: return 19f;
                case NixClip.Land: return 16f;
                default: return NixSprites.Fps;
            }
        }

        int FrameFor(NixClip clip)
        {
            int n = NixSprites.Count(clip), i = (int)_t;
            switch (clip)
            {
                case NixClip.Fall:
                    // Hang at the top, then the cloak lifts and flutters as she picks up speed.
                    return player.Velocity.y > -5f ? 0 : 1 + (int)(Time.time * 9f) % 2;
                case NixClip.StrikeSwing: case NixClip.StrikeThrust: case NixClip.StrikeOverhead:
                    return StrikeFrame(player.MeleeProgress);
                case NixClip.Jump: case NixClip.Hurt: case NixClip.Land: case NixClip.Catch: case NixClip.CatchLand:
                    return Mathf.Min(i, n - 1);
                default: return i % n;
            }
        }

        /// <summary>Strikes follow the swing itself, so the smear frame is always the active hit.</summary>
        int StrikeFrame(float progress)
        {
            float start = player.Config != null ? player.Config.meleeActiveStart : .25f;
            float end = player.Config != null ? player.Config.meleeActiveEnd : .7f;
            float mid = (start + end) / 2;
            return progress < start ? 0 : progress < mid ? 1 : progress < end ? 2 : progress < 1f ? 3 : progress < 1.4f ? 4 : 5;
        }

        // ------------------------------------------------------------------ Eko's copy
        void ShowPhantom()
        {
            int step = NixSprites.AimStep(eko.AimDirection, player.Facing);
            // Drawn while aiming, loosed after the shot, otherwise simply standing by.
            NixArms arms = eko.HasLoosed ? NixArms.Loosed : eko.AimUiVisible ? NixArms.Drawn : NixArms.Clip;
            if (eko.GatherT >= 1f)
            {
                _sr.sprite = NixSprites.Get(NixClip.Idle, 0, NixLook.Phantom, arms, step);
                return;
            }
            if (_gatherTex == null)
            {
                _gatherTex = PixelCanvas.NewTexture(NixRig.CellW, NixRig.CellH);
                _gatherSprite = Sprite.Create(_gatherTex, new Rect(0, 0, NixRig.CellW, NixRig.CellH),
                    new Vector2(NixRig.FootX / (float)NixRig.CellW, 1f - (NixRig.FootY - NixRig.BodyCentre) / (float)NixRig.CellH),
                    Glowroot.PPU, 0, SpriteMeshType.FullRect);
            }
            var pose = NixSprites.Canvas(NixClip.Idle, 0, NixLook.Phantom, arms, step);
            NixRig.CopyTo(NixRig.Gather(pose, eko.GatherT, Time.unscaledTime * 6f), _gatherTex);
            _sr.sprite = _gatherSprite;
        }
    }
}
