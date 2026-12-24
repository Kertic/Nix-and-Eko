using System.Collections.Generic;
using NixAndEko.Art;
using NixAndEko.Combat;
using NixAndEko.Environment;
using NixAndEko.Util;
using UnityEngine;

namespace NixAndEko.Level
{
    /// <summary>
    /// Turns a <see cref="LevelData"/> asset into live GameObjects, painted from
    /// the level's biome: dark earth under leaf litter, floating turf, ember-tipped thorns, brick
    /// gates and cracked crystal. Used by the level editor to preview edits and by
    /// <see cref="LevelLoader"/> at runtime, so what you author is exactly what you play.
    /// </summary>
    public static class LevelBuilder
    {
        public const string GeometryRootName = "Level Geometry";

        /// <summary>Palette of the level currently being built.</summary>
        static BiomeId _biome;

        /// <summary>Rebuild every block of <paramref name="data"/> under a fresh child of <paramref name="parent"/>.</summary>
        public static Transform Build(LevelData data, Transform parent, int groundLayer)
        {
            if (data == null) return null;
            _biome = data.biome;

            var rootGo = new GameObject(GeometryRootName);
            rootGo.transform.SetParent(parent, false);
            Transform root = rootGo.transform;

            // Every block is painted knowing which blocks are around it.
            GroundMap.Clear();
            foreach (var b in data.blocks)
            {
                var area = new Rect(b.position - b.size / 2, b.size);
                if (b.type == BlockType.Ground) GroundMap.Add(area);
                else if (b.type == BlockType.OneWay) GroundMap.AddTurf(area);
            }

            // Gates are created first so switches can wire themselves to them by link id.
            var gatesByLink = new Dictionary<int, List<Gate>>();
            foreach (var b in data.blocks)
            {
                if (b.type != BlockType.Gate) continue;
                Gate gate = CreateGate(b, root, groundLayer);
                if (!gatesByLink.TryGetValue(b.linkId, out var list))
                    gatesByLink[b.linkId] = list = new List<Gate>();
                list.Add(gate);
            }

            foreach (var b in data.blocks)
            {
                switch (b.type)
                {
                    case BlockType.Gate: break; // already built above
                    case BlockType.Ground: CreateGround(b, root, groundLayer); break;
                    case BlockType.OneWay: CreateOneWay(b, root, groundLayer); break;
                    case BlockType.MovingPlatform: CreateMoving(b, root, groundLayer); break;
                    case BlockType.Hazard: CreateHazard(b, root); break;
                    case BlockType.Checkpoint: CreateCheckpoint(b, root); break;
                    case BlockType.BreakableWall: CreateBreakable(b, root, groundLayer); break;
                    case BlockType.TargetSwitch:
                        gatesByLink.TryGetValue(b.linkId, out var linked);
                        CreateSwitch(b, root, linked);
                        break;
                    case BlockType.EnemyWalker: CreateEnemyWalker(b, root, groundLayer); break;
                    case BlockType.EnemySlammer: CreateEnemySlammer(b, root); break;
                    case BlockType.Sign: CreateSign(b, root); break;
                    case BlockType.Door: CreateDoor(b, root); break;
                }
            }

            return root;
        }

        // ---------------------------------------------------------------- block factories
        /// <summary>A tiled sprite + box collider sized to the block.</summary>
        public static GameObject CreateBlockObject(string name, Transform parent, Vector2 pos, Vector2 size,
                                                   ProceduralSprite.Shape shape, int layer,
                                                   int sortingOrder = 0, int seed = 7)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            if (layer > 0) go.layer = layer;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;

            var ps = go.AddComponent<ProceduralSprite>();
            ps.shape = shape;
            ps.biome = _biome;
            ps.seed = seed;
            ps.tiledSize = size;
            ps.Rebuild();

            var col = go.AddComponent<BoxCollider2D>();
            col.size = size;
            return go;
        }

