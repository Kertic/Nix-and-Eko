using System.Collections.Generic;
using NixAndEko.Art;
using NixAndEko.Util;
using UnityEngine;

namespace NixAndEko.Combat
{
    /// <summary>
    /// A fired arrow. Flies as a physics body, orients to its velocity, and on impact either
    /// triggers an <see cref="IArrowHittable"/> or sticks into the surface as a decoration
    /// (stuck arrows are inert — they cannot be stood on).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class Arrow : MonoBehaviour
    {
        [Tooltip("Seconds before a stuck arrow disappears (0 = never).")]
        public float stuckLifetime = 1f;
        [Tooltip("Seconds before an in-flight arrow that never hits anything despawns.")]
        public float flightLifetime = 4f;
        [Tooltip("Gravity scale while flying.")]
        public float gravityScale = 2.2f;

        [Header("Charge (0..1), set by the Bow at launch")]
        [Range(0f, 1f)] public float charge;

        [Header("Eko")]
        [Tooltip("Ignore gravity and fly dead straight — every arrow does this now (Nix's too), " +
                 "kept as an explicit flag so a future gravity-arc arrow can opt out.")]
        public bool flyStraight;
        [Tooltip("Fired by Eko — catching Nix with it reloads her air shot instead of doing nothing.")]
        public bool isEkoArrow;
        [Tooltip("Eko's aim direction — the way Nix gets flung when this arrow catches her (set by Eko).")]
        public Vector2 ekoAim = Vector2.right;

        [Header("Nix's arrow")]
        [Tooltip("This is Nix's single physical arrow — it becomes a walk-over pickup where it lands instead of despawning.")]
        public bool isNixArrow;
        [Tooltip("Drawn blue — set when Nix is wielding one of Eko's arrows.")]
        public bool blue;
        [Tooltip("How close Nix must come to a landed arrow to reclaim it (world units).")]
        public float pickupRadius = 0.7f;
        [Tooltip("Tint on Nix's persistent arrow. Its colours are already in the sprite.")]
        public Color normalTint = Color.white;
        [Tooltip("Degrees per second the homing arrow can turn toward its mark (aim assist).")]
        public float homingTurnRate = 720f;
        [Tooltip("Max seconds a homing arrow chases before giving up and despawning, so a shot " +
                 "that can't connect doesn't orbit forever.")]
        public float homingLifetime = 2.5f;

        /// <summary>True once this arrow has stuck as a walk-over pickup (Nix's own, non-blue,
        /// landed). EkoSummoner reads this to decide when the auto-fetch is eligible.</summary>
        public bool IsPickup => _isPickup;

        /// <summary>Mark this arrow as taken by an external claimant (Eko's mid-flight catch, a
        /// fetch orb, etc.) so the safety-net re-grant in <see cref="OnDestroy"/> stays quiet —
        /// otherwise a caller destroying the arrow would double-give Nix a fresh one on top of
        /// whatever the claimant hands back.</summary>
        public void MarkReclaimed() => _reclaimed = true;

        Rigidbody2D _rb;
        Collider2D _col;
        bool _stuck;
        /// <summary>Nix's collider for an Eko arrow — see <see cref="SetCatchTarget"/>.</summary>
        Collider2D _catchCol;
        IArrowHittable _catchHittable;
        /// <summary>The arrow must clear Nix's bounds once before a catch counts (anti free-catch on spawn).</summary>
        bool _catchArmed;
        /// <summary>When set, the arrow curves toward this and phases through everything else — see <see cref="HomeTo"/>.</summary>
        Transform _homingTarget;
        float _homeSpeed;
        float _homingAge;

        /// <summary>Nix arrow pickup state: the bow to hand back to, the player to reclaim on, and flight age.</summary>
        Bow _pickupBow;
        Collider2D _playerCol;
        bool _isPickup;      // stuck as a reclaimable arrow on the ground
        bool _reclaimed;     // Nix has taken this arrow back (via walk-over); don't re-grant on destroy
        float _flightAge;

        /// <summary>
        /// Every live arrow, so a freshly fired one can be told to pass through the others.
        /// Without this, two arrows sharing space — successive shots spawn on top of each other at
        /// the muzzle, or two arcs crossing mid-air — collide and both freeze in place.
        /// </summary>
        static readonly List<Arrow> Active = new List<Arrow>();

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _col = GetComponent<Collider2D>();
            _rb.gravityScale = gravityScale;
            _rb.freezeRotation = true;   // we orient the arrow to its velocity; keep physics from spinning it
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        void OnDestroy()
        {
            Active.Remove(this);
            // Safety net: if Nix's own (non-blue) arrow despawns mid-flight (flew off into the void)
            // without ever landing or being reclaimed, hand it straight back so she can't be
            // soft-locked out of ever having an arrow again. Blue arrows are Eko's and spent on use,
            // and a landed/stuck arrow (_stuck) is either a live pickup or a fading blue one — neither
            // should re-grant.
            if (isNixArrow && !blue && !_stuck && !_reclaimed && _pickupBow != null)
                _pickupBow.GiveArrow(false);
        }

        /// <summary>
        /// Register Nix as this Eko arrow's catch target. The arrow never physically collides with
        /// her, so it never shoves her — the momentum boost is applied deliberately by
        /// <see cref="Bow.EkoLaunch"/> along Eko's aim, not by an incidental collision impulse (that
        /// would double up on straight shots and be absent on trigger-based homing shots). The
        /// catch is detected by overlap once the arrow has first cleared her bounds, so an arrow
        /// spawned on top of her (Eko stands where Nix was) can't hand back a free reload on frame one.
        /// </summary>
        public void SetCatchTarget(Collider2D nixCol)
        {
            if (nixCol == null || _col == null) return;
            _catchCol = nixCol;
            _catchHittable = nixCol.GetComponentInParent<IArrowHittable>();
            _catchArmed = false;
            Physics2D.IgnoreCollision(_col, nixCol, true);   // never impulse Nix
        }

        /// <summary>
        /// Mark this as Nix's single physical arrow: it becomes a walk-over pickup where it lands
        /// (rather than despawning), never shoves Nix in flight, and carries the blue flag so a
        /// reclaimed Eko-arrow stays blue. <paramref name="playerCol"/> is Nix's collider, used for
        /// the walk-over reclaim test.
        /// </summary>
        public void SetNixArrow(Bow bow, Collider2D playerCol, bool isBlue)
        {
            isNixArrow = true;
            blue = isBlue;
            _pickupBow = bow;
            _playerCol = playerCol;
            if (playerCol != null && _col != null)
                Physics2D.IgnoreCollision(_col, playerCol, true);   // never shove Nix while flying
            ApplyTint();
        }

        void ApplyTint()
        {
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr == null) return;
            // Blue arrows are visually a beam of light instead of a shaft — swap in the beam
            // sprite the first time we're tinted (Sprite instances are cached in a static, so
            // this stays cheap across many shots). White tint on top of the pre-baked colours in
            // the beam sprite keeps them from washing out.
            if (blue)
            {
                if (sr.sprite == null || _tintedAsBeam == false)
                {
                    sr.sprite = GetBeamSprite();
                    _tintedAsBeam = true;
                }
                sr.color = Color.white;
            }
            else if (isNixArrow) sr.color = normalTint;
        }

