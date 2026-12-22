using NixAndEko.Art;
using NixAndEko.Util;
using UnityEngine;

namespace NixAndEko.Combat
{
    /// <summary>
    /// Sits on Nix and catches Eko's arrows. A hit pops a small blue burst, reloads Nix's air
    /// shot and tops her glide meter back up — so a well-placed echo lets her fire (and so recoil)
    /// and glide again without ever touching the ground. Nix's own arrows never reach this: the
    /// Bow tells them to ignore her collider.
    /// </summary>
    public class EkoArrowTarget : MonoBehaviour, IArrowHittable
    {
        public Bow bow;
        public NixAndEko.Player.PlayerController player;
        public NixAndEko.Player.PlayerAnimator animator;

        [Header("Hit effect")]
        [Tooltip("Seconds everything stops on contact.")]
        public float hitstop = 0.08f;

        void Awake()
        {
            if (player == null) player = GetComponent<NixAndEko.Player.PlayerController>();
        }

        public bool OnArrowHit(Arrow arrow)
        {
            // Only echo arrows do anything; either way nothing ever sticks into Nix.
            if (arrow == null || !arrow.isEkoArrow) return false;

            if (bow != null)
            {
                bow.RefreshAirShot();
                // Fling Nix along Eko's aim — aim up-right, get launched up-right. This is the
                // momentum boost, distinct from Nix's own recoil which kicks opposite the shot.
                bow.EkoLaunch(arrow.ekoAim, arrow.charge);
            }
            if (player != null)
            {
                // Glide top-up + the momentum burst above (via EkoLaunch) and the bonus blue
                // slot are the reward. NO extra air jump — stacking a free jump on top of the
                // launch felt like too much, and the launch already gives Nix all the height
                // the catch is supposed to be about.
                player.RefillGlide();
            }
            // She takes it facing the way it came from, wherever the cursor happens to be.
            int facing = player != null ? player.Facing : 1;
            if (Mathf.Abs(arrow.Heading.x) > 0.15f) facing = arrow.Heading.x > 0 ? -1 : 1;
            if (animator != null) animator.PlayCatch(facing, hitstop);
            // The kit's four frames: a star that stays with her hand, then rings left hanging where
            // it happened. A win, so no flash and no flinch.
            Vector3 hand = transform.position + new Vector3(facing * 0.55f, 0.3f, 0f);
            SpriteBurst.Play(hand, facing, 23, EffectArt.Catch, new[] { .08f, .16f, .24f, .32f },
                             unscaled: true, follow: transform, followFrames: 2);
            Hitstop.Freeze(hitstop);
            Sfx.Play(Sfx.Id.EkoCatch);
            return false;
        }
    }
}
