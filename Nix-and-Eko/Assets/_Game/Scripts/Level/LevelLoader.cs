using NixAndEko.Art;
using NixAndEko.Combat;
using NixAndEko.Player;
using NixAndEko.Util;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NixAndEko.Level
{
    /// <summary>
    /// Builds a <see cref="LevelData"/> asset at runtime, so a level authored in the Level Editor is
    /// assembled fresh from code every time the game launches — no baked scene objects to fall out of
    /// sync with the scripts. Put one of these on a GameObject in an otherwise empty scene, point it
    /// at the level/config/input assets, and press Play.
    /// </summary>
    public class LevelLoader : MonoBehaviour
    {
        [Tooltip("Legacy: assign a Level data asset to build geometry from it. Leave empty to " +
                 "use LevelBlockObjects already present in the scene (the new scene-first flow).")]
        public LevelData level;
        public PlayerConfig playerConfig;
        public InputActionAsset inputActions;
        [Tooltip("Layer solid geometry is placed on; must match the player's ground mask.")]
        public string groundLayerName = "Ground";
        public bool spawnPlayer = true;
        [Tooltip("Frame and follow the player with the main camera on launch.")]
        public bool configureCamera = true;
        [Tooltip("Spawn the on-screen debug HUD (controls + state readout).")]
        public bool spawnDebugHud = true;
        [Tooltip("Spawn the world map overlay (toggled with Select / M / Tab).")]
        public bool spawnMap = true;
        [Tooltip("Spawn the pause menu (Start / Escape) with its Controls submenu.")]
        public bool spawnPauseMenu = true;

        [Header("Scene-first mode (no LevelData asset)")]
        [Tooltip("Where the player starts when the level lives as scene GameObjects. Ignored " +
                 "when a LevelData asset is assigned above.")]
        public Vector2 sceneSpawn = new Vector2(0f, 2f);
        [Tooltip("Falling below this Y respawns the player. Scene-first mode only.")]
        public float sceneKillY = -80f;
        [Tooltip("Palette for the ground and background. Scene-first mode only; a LevelData asset brings its own.")]
        public BiomeId sceneBiome;

        /// <summary>The palette blocks placed straight into the open scene should use.</summary>
        public static BiomeId SceneBiome
        {
            get
            {
                var loader = FindAnyObjectByType<LevelLoader>();
                return loader != null ? loader.sceneBiome : BiomeId.Ironwood;
            }
        }

#if UNITY_EDITOR
        /// <summary>Repaint placed blocks when the biome is changed in the Inspector. Deferred, because
        /// Unity forbids setting sprites during OnValidate.</summary>
        void OnValidate()
        {
            if (Application.isPlaying) return;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null || Application.isPlaying) return;
                foreach (var b in FindObjectsByType<LevelBlockObject>(FindObjectsSortMode.None)) b.RebuildVisual();
                foreach (var g in FindObjectsByType<BlockGroup>(FindObjectsSortMode.None)) g.RebuildFromChildren();
            };
        }