        bool _tintedAsBeam;
        static Sprite GetBeamSprite() => EffectArt.Streak();

        /// <summary>
        /// Aim assist: curve toward <paramref name="target"/> and phase through everything else,
        /// so an Eko shot released while Nix is on the preview line always finds its mark. Turns
        /// the arrow into a trigger (no physical blocking) and steers it manually.
        /// </summary>
        public void HomeTo(Transform target)
        {
            _homingTarget = target;
            // A homing arrow curves *into* Nix, so it can't rely on the "clear her bounds first"
            // guard (it would never clear, and would orbit her forever). Aim assist only engages
            // past a minimum range (see EkoSummoner), so arming immediately can't self-catch on
            // spawn either.
            _catchArmed = true;
            if (_col != null) _col.isTrigger = true;   // pass through walls; still reports overlaps
        }

        /// <summary>Launch the arrow. Called by the Bow (and by Eko).</summary>
        public void Launch(Vector2 velocity, float chargeAmount)
        {
            charge = chargeAmount;
            _rb.gravityScale = _homingTarget != null || flyStraight ? 0f : gravityScale;
            _homeSpeed = velocity.magnitude;

            // Never collide with another arrow — set before the next physics step so no impulse lands.
            foreach (Arrow other in Active)
                if (other != null && other._col != null)
                    Physics2D.IgnoreCollision(_col, other._col, true);
            Active.Add(this);

            _rb.linearVelocity = velocity;
            ApplyTint();
            Orient();
            // Nix's arrow persists as a pickup where it lands, so it isn't on the despawn clock —
            // it's only despawned if it flies off and never hits anything (handled in FixedUpdate).
            if (!isNixArrow && flightLifetime > 0f) Destroy(gameObject, flightLifetime + stuckLifetime);
        }

