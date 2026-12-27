using NixAndEko.Art;
using NixAndEko.Environment;
using NixAndEko.Player;
using NixAndEko.Util;
using UnityEngine;
using Hitstop = NixAndEko.Util.Hitstop;

namespace NixAndEko.Combat
{
    /// <summary>
    /// Eko: a faerie (they/them) who rides <em>inside</em> Nix's arrow. Every Nix arrow is
    /// visually blue for that reason — Eko is nested in it. See <see cref="EkoSummoner"/> for
    /// the three-way L1 flow: tap dashes Nix to the stuck arrow, hold morphs the arrow into
    /// the phantom for a frozen-time aimed shot.
    ///
    /// <para><b>Phantom states</b></para>
    /// While <see cref="Active"/> is true, the phantom stands frozen at the arrow's position.
    /// <see cref="EkoSummoner"/> writes <see cref="AimDirection"/> every frame from Nix's own
    /// input reader (stick or mouse relative to the phantom's world position) and this component
    /// draws the reticle + straight-line preview. On release, <see cref="Loose"/> fires a blue
    /// arrow along the held aim; the arrow's catch target is Nix, so a shot that connects still
    /// runs through <see cref="EkoArrowTarget"/> for the reload + momentum + <b>+1 air jump</b>.
    /// </summary>
    public class Eko : MonoBehaviour
    {
        [Header("References")]
        public SpriteRenderer sprite;
        public Arrow arrowPrefab;
        [Tooltip("Reticle shown while aiming the phantom.")]
        public Transform aimIndicator;
        public SpriteRenderer aimIndicatorRenderer;
        [Tooltip("Straight-line preview of Eko's next shot.")]
        public LineRenderer trajectory;
        [Tooltip("Nix — orb-home target on dismiss.")]
        public PlayerController player;
        [Tooltip("Eko's own controller — set by PlayerFactory; frozen throughout.")]
        public PlayerController ekoPlayer;
        [Tooltip("Nix's bow — read for arrow launch speed so Eko's blues match Nix's shot speed.")]
        public Bow nixBow;

        [Header("Look")]
        [Tooltip("How far the straight preview reaches before giving up.")]
        public float previewDistance = 40f;
        [Tooltip("How far off Eko the reticle sits along the current aim.")]
        public float indicatorDistance = 1.4f;
        public Color previewColor = Glowroot.Spirit[0];
        public Color aimColor     = Glowroot.Spirit[0];

        [Header("Aim assist (homing)")]
        [Tooltip("Perpendicular tolerance (world units) for the phantom's shot to home in on a " +
                 "target. Zero disables homing.")]
        public float assistRadius = 1.5f;
        [Tooltip("Along-aim minimum distance for aim assist to engage.")]
        public float assistMinDistance = 1.0f;
        [Tooltip("Along-aim maximum distance for aim assist to engage.")]
        public float assistMaxDistance = 30f;

        static readonly Color burstColor = Glowroot.Spirit[0];
        const int PhantomSortingOrder = 11;
        const float CatchHitstop = 0.1f;

        /// <summary>True while the phantom is out at the arrow.</summary>
        public bool Active { get; private set; }

        /// <summary>Aim written by <see cref="EkoSummoner"/> each frame; consumed by
        /// <see cref="Loose"/> at fire time.</summary>
        public Vector2 AimDirection { get; set; } = Vector2.right;

        /// <summary>Show / hide the reticle + trajectory line. <see cref="EkoSummoner"/> turns
        /// this off during the morph animation and while the phantom is dormant after firing
        /// (waiting for Nix to touch ground before it orbs home).</summary>
        public bool AimUiVisible { get; set; }

        /// <summary>How gathered the copy is: 0 = still a point of light, 1 = Nix's full pose.</summary>
        public float GatherT { get; set; } = 1f;
        /// <summary>Has this summoning already fired its shot?</summary>
        public bool HasLoosed { get; private set; }

        void Awake() => HideAimUI();

        // ------------------------------------------------------------------ lifecycle
        public void Summon(Vector3 position, int facing)
        {
            transform.position = position;
            AimDirection = new Vector2(facing >= 0 ? 1 : -1, 0f);

            if (sprite != null)
            {
                sprite.enabled = true;
                sprite.sortingOrder = PhantomSortingOrder;
                sprite.color = Color.white;

                float mag = Mathf.Abs(sprite.transform.localScale.x);
                if (mag < 0.01f) mag = 1f;
                sprite.transform.localScale = new Vector3(mag * (facing >= 0 ? 1 : -1), 1f, 1f);
            }

            GatherT = 1f;
            HasLoosed = false;
            Active = true;
            gameObject.SetActive(true);
            Sfx.Play(Sfx.Id.EkoSpawn);
        }

