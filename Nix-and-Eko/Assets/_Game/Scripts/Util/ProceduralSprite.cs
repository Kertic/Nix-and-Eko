using NixAndEko.Art;
using UnityEngine;

namespace NixAndEko.Util
{
    /// <summary>
    /// Attaches to a SpriteRenderer and builds a placeholder sprite from parameters, so levels
    /// can be blocked out with crisp retro visuals without importing any art. Regenerates in the
    /// editor (ExecuteAlways) and at runtime, so nothing has to be saved as an asset.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public class ProceduralSprite : MonoBehaviour
    {
        public enum Shape { Tile, Target, Arrow, Circle, Earth, GrassCap, Plank, Runestone, CrystalWall, Thorn, Shrine, Portal, Lift }

        public Shape shape = Shape.Tile;
        public Color primary = new Color(0.35f, 0.55f, 0.85f);
        public Color secondary = new Color(0.15f, 0.25f, 0.45f);
        public int pixelsX = 16;
        public int pixelsY = 16;

        [Range(0.05f, 1f)]
        [Tooltip("Stroke width of the Circle shape, as a fraction of its radius.")]
        public float circleThickness = 0.22f;

        [Tooltip("Varies the dithering of generated tiles.")]
        public int seed = 7;

        [Tooltip("Palette that terrain shapes are painted from.")]
        public BiomeId biome;

        [Tooltip("World size of the block. Forest shapes are painted whole at this size; plain tiles repeat.")]
        public Vector2 tiledSize = Vector2.zero;

        SpriteRenderer _sr;
        Sprite _owned;
        int _context;      // fingerprint of the surroundings this was painted from

        /// <summary>World area covered.</summary>
        public Rect Footprint => new Rect((Vector2)transform.position - tiledSize / 2, tiledSize);
        public bool IsShown => _sr != null && _sr.enabled;
        /// <summary>True for shapes whose look depends on the blocks around them.</summary>
        bool IsTerrain => shape == Shape.Earth || shape == Shape.GrassCap || shape == Shape.Plank;

        void OnEnable() { Rebuild(); }

        /// <summary>Repaint if the terrain around this has changed since it was painted.</summary>
        public void RefreshContext()
        {
            if (IsTerrain && GroundMap.Context(Footprint) != _context) Rebuild();
        }

#if UNITY_EDITOR
        (Shape shape, Rect area, bool shown) _seen;

        void Update() { if (!Application.isPlaying) Notice(); }
        void OnDisable() { if (IsTerrain) GroundMap.Touch(); }

        /// <summary>Tell neighbours when this block appears, moves, resizes or changes type.</summary>
        void Notice()
        {
            var now = (shape, Footprint, IsShown);
            if (now.Equals(_seen)) return;
            bool was = _seen.shape == Shape.Earth || _seen.shape == Shape.Plank;
            _seen = now;
            if (was || IsTerrain) GroundMap.Touch();
        }
#endif

        // Rebuild sets SpriteRenderer.sprite, which internally does a SendMessage — Unity
        // forbids that while still inside OnValidate, so defer to after it returns.
        void OnValidate()
        {
#if UNITY_EDITOR
            if (!isActiveAndEnabled) return;
            UnityEditor.EditorApplication.delayCall += DelayedRebuild;
#else
            if (isActiveAndEnabled) Rebuild();
#endif
        }

#if UNITY_EDITOR
        void DelayedRebuild()
        {
            UnityEditor.EditorApplication.delayCall -= DelayedRebuild;
            if (this == null) return;   // destroyed/unloaded before the callback fired
            Rebuild();
        }
#endif

        public void Rebuild()
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) return;

            _context = IsTerrain ? GroundMap.Context(Footprint) : 0;
            Vector2 at = transform.position;
            Vector2 size = tiledSize.x > 0f && tiledSize.y > 0f ? tiledSize : Vector2.one;
            bool painted = true;
            BiomePalette palette = BiomePalette.Get(biome);
            Sprite sprite;
            switch (shape)
            {
                case Shape.Earth: sprite = ForestTiles.Earth(palette, at, size); break;
                case Shape.GrassCap: sprite = ForestTiles.Litter(palette, at, size.x); break;
                case Shape.Plank: sprite = ForestTiles.Turf(palette, at, size); break;
                case Shape.Lift: sprite = ForestTiles.Lift(palette, size, seed); break;
                case Shape.Runestone: sprite = ForestTiles.Gate(size, seed); break;
                case Shape.CrystalWall: sprite = ForestTiles.Crystal(size, seed); break;
                case Shape.Thorn: sprite = ForestTiles.Thorns(size, seed); break;
                case Shape.Shrine: sprite = ForestTiles.Shrine(size); break;
                case Shape.Portal: sprite = ForestTiles.Door(size, seed); break;
                case Shape.Target: sprite = ForestTiles.Switch(false); break;
                default:
                    painted = false;
                    sprite = shape == Shape.Circle ? SpriteFactory.Circle(primary, Mathf.Max(4, pixelsX), circleThickness)
                           : shape == Shape.Arrow ? SpriteFactory.Arrow(primary, secondary, Mathf.Max(6, pixelsX), Mathf.Max(3, pixelsY))
                           : SpriteFactory.SolidRect(primary, Mathf.Max(2, pixelsX), Mathf.Max(2, pixelsY), secondary);
                    break;
            }

            // Leaving Tiled mode makes Unity bake the old tiled size into the transform's scale (and
            // so into the collider), which would distort levels saved before blocks were painted whole.
            if (_sr.drawMode != SpriteDrawMode.Simple)
            {
                Vector3 scale = transform.localScale;
                _sr.drawMode = SpriteDrawMode.Simple;
                transform.localScale = scale;
            }
            // Repainted from these settings on every load, so never write the pixels into the scene file.
            sprite.hideFlags = sprite.texture.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            _sr.sprite = sprite;
            Release();
            _owned = shape == Shape.Target ? null : sprite;   // switch faces are shared

            if (!painted && shape == Shape.Tile && tiledSize.x > 0f && tiledSize.y > 0f)
            {
                _sr.drawMode = SpriteDrawMode.Tiled;
                _sr.size = tiledSize;
            }
#if UNITY_EDITOR
            if (!Application.isPlaying) Notice();
#endif
        }

        void OnDestroy() => Release();

        /// <summary>Drop the previously generated art so rebuilds don't pile up leaks.</summary>
        void Release()
        {
            if (_owned == null) return;
            if (Application.isPlaying) { Destroy(_owned.texture); Destroy(_owned); }
            else { DestroyImmediate(_owned.texture); DestroyImmediate(_owned); }
            _owned = null;
        }
    }
}