        void Update()
        {
            if (_stuck) return;
            Orient();
        }

        void FixedUpdate()
        {
            if (_isPickup) { TryReclaim(); return; }
            if (_stuck) return;

            if (isNixArrow)
            {
                // A Nix arrow that never connects falls away eventually, rather than living forever.
                _flightAge += Time.fixedDeltaTime;
                if (flightLifetime > 0f && _flightAge >= flightLifetime) { Destroy(gameObject); return; }
            }

            if (TryCatchNix()) return;                 // arrow consumed itself catching Nix
            if (_homingTarget != null) HomingSteer();
        }

        /// <summary>Walk-over pickup is intentionally disabled on the "Eko dashes to the arrow"
        /// branch — retrieval is deliberate now (L1 tap to dash to the arrow, or R2 to send
        /// Eko fetching). A stuck arrow sits as a pickup marker in the world until one of those
        /// consumes it.</summary>
        void TryReclaim() { /* no-op — see summary */ }

        /// <summary>
        /// Detect an Eko arrow catching Nix by overlap (physical collision with her is ignored, so
        /// nothing shoves her). Requires the arrow to have cleared her bounds once first, so a shot
        /// spawned overlapping her doesn't catch on frame one. Returns true (and destroys the arrow)
        /// on a catch.
        /// </summary>
        bool TryCatchNix()
        {
            if (_catchCol == null) return false;

            bool overlap = _col.bounds.Intersects(_catchCol.bounds);
            if (!_catchArmed)
            {
                if (!overlap) _catchArmed = true;   // cleared her once — a re-entry now counts
                return false;
            }

            if (!overlap) return false;

            // OnArrowHit reloads Nix's air shot + glide and applies the EkoLaunch boost.
            _catchHittable?.OnArrowHit(this);
            Destroy(gameObject);
            return true;
        }

        /// <summary>The way it is travelling.</summary>
        public Vector2 Heading => _rb != null && _rb.linearVelocity.sqrMagnitude > 0.01f
            ? _rb.linearVelocity.normalized : ekoAim;

        /// <summary>Seconds until one of Eko's arrows reaches <paramref name="nixCol"/>, so she can put
        /// a hand out for it. Infinity when nothing is on course.</summary>
        public static float TimeToCatch(Collider2D nixCol, out Vector2 heading)
        {
            float best = float.PositiveInfinity;
            heading = Vector2.zero;
            foreach (Arrow a in Active)
            {
                if (a == null || nixCol == null || a._catchCol != nixCol || !a._catchArmed) continue;
                Vector2 to = (Vector2)nixCol.bounds.center - a._rb.position, v = a._rb.linearVelocity;
                float along = Vector2.Dot(to, v.normalized);
                bool onCourse = a._homingTarget != null || (to - v.normalized * along).magnitude < 0.7f;
                if (along <= 0f || !onCourse) continue;
                float t = along / Mathf.Max(0.01f, v.magnitude);
                if (t < best) { best = t; heading = v.normalized; }
            }
            return best;
        }