        public void Dismiss()
        {
            if (ekoPlayer != null) ekoPlayer.SetFrozen(false);
            Active = false;
            HideAimUI();
            if (trajectory != null) trajectory.positionCount = 0;
            gameObject.SetActive(false);
        }

        public void DismissWithOrb()
        {
            if (!Active) return;
            Vector3 from = transform.position;
            Vector3 to = player != null ? player.transform.position : from;
            EkoOrb.Fly(from, to, 0.2f);
            Dismiss();
        }

        public void Vanish()
        {
            if (!Active) return;
            Particle.Burst(transform.position, burstColor, 16, 6f, 0.4f, 0.8f);
            Sfx.Play(Sfx.Id.EkoZip, 0.75f);
            Dismiss();
        }

        // ------------------------------------------------------------------ per-frame visuals
        void Update()
        {
            if (!Active || sprite == null) return;
            if (PauseMenu.IsGameplayPaused) { HideAimUI(); return; }

            if (AimUiVisible)
            {
                UpdateAimIndicator();
                UpdatePreview();
            }
            else HideAimUI();
        }

        void UpdateAimIndicator()
        {
            if (aimIndicator == null) return;
            aimIndicator.gameObject.SetActive(true);
            aimIndicator.position = transform.position + (Vector3)AimDirection * indicatorDistance;
            aimIndicator.right = AimDirection;
            if (aimIndicatorRenderer != null) aimIndicatorRenderer.color = aimColor;
        }

        void HideAimUI()
        {
            if (aimIndicator != null) aimIndicator.gameObject.SetActive(false);
            if (trajectory != null) trajectory.positionCount = 0;
        }

        void UpdatePreview()
        {
            if (trajectory == null) return;

            Vector2 origin = transform.position;
            Vector2 end    = origin + AimDirection * previewDistance;

            LayerMask mask = ekoPlayer != null ? ekoPlayer.groundMask : default;
            if (mask.value != 0)
            {
                var hit = Physics2D.Raycast(origin, AimDirection, previewDistance, mask);
                if (hit.collider != null) end = hit.point;
            }

            trajectory.positionCount = 2;
            trajectory.SetPosition(0, origin + AimDirection * Mathf.Min(1.5f, Vector2.Distance(origin, end)));
            trajectory.SetPosition(1, end);
            trajectory.startColor = previewColor;
            trajectory.endColor = new Color(previewColor.r, previewColor.g, previewColor.b, 0f);
        }

        // ------------------------------------------------------------------ firing
        /// <summary>Loose the phantom's spectral shot along the held aim. Purely spectral: fades
        /// on stick (never a pickup), never registered as <see cref="Bow.LastFiredArrow"/>, so
        /// it can't be dashed to or morphed into another phantom. Its one job is to catch Nix
        /// mid-flight — the catch grants the bonus (spectral) arrow slot, momentum boost, glide
        /// refill and +1 air jump through <see cref="EkoArrowTarget"/>.</summary>
        public Arrow Loose(float speed, Collider2D nixCol)
        {
            if (arrowPrefab == null)
            {
                Debug.LogWarning("[Eko] No arrow prefab assigned.", this);
                return null;
            }

            Arrow.ClearBlueArrows();   // one Eko shot at a time: the new one replaces any still flying

            HasLoosed = true;
            Quaternion rot = Quaternion.FromToRotation(Vector3.right, AimDirection);
            Arrow arrow = Instantiate(arrowPrefab, transform.position, rot);
            arrow.gameObject.SetActive(true);
            arrow.flyStraight = true;
            arrow.isEkoArrow = true;
            arrow.blue = true;                       // spectral tint via ApplyTint; spent on use
            arrow.ekoAim = AimDirection;
            arrow.SetCatchTarget(nixCol);            // catches Nix for the bonuses

            // Aim assist for the phantom's shot: a live enemy or Nix inside the cone hijacks
            // the arrow. Shooter is the phantom, so it doesn't home to itself.
            Transform homing = AimAssist.FindTarget(transform.position, AimDirection, transform,
                assistRadius, assistMinDistance, assistMaxDistance);
            if (homing != null) arrow.HomeTo(homing);

            arrow.Launch(AimDirection * speed, 1f);
            return arrow;
        }

        /// <summary>Legacy stub so <see cref="Arrow.Impact"/>'s Frozen branch compiles — under
        /// this design the phantom is never in a "solid frozen-catch" role.</summary>
        public bool Frozen => false;

        /// <summary>Legacy: unreachable now. Kept for API parity with <see cref="Arrow.Impact"/>.</summary>
        public void OnNixArrowHit(Arrow arrow)
        {
            if (!Active || player == null || arrow == null) return;
            Hitstop.Freeze(CatchHitstop);
            arrow.MarkReclaimed();
            Destroy(arrow.gameObject);
            Vanish();
        }
    }
}
