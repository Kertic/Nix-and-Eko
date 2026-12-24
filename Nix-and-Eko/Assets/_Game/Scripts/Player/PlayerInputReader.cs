using UnityEngine;
using UnityEngine.InputSystem;

namespace NixAndEko.Player
{
    /// <summary>
    /// Thin wrapper over an <see cref="InputActionAsset"/> so the rest of the code never
    /// touches the Input System directly. Point <see cref="actions"/> at the project's
    /// InputSystem_Actions asset (Player map). No generated wrapper class required.
    ///
    /// Keyboard/mouse and gamepad are both live at once; nothing has to be switched between.
    /// Aiming and firing are decoupled: the right stick (gamepad) or the mouse cursor (KB&amp;M)
    /// only <em>aims</em> — the shot is loosed by a discrete press of the Nix Bow button (R2 / LMB),
    /// never by the stick springing back. There is no draw/charge any more; every shot is full.
    ///
    /// Aim mode is a simple last-used-device heuristic: pushing the stick selects stick aiming
    /// (reticle shows only while it's deflected); moving the mouse selects mouse aiming (reticle
    /// tracks the cursor). <see cref="Combat.Bow"/> reads <see cref="AimStickActive"/> /
    /// <see cref="MouseAiming"/> and resolves the actual direction against the player's centre.
    ///
    /// Nix and the controllable Eko phantom each get their own reader over the same
    /// <see cref="InputActionAsset"/> — see <see cref="routed"/> and
    /// <see cref="manageActionMapLifecycle"/> for how control is handed between them (driven by
    /// <see cref="Combat.EkoSummoner"/>).
    /// </summary>
    [DefaultExecutionOrder(-100)]   // sample input before anything reads it this frame
    public class PlayerInputReader : MonoBehaviour
    {
        [Tooltip("Drag the InputSystem_Actions asset here. Uses the 'Player' action map.")]
        public InputActionAsset actions;

        [Tooltip("Optional; when set, the aim-stick thresholds below are taken from it.")]
        public PlayerConfig config;

        [Tooltip("Enable/disable the shared 'Player' action map on OnEnable/OnDisable. Nix's reader " +
                 "keeps this on; Eko's reader (which shares the same InputActionAsset) leaves it " +
                 "off so toggling the phantom's GameObject can't fight over who owns the map.")]
        public bool manageActionMapLifecycle = true;

        [Tooltip("While false, every output below reads as neutral (no input) regardless of what's " +
                 "actually being pressed — used to mute Nix's reader while the player is possessing " +
                 "Eko, and Eko's reader the rest of the time. Both readers sample the same physical " +
                 "input; only the routed one passes it through.")]
        public bool routed = true;

        [Header("Aim stick (gamepad)")]
        [Tooltip("How far the right stick must be pushed before it counts as aiming the bow.")]
        [Range(0.1f, 1f)]
        public float aimStickEngage = 0.6f;
        [Tooltip("The stick must fall back below this before aiming disengages — a little hysteresis so the reticle doesn't flicker at the threshold.")]
        [Range(0.05f, 1f)]
        public float aimStickRelease = 0.35f;

        InputAction _move, _aim, _glide, _phantom, _nixBow, _attack, _dodge, _jump, _crouch, _interact, _map, _pause;

        public Vector2 Move { get; private set; }
        /// <summary>Raw right-stick vector, deadzone applied by the Input System.</summary>
        public Vector2 Aim { get; private set; }

        /// <summary>True while the right stick is pushed far enough to count as aiming the bow.</summary>
        public bool AimStickActive { get; private set; }
        /// <summary>Unit direction the right stick is currently pushed (held from the last live frame).</summary>
        public Vector2 AimStickDirection { get; private set; } = Vector2.right;

        /// <summary>True when the mouse is the active aim device (KB&amp;M): the reticle tracks the cursor.</summary>
        public bool MouseAiming { get; private set; }

        public bool JumpPressed { get; private set; }

        /// <summary>The frame the Nix Bow button (R2 / LMB) went down — fires the shot; while
        /// possessing Eko, tries to send control home instead (see <see cref="Combat.EkoSummoner"/>).</summary>
        public bool NixBowPressed { get; private set; }
        /// <summary>True while the Nix Bow button is held.</summary>
        public bool NixBowHeld { get; private set; }
        /// <summary>The frame the Phantom button (L1 / E) went down — instant morph, no delay.</summary>
        public bool PhantomPressed { get; private set; }
        /// <summary>True while the Phantom button is held. During <see cref="Combat.EkoSummoner"/>
        /// aim, releasing it fires the phantom's shot.</summary>
        public bool PhantomHeld { get; private set; }
        /// <summary>The frame the Phantom button was released — fires the phantom's spectral shot.</summary>
        public bool PhantomReleased { get; private set; }
        /// <summary>The frame the Attack button (Square / Q / R1 / RMB) went down. Context-sensitive:
        /// if the last-fired arrow is stuck as a pickup, <see cref="Combat.EkoSummoner"/> consumes
        /// this frame as a tether dash to it; otherwise Nix's state machine treats it as a melee
        /// swing (only when she's actually holding an arrow).</summary>
        public bool AttackPressed { get; private set; }
        /// <summary>The frame the Dodge button (Circle / LeftShift) went down — dedicated roll.</summary>
        public bool DodgePressed { get; private set; }

        /// <summary>True while Glide (L2 / W) is held.</summary>
        public bool GlideHeld { get; private set; }

        /// <summary>True while Crouch (left stick or d-pad down / C) is held.</summary>
        public bool CrouchHeld { get; private set; }
        public bool InteractPressed { get; private set; }

        /// <summary>The frame the Map button (Select / M / Tab) went down — toggles the world map.</summary>
        public bool MapPressed { get; private set; }