        void HomingSteer()
        {
            // A chase that can't connect (target gone, or Nix out-running it) despawns instead of
            // orbiting for the arrow's whole flight lifetime.
            _homingAge += Time.fixedDeltaTime;
            if (_homingTarget == null || _homingAge >= homingLifetime) { Destroy(gameObject); return; }

            // Steer the velocity toward the mark at a fixed turn rate — fast enough to guarantee
            // the hit, slow enough to read as a curving arrow rather than a snap.
            Vector2 to = (Vector2)_homingTarget.position - _rb.position;
            if (to.sqrMagnitude < 0.0001f) return;

            float speed = Mathf.Max(_homeSpeed, 0.01f);
            Vector2 current = _rb.linearVelocity.sqrMagnitude > 0.0001f
                ? _rb.linearVelocity.normalized : to.normalized;
            float maxRad = homingTurnRate * Mathf.Deg2Rad * Time.fixedDeltaTime;
            Vector2 steered = Vector3.RotateTowards(current, to.normalized, maxRad, 0f);
            _rb.linearVelocity = steered.normalized * speed;
        }

        void Orient()
        {
            Vector2 v = _rb.linearVelocity;
            if (v.sqrMagnitude > 0.01f)
                transform.right = v.normalized;
        }

        void OnCollisionEnter2D(Collision2D collision)
        {
            Vector2 point = collision.GetContact(0).point;
            if (!MovingInto(point)) return;
            Impact(collision.collider, point);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            // Triggers don't give a contact point; the nearest point on the other collider is
            // the closest stand-in for "where would we touch it".
            Vector2 point = other.ClosestPoint(transform.position);
            if (!MovingInto(point)) return;
            Impact(other, point);
        }

        /// <summary>
        /// True only when the arrow is actually flying toward <paramref name="point"/> — i.e. the
        /// hit is ahead of it along its travel vector, not behind or beside it. Stops an arrow
        /// that spawns already overlapping something (the muzzle, a wall corner, the ground under
        /// a grounded shot) from instantly sticking to a surface it's really moving away from:
        /// moving right, it only catches things to its right; moving up, only things above; etc.
        /// </summary>
        bool MovingInto(Vector2 point)
        {
            if (_homingTarget != null) return true;      // homing shots always connect with their mark
            Vector2 v = _rb.linearVelocity;
            if (v.sqrMagnitude < 0.0001f) return true;   // not moving: no direction to gate on
            return Vector2.Dot(v, point - (Vector2)transform.position) > 0f;
        }

        void Impact(Collider2D other, Vector2 point)
        {
            if (_stuck || _isPickup) return;

            // Aim-assist arrows phase through everything that isn't their mark — walls, floors,
            // switches all ignored, so the shot can't be stopped short of Nix.
            if (_homingTarget != null &&
                other.transform != _homingTarget && !other.transform.IsChildOf(_homingTarget))
                return;

            // One of Nix's own arrows striking a planted (frozen) Eko hands the shot back — the
            // phantom orbs the arrow home to Nix as a retrieval, replacing the older swap-places
            // teleport (see Eko.OnNixArrowHit). Only fires on the frozen phantom: while the
            // player is walking Eko around (Active && !Frozen), the arrow instead passes clean
            // through him so the possessed body isn't a magnet for stray arrows. Impact returns
            // before Stick either way — the retrieval consumes the arrow itself, and the walk-
            // through case ignores the pair so the collision never re-fires.
            if (!isEkoArrow)
            {
                var eko = other.GetComponentInParent<Eko>();
                if (eko != null && eko.Active)
                {
                    if (eko.Frozen)
                    {
                        eko.OnNixArrowHit(this);
                        return;
                    }
                    // Live phantom: never impact him. IgnoreCollision keeps subsequent contacts
                    // silent too, so an arrow that scrapes his side doesn't get glued to him.
                    if (_col != null) Physics2D.IgnoreCollision(_col, other, true);
                    return;
                }
            }

            // Give the struck object a chance to react (and to reject sticking). Nix's single arrow
            // still triggers a "consume" target (switch, breakable, enemy) but is never destroyed by
            // it — it drops right there as a pickup so she can always get it back.
            var hittable = other.GetComponentInParent<IArrowHittable>();
            if (hittable != null)
            {
                bool shouldStick = hittable.OnArrowHit(this);
                if (!shouldStick && !isNixArrow) { Destroy(gameObject); return; }
            }

            // Beam-mode (blue) arrows never embed — they're spectral. Pop them right where they
            // land so there's no confusing "blue shaft" left in the wall to try to dash to.
            if (blue) { BeamPop(); return; }

            Stick(other.transform);
        }

