using NixAndEko.Art;
using NixAndEko.Combat;
using NixAndEko.Util;
using UnityEngine;

namespace NixAndEko.Player
{
    /// <summary>
    /// Nix's non-locomotion visual accents:
    ///
    /// <list type="bullet">
    /// <item>Eko as a small pool of light — the same form Eko wears while zipping around on retrievals
    /// (see <see cref="EkoOrb"/>) — that hovers around Nix's head whenever the phantom is riding
    /// with her (<see cref="Eko.Active"/> false AND <see cref="EkoSummoner.Fetching"/> false). It
    /// leaks a small trail of blue particles behind it so the "faerie-y" motion reads at a glance.
    /// The moment Eko is deployed OR sent out on a fetch, the head-orbit ball hides — the phantom
    /// is out doing something else and shouldn't visually double up next to Nix.</item>
    /// <item>The soft light she carries: cool haze normally, spirit light while her trim is lit.</item>
    /// </list>
    ///
    /// The Eko ball lives under the player root so its orbit
    /// isn't mirrored by facing. Its alpha tracks the main sprite's so ghost mode dims
    /// it alongside Nix herself.
    /// </summary>
    public class PlayerVisuals : MonoBehaviour
    {
        public PlayerController player;
        public Bow bow;
        public Eko eko;
        public EkoSummoner summoner;
        public SpriteRenderer mainSprite;

        [Header("Eko ball (floating around Nix's head)")]
        public Transform ekoBall;
        public SpriteRenderer ekoBallRenderer;
        public Color ekoBallColor = Color.white;
        [Tooltip("Center of the orbit, in local space relative to the player root (above her head).")]
        public Vector2 orbitCenter = new Vector2(-0.1f, 1.55f);
        [Tooltip("Orbit radius in world units.")]
        public float orbitRadius = 0.75f;
        [Tooltip("Vertical squash on the orbit so it reads as a hovering loop rather than a flat circle.")]
        public float orbitVerticalScale = 0.25f;
        [Tooltip("Radians per second around the orbit.")]
        public float orbitSpeed = 2.2f;
        [Tooltip("Small vertical bob added on top of the orbit so the ball feels alive.")]
        public float bobAmplitude = 0.06f;
        public float bobFrequency = 2.4f;

        [Header("Eko ball trail")]
        [Tooltip("Average seconds between dropped trail particles. Randomised ±30% per drop so the " +
                 "trail doesn't march in exact time with the orbit.")]
        public float trailInterval = 0.14f;
        [Tooltip("Lifetime of each trail particle in seconds.")]
        public float trailLifetime = 0.35f;
        [Tooltip("Starting scale of each trail particle (world units).")]
        public float trailStartScale = 0.5f;

        [Header("Light")]
        public SpriteRenderer glow;
        public PlayerAnimator animator;
        public Color restingGlow = Glowroot.Alpha(Glowroot.Mist[2], 0.35f);
        public Color litGlow = Glowroot.Alpha(Glowroot.Spirit[0], 0.55f);
        [Tooltip("Flares to this while the arrow lands in her hand.")]
        public Color catchGlow = Glowroot.Alpha(Glowroot.Spirit[0], 0.8f);

        float _nextTrailDrop;

        void LateUpdate()
        {
            float alpha = mainSprite != null ? mainSprite.color.a : 1f;

            // ---- Eko ball
            if (ekoBall != null)
            {
                // Eko rides IN Nix's arrow now — the moment she fires (LastFiredArrow alive),
                // Eko has left her side and is in the arrow. The head-orbit ball reflects that:
                // hides when the phantom is out, when a fetch is in flight, OR when Nix's arrow
                // is currently in the world (Eko's riding it, not with her).
                bool ekoDeployed = eko != null && eko.Active;
                bool ekoFetching = summoner != null && summoner.Fetching;
                bool ekoInArrow  = bow != null && bow.LastFiredArrow != null;
                bool showBall = !ekoDeployed && !ekoFetching && !ekoInArrow;

                if (ekoBallRenderer != null && ekoBallRenderer.enabled != showBall)
                    ekoBallRenderer.enabled = showBall;

                if (showBall)
                {
                    // Unscaled time so hitstop / pause don't leave the ball frozen mid-orbit in
                    // a jarring spot — orbs already run on unscaled time (see EkoOrb), so this
                    // matches. Pause menu hides everything anyway, so this really only affects
                    // brief hitstop freezes.
                    float t = Time.unscaledTime;
                    float ang = t * orbitSpeed;
                    float x = Mathf.Cos(ang) * orbitRadius;
                    float y = Mathf.Sin(ang) * orbitRadius * orbitVerticalScale
                              + Mathf.Sin(t * bobFrequency) * bobAmplitude;
                    ekoBall.localPosition = new Vector3(orbitCenter.x + x, orbitCenter.y + y, 0f);

                    if (ekoBallRenderer != null)
                    {
                        Color c = ekoBallColor;
                        c.a *= alpha;
                        ekoBallRenderer.color = c;
                        ekoBallRenderer.sprite = EkoArt.At(t);
                    }

                    // Bleed a small trail of blue particles behind the orbit. Skipped while the
                    // main sprite is barely visible (ghost mode), so a possession dip doesn't
                    // dump a puff of leftover trail into an empty spot.
                    if (alpha > 0.6f && !NixAndEko.Environment.PauseMenu.IsGameplayPaused
                        && Time.unscaledTime >= _nextTrailDrop)
                    {
                        DropTrailParticle(alpha);
                        _nextTrailDrop = Time.unscaledTime + trailInterval * Random.Range(0.7f, 1.3f);
                    }
                }
                else
                {
                    // Keep the drop timer close to "now" so the trail resumes immediately the
                    // next time the ball reappears, rather than dumping a stale backlog.
                    _nextTrailDrop = Time.unscaledTime + trailInterval;
                }
            }

            if (glow != null)
            {
                Color g = animator != null && animator.Lit ? (animator.Contact ? catchGlow : litGlow) : restingGlow;
                g.a *= alpha;
                glow.color = g;
            }
        }

        /// <summary>Spawn one short-lived blue puff at the ball's current world position — falls
        /// slightly and shrinks. Uses <see cref="Particle.Spawn"/> directly (not Burst) so we get
        /// a single trailing dot per call rather than a radial pop.</summary>
        void DropTrailParticle(float alpha)
        {
            if (ekoBall == null) return;

            // Small downward-and-back drift so the trail looks like it's shedding off the moving
            // orb, not radiating out of it. `back` follows the orbital-tangent direction reversed
            // — a rough cheap approximation using the current position relative to the head is
            // good enough for a decorative puff.
            Vector3 pos = ekoBall.position;
            Vector2 back = Random.insideUnitCircle * 0.3f + new Vector2(0f, -0.15f);

            var p = Particle.Spawn(pos, Quaternion.identity,
                                   Vector3.one * (trailStartScale * Random.Range(0.7f, 1.15f)),
                                   sortingOrder: 24);   // just under the ball (25)
            p.velocity = back;
            p.drag = 3f;
            p.gravity = 0f;
            p.lifetime = trailLifetime * Random.Range(0.75f, 1.15f);
            Color start = Glowroot.Alpha(Glowroot.Spirit[0], alpha);
            p.startColor = start;
            p.endColor = Glowroot.Alpha(Glowroot.Tide[3], 0f);
            p.startScale = 1f;
            p.endScale = 0.1f;
            p.Play();
        }
    }
}