        /// <summary>Fallen leaves along the top edge of solid ground.</summary>
        static void AddGrassCap(GameObject parent, Vector2 size, int seed)
        {
            var cap = new GameObject("GrassCap");
            cap.transform.SetParent(parent.transform, false);
            cap.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);

            var sr = cap.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 2;   // draws over the earth body

            var ps = cap.AddComponent<ProceduralSprite>();
            ps.shape = ProceduralSprite.Shape.GrassCap;
            ps.biome = _biome;
            ps.seed = seed;
            ps.tiledSize = new Vector2(size.x, 0.5f);
            ps.Rebuild();
        }

        static int SeedFor(LevelBlock b) => Mathf.Abs(
            Mathf.RoundToInt(b.position.x * 7.13f + b.position.y * 3.71f)) % 997;

        static void CreateGround(LevelBlock b, Transform parent, int layer)
        {
            int seed = SeedFor(b);
            var go = CreateBlockObject("Ground", parent, b.position, b.size,
                                       ProceduralSprite.Shape.Earth, layer, 0, seed);
            AddGrassCap(go, b.size, seed);
        }

        static void CreateOneWay(LevelBlock b, Transform parent, int layer)
        {
            var go = CreateBlockObject("OneWayPlatform", parent, b.position, b.size,
                                       ProceduralSprite.Shape.Plank, layer, 1, SeedFor(b));
            var col = go.GetComponent<BoxCollider2D>();
            col.usedByEffector = true;
            // No edge radius: it inflates the collider past the visible plank, so resting on top
            // would float above the sprite and the surface Y wouldn't match what's drawn. It was
            // there to stop edges snagging, which OneWayPassenger's feet-above-top rule now
            // prevents outright.
            col.edgeRadius = 0f;
            var eff = go.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 100f;    // arrows: only near-vertical contacts count as the surface
            eff.useSideFriction = false;
            eff.useSideBounce = false;
            go.AddComponent<OneWayPlatform>().dropSeconds = 0.35f;
        }

        static void CreateMoving(LevelBlock b, Transform parent, int layer)
        {
            var go = CreateBlockObject("MovingPlatform", parent, b.position, b.size,
                                       ProceduralSprite.Shape.Lift, layer, 1, SeedFor(b));
            go.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            var mp = go.AddComponent<MovingPlatform>();
            mp.localOffset = b.patrolOffset;
            mp.speed = b.speed;
        }

        static void CreateHazard(LevelBlock b, Transform parent)
        {
            var go = CreateBlockObject("Brambles", parent, b.position, b.size,
                                       ProceduralSprite.Shape.Thorn, 0, 3, SeedFor(b));
            go.GetComponent<BoxCollider2D>().isTrigger = true;
            go.AddComponent<Hazard>().damage = 1;
        }

        static void CreateCheckpoint(LevelBlock b, Transform parent)
        {
            var go = CreateBlockObject("Shrine", parent, b.position, b.size,
                                       ProceduralSprite.Shape.Shrine, 0, 3, SeedFor(b));
            go.GetComponent<BoxCollider2D>().isTrigger = true;
            go.AddComponent<Checkpoint>();
        }

        static void CreateBreakable(LevelBlock b, Transform parent, int layer)
        {
            var go = CreateBlockObject("CrystalWall", parent, b.position, b.size,
                                       ProceduralSprite.Shape.CrystalWall, layer, 1, SeedFor(b));
            var bw = go.AddComponent<BreakableWall>();
            bw.hitsToBreak = 1;
            bw.minCharge = b.minCharge;
        }

        static Gate CreateGate(LevelBlock b, Transform parent, int layer)
        {
            var go = CreateBlockObject("Gate (link " + b.linkId + ")", parent, b.position, b.size,
                                       ProceduralSprite.Shape.Runestone, layer, 1, SeedFor(b));
            var gate = go.AddComponent<Gate>();
            gate.openOffset = b.openOffset;
            return gate;
        }

        static void CreateSwitch(LevelBlock b, Transform parent, List<Gate> gates)
        {
            var go = new GameObject("TargetSwitch (link " + b.linkId + ")");
            go.transform.SetParent(parent, false);
            go.transform.position = b.position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 5;

            var ps = go.AddComponent<ProceduralSprite>();
            ps.shape = ProceduralSprite.Shape.Target;
            ps.Rebuild();

            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.5f;
            col.isTrigger = true;

            var sw = go.AddComponent<TargetSwitch>();
            sw.toggle = true;
            sw.targetRenderer = sr;
            sw.gates = gates != null ? gates.ToArray() : new Gate[0];
        }

        // ---------------------------------------------------------------- enemies
        /// <summary>
        /// Shared enemy rig: a kinematic root with a trigger collider (never shoves the player) plus
        /// <see cref="EnemyHealth"/>, a flipping sprite child with a <see cref="HitFlash"/>, and a
        /// hidden-until-damaged <see cref="EnemyHealthBar"/>. Returns (root, sprite renderer).
        /// </summary>
        static (GameObject root, SpriteRenderer sprite) CreateEnemyBase(
            LevelBlock b, Transform parent, string name, Sprite first, Vector2 colSize, int maxHp)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = b.position;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.freezeRotation = true;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = colSize;
            col.isTrigger = true;

            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(go.transform, false);
            var sr = spriteGo.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 8;
            sr.sprite = first;
            spriteGo.AddComponent<HitFlash>().target = sr;

            var health = go.AddComponent<EnemyHealth>();
            health.maxHealth = maxHp;
            health.sprite = sr;

            var barGo = new GameObject("HealthBar");
            barGo.transform.SetParent(go.transform, false);
            health.bar = barGo.AddComponent<EnemyHealthBar>();

            return (go, sr);
        }

        /// <summary>Trigger portal that teleports the player to the block's <see cref="LevelBlock.target"/>.
        /// Drawn as a spirit-lit archway so it reads as a door, distinct from the earthy gates
        /// switches drop. Trigger collider matches the block's bounds so any part of Nix that
        /// crosses the archway fires the teleport.</summary>
        static void CreateDoor(LevelBlock b, Transform parent)
        {
            var go = new GameObject("Door");
            go.transform.SetParent(parent, false);
            go.transform.position = b.position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 4;

            var ps = go.AddComponent<ProceduralSprite>();
            ps.shape = ProceduralSprite.Shape.Portal;
            ps.tiledSize = b.size;
            ps.Rebuild();

            var col = go.AddComponent<BoxCollider2D>();
            col.size = b.size;
            col.isTrigger = true;

            var door = go.AddComponent<Door>();
            door.target = b.target;
        }

        /// <summary>Invisible marker whose only job is to host a <see cref="NixAndEko.Util.RoomSign"/>
        /// that draws the block's <see cref="LevelBlock.note"/> as floating world-space text. No
        /// collider, no sprite — the label alone is the payload.</summary>
        static void CreateSign(LevelBlock b, Transform parent)
        {
            var go = new GameObject("Sign");
            go.transform.SetParent(parent, false);
            go.transform.position = b.position;
            var sign = go.AddComponent<NixAndEko.Util.RoomSign>();
            sign.text = b.note;
        }

        static void CreateEnemyWalker(LevelBlock b, Transform parent, int groundLayer)
        {
            var (go, sr) = CreateEnemyBase(b, parent, "EnemyWalker",
                                           EnemySprites.WalkerFrames[0], new Vector2(0.8f, 0.95f), 3);
            var walker = go.AddComponent<EnemyWalker>();
            walker.sprite = sr;
            walker.groundMask = 1 << groundLayer;
        }

        static void CreateEnemySlammer(LevelBlock b, Transform parent)
        {
            var (go, sr) = CreateEnemyBase(b, parent, "EnemySlammer",
                                           EnemySprites.SlammerIdle, new Vector2(0.9f, 0.85f), 4);
            var slammer = go.AddComponent<EnemySlammer>();
            slammer.sprite = sr;
        }
    }
}