        /// <summary>The frame the Pause button (Start / Escape) went down — toggles the pause menu.
        /// Sampled through the Input System's own device state so it still fires while
        /// <see cref="Time.timeScale"/> is 0 (the reader itself is timeScale-independent because
        /// Unity keeps the Input System polling regardless of scaled time).</summary>
        public bool PausePressed { get; private set; }

        void Awake()
        {
            if (actions == null)
            {
                Debug.LogError("[PlayerInputReader] No InputActionAsset assigned.", this);
                enabled = false;
                return;
            }

            if (config != null)
            {
                aimStickEngage = config.aimStickEngage;
                aimStickRelease = config.aimStickRelease;
            }

            var map = actions.FindActionMap("Player", throwIfNotFound: true);
            _move = map.FindAction("Move");
            _aim = map.FindAction("Aim");
            _glide = map.FindAction("Glide");
            // Phantom / Attack / Dodge were split out of the old "Eko" and "Melee" actions;
            // lookups stay lenient so a save from before the rename doesn't hard-fail on load.
            _phantom = map.FindAction("Phantom", throwIfNotFound: false);
            _attack  = map.FindAction("Attack",  throwIfNotFound: false)
                       ?? map.FindAction("Melee", throwIfNotFound: false);
            _dodge   = map.FindAction("Dodge",   throwIfNotFound: false);
            _nixBow  = map.FindAction("NixBow");
            _jump = map.FindAction("Jump");
            _crouch = map.FindAction("Crouch");
            _interact = map.FindAction("Interact");
            _map = map.FindAction("Map", throwIfNotFound: false);
            _pause = map.FindAction("Pause", throwIfNotFound: false);
        }

        void OnEnable()
        {
            if (manageActionMapLifecycle) actions?.FindActionMap("Player")?.Enable();
        }

        void OnDisable()
        {
            if (manageActionMapLifecycle) actions?.FindActionMap("Player")?.Disable();
            AimStickActive = false;
            GlideHeld = false;
            NixBowPressed = NixBowHeld = PhantomPressed = PhantomHeld = PhantomReleased = AttackPressed = DodgePressed = false;
        }

        void Update()
        {
            // Muted: someone else currently owns the physical input (see `routed`), OR the pause
            // menu is up. Read nothing, report nothing — the actions themselves stay enabled
            // (shared with whichever reader *is* routed right now, and needed by the pause menu
            // itself), only this reader's outputs go neutral. Gating here keeps every downstream
            // consumer (Bow reticle, Eko aim, controller state machine) inert without each having
            // to check pause on its own. The gate uses PauseMenu's own flag rather than
            // Time.timeScale so a brief hitstop freeze (which also sets timeScale to 0) doesn't
            // silently swallow inputs the player pressed during that flash frame.
            if (!routed || NixAndEko.Environment.PauseMenu.IsGameplayPaused)
            {
                Move = Vector2.zero;
                Aim = Vector2.zero;
                AimStickActive = false;
                MouseAiming = false;
                JumpPressed = false;
                NixBowPressed = NixBowHeld = PhantomPressed = PhantomHeld = PhantomReleased = AttackPressed = DodgePressed = false;
                GlideHeld = false;
                CrouchHeld = false;
                InteractPressed = false;
                MapPressed = false;
                return;
            }

            Move = _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;

            JumpPressed = _jump != null && _jump.WasPressedThisFrame();

            GlideHeld = _glide != null && _glide.IsPressed();

            NixBowPressed = _nixBow != null && _nixBow.WasPressedThisFrame();
            NixBowHeld = _nixBow != null && _nixBow.IsPressed();
            PhantomPressed = _phantom != null && _phantom.WasPressedThisFrame();
            PhantomHeld = _phantom != null && _phantom.IsPressed();
            PhantomReleased = _phantom != null && _phantom.WasReleasedThisFrame();
            AttackPressed = _attack != null && _attack.WasPressedThisFrame();
            DodgePressed = _dodge != null && _dodge.WasPressedThisFrame();

            UpdateAim();

            // Read the value rather than IsPressed(): only the value honours the stick binding's
            // deadzone, which is what keeps running at a downward angle from crouching.
            CrouchHeld = _crouch != null && _crouch.ReadValue<float>() >= (CrouchHeld ? 0.3f : 0.5f);
            InteractPressed = _interact != null && _interact.WasPressedThisFrame();
            MapPressed = _map != null && _map.WasPressedThisFrame();
            PausePressed = _pause != null && _pause.WasPressedThisFrame();
        }

        /// <summary>
        /// Track the aim stick as a plain engage/disengage with hysteresis, and pick which device
        /// owns aiming this frame. Pushing the stick claims stick aiming; moving the mouse (or a
        /// Nix Bow press with the pointer as the active device) claims mouse aiming.
        /// </summary>
        void UpdateAim()
        {
            Aim = _aim != null ? _aim.ReadValue<Vector2>() : Vector2.zero;

            float mag = Aim.magnitude;
            float release = Mathf.Min(aimStickRelease, aimStickEngage);
            AimStickActive = mag >= (AimStickActive ? release : aimStickEngage);
            if (mag >= aimStickEngage) AimStickDirection = Aim / mag;

            // Last-used-device heuristic: the stick wins while it's deflected; otherwise mouse
            // motion selects (and keeps) mouse aiming so the cursor reticle stays live for KB&M.
            if (AimStickActive) MouseAiming = false;
            else if (Mouse.current != null &&
                     Mouse.current.delta.ReadValue().sqrMagnitude > 0.01f) MouseAiming = true;
        }

        /// <summary>Consume a buffered jump press so it isn't re-used by another system this frame.</summary>
        public void ConsumeJump() => JumpPressed = false;
    }
}
