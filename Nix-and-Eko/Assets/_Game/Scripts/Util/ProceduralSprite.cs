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

        [Tooltip("World size of the block. Forest shapes are painted whole at this size; plain tiles repeat.")]
        public Vector2 tiledSize = Vector2.zero;

        SpriteRenderer _sr;
        Sprite _owned;

        void OnEnable() { Rebuild(); }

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

            Vector2 at = transform.position;
            Vector2 size = tiledSize.x > 0f && tiledSize.y > 0f ? tiledSize : Vector2.one;
            bool painted = true;
            Sprite sprite;
            switch (shape)
            {
                case Shape.Earth: sprite = IronwoodTiles.Earth(at, size); break;
                case Shape.GrassCap: sprite = IronwoodTiles.Litter(at, size.x); break;
                case Shape.Plank: sprite = IronwoodTiles.Turf(at, size); break;
                case Shape.Lift: sprite = IronwoodTiles.Lift(size, seed); break;
                case Shape.Runestone: sprite = IronwoodTiles.Gate(size, seed); break;
                case Shape.CrystalWall: sprite = IronwoodTiles.Crystal(size, seed); break;
                case Shape.Thorn: sprite = IronwoodTiles.Thorns(size, seed); break;
                case Shape.Shrine: sprite = IronwoodTiles.Shrine(size); break;
                case Shape.Portal: sprite = IronwoodTiles.Door(size, seed); break;
                case Shape.Target: sprite = IronwoodTiles.Switch(false); break;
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