        /// <summary>Pop every blue arrow still in the world. Eko only ever has one shot out: loosing
        /// a new one ends the ones before it (see <see cref="Eko.Loose"/>).</summary>
        public static void ClearBlueArrows()
        {
            // Destroy is deferred to the end of the frame, so the list doesn't change under us.
            foreach (Arrow a in Active)
                if (a != null && a.blue) a.BeamPop();
        }

        /// <summary>Visual + audio for a beam-mode arrow ending its flight. A short blue burst
        /// in place of the "thunk-and-stick" a normal arrow does.</summary>
        void BeamPop()
        {
            Particle.Burst(transform.position, Glowroot.Spirit[0], 8, 5f, 0.25f, 0.5f);
            Sfx.Play(Sfx.Id.EkoZip, 1.3f, 0.6f);
            Destroy(gameObject);
        }

        void Stick(Transform surface)
        {
            _stuck = true;
            _rb.linearVelocity = Vector2.zero;
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.simulated = true;

            // Stuck arrows are purely cosmetic — never standable, never blocking.
            _col.enabled = false;

            // Thunk — audio cue so the player can hear their arrow land off-screen, matching
            // the off-screen indicator that draws the arrow's edge marker.
            Sfx.Play(Sfx.Id.ArrowStick, blue ? 1.35f : 1f);

            if (isNixArrow)
            {
                // Nix's own (non-blue) arrow waits where it fell as a walk-over pickup. NOT
                // parented — a struck target that later dies (an enemy) shouldn't take the
                // pickup with it. Instead a follower tracks the surface's per-frame delta, so
                // the arrow rides an opening gate / moving platform / patrolling enemy while
                // it's alive but stays put in world if the surface is destroyed.
                if (!blue)
                {
                    _isPickup = true;
                    if (surface != null && SurfaceCanMove(surface))
                        gameObject.AddComponent<StuckArrowFollower>().Follow(surface);
                    return;
                }
                // A blue arrow is Eko's, spent on use — it just fades, never reclaimed.
                if (stuckLifetime > 0f) Destroy(gameObject, stuckLifetime);
                return;
            }

            // Other arrows ride moving platforms via parenting — they're time-limited (fade after
            // stuckLifetime) so being destroyed alongside the surface is a non-issue.
            transform.SetParent(surface, worldPositionStays: true);
            if (stuckLifetime > 0f) Destroy(gameObject, stuckLifetime);
        }

        /// <summary>True if the surface can shift under our feet after we stick — a moving
        /// platform, a switch-driven gate, an enemy. Static ground doesn't need the follower's
        /// per-frame delta cost, so skip it there.</summary>
        static bool SurfaceCanMove(Transform surface)
        {
            if (surface.GetComponentInParent<NixAndEko.Environment.MovingPlatform>() != null) return true;
            if (surface.GetComponentInParent<NixAndEko.Environment.Gate>() != null) return true;
            if (surface.GetComponentInParent<EnemyHealth>() != null) return true;
            return false;
        }
    }
}