#endif

        void Start()
        {
            int groundLayer = Mathf.Max(0, LayerMask.NameToLayer(groundLayerName));
            Vector2 spawn; float killY;

            if (level != null)
            {
                // Legacy data-driven flow — kept so old levels still boot.
                LevelBuilder.Build(level, transform, groundLayer);
                spawn = level.playerSpawn;
                killY = level.killY;
            }
            else
            {
                // Scene-first: LevelBlockObjects already in the scene self-configure via their
                // own ExecuteAlways + Start. Nothing to build here; the loader just spawns the
                // shared bits (backdrop, player, map, camera) alongside them.
                GroundMap.FromScene();
                spawn = sceneSpawn;
                killY = sceneKillY;
            }

            GlowrootStage.EnsureBackdrop(transform, level != null ? level.biome : sceneBiome);

            PlayerController player = null;
            if (spawnPlayer)
            {
                Arrow arrow = PlayerFactory.BuildArrowTemplate(transform);
                player = PlayerFactory.Build(playerConfig, inputActions, groundLayer,
                    arrow, spawn, transform, killY);

                AddPlayerHud(player);
                if (spawnDebugHud) AddDebugHud(player);
                if (spawnMap) AddMap(player);
            }

            // Pause menu is independent of the player — it needs to work even before the player is
            // built, but attaches after because it drives Time.timeScale that the player's freshly-
            // running physics shouldn't stomp on a paused frame during construction.
            if (spawnPauseMenu) AddPauseMenu();

            // Floating state-name labels above every live PlayerController. One instance covers
            // both Nix and Eko; the pause menu owns the on/off toggle (persisted to PlayerPrefs).
            AddStateLabels();

            // Eko exists as a second PlayerController now (see PlayerFactory), so the camera needs
            // to be told explicitly who to follow rather than finding "the" PlayerController.
            if (configureCamera) ConfigureCamera(player, spawn);
        }

        /// <summary>Attach the world-map overlay (Select / M / Tab), following the player.</summary>
        void AddMap(PlayerController player)
        {
            var mapGo = new GameObject("MapDisplay");
            mapGo.transform.SetParent(transform, false);
            var map = mapGo.AddComponent<NixAndEko.Environment.MapDisplay>();
            map.level = level;                       // null in scene-first mode; MapDisplay handles that
            map.sceneSpawn = sceneSpawn;
            map.sceneKillY = sceneKillY;
            map.player = player.transform;
            map.input = player.GetComponent<PlayerInputReader>();
            // Second dot for Eko, if the summoner built one under the level root.
            var eko = transform.Find("Eko");
            if (eko != null) map.secondary = eko;
        }

        void AddStateLabels()
        {
            var go = new GameObject("PlayerStateLabels");
            go.transform.SetParent(transform, false);
            go.AddComponent<NixAndEko.Util.PlayerStateLabel>();

            // Off-screen markers for Nix (during phantom mode) and every live arrow. Piggybacks
            // on the same singleton pattern as state labels — one instance handles everything.
            var indGo = new GameObject("OffscreenIndicators");
            indGo.transform.SetParent(transform, false);
            indGo.AddComponent<NixAndEko.Util.OffscreenTargetIndicator>();
        }

        /// <summary>Attach the pause menu overlay. Reads the Pause action directly off the shared
        /// InputActionAsset, so it fires while gameplay is muted (Nix's reader off during Eko
        /// possession) and while Time.timeScale is 0.</summary>
        void AddPauseMenu()
        {
            var go = new GameObject("PauseMenu");
            go.transform.SetParent(transform, false);
            var menu = go.AddComponent<NixAndEko.Environment.PauseMenu>();
            menu.inputActions = inputActions;
        }

        void AddDebugHud(PlayerController player)
        {
            var hudGo = new GameObject("DebugHUD");
            hudGo.transform.SetParent(transform, false);
            var hud = hudGo.AddComponent<DebugHud>();
            hud.player = player;
            hud.health = player.GetComponent<NixAndEko.Environment.Health>();
            hud.bow = player.GetComponentInChildren<Bow>();
        }

        /// <summary>Always-on top-left HUD: health bar + Eko-presence indicator. Unlike the
        /// debug HUD it isn't togglable — the health readout and the "is Eko with me?" tell
        /// are core UI, not a debug overlay.</summary>
        void AddPlayerHud(PlayerController player)
        {
            var hudGo = new GameObject("PlayerHUD");
            hudGo.transform.SetParent(transform, false);
            var hud = hudGo.AddComponent<PlayerHud>();
            hud.player = player;
            hud.health = player.GetComponent<NixAndEko.Environment.Health>();
            hud.summoner = player.GetComponent<NixAndEko.Combat.EkoSummoner>();
            hud.eko = hud.summoner != null ? hud.summoner.eko : null;
        }

        /// <summary>
        /// Frame the main camera at the native 640x360 resolution, following the archer.
        /// </summary>
        void ConfigureCamera(PlayerController player, Vector2 spawn)
        {
            var cam = Camera.main;
            if (cam == null) return;

            GlowrootStage.ConfigureCamera(cam);
            cam.transform.position = new Vector3(spawn.x, spawn.y + 3f, -10f);

            var follow = cam.GetComponent<CameraFollow>();
            if (follow == null) follow = cam.gameObject.AddComponent<CameraFollow>();
            // Eko is a second PlayerController sharing the scene now, so this has to be explicit —
            // CameraFollow's own "find any PlayerController" fallback can no longer tell them apart.
            if (player != null) follow.target = player.transform;
        }
    }
}
