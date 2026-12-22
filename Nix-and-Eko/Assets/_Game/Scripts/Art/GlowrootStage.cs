using NixAndEko.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NixAndEko.Art
{
    /// <summary>
    /// Puts any scene with a player in it on the kit's stage: a 640x360 native-resolution camera and
    /// a painted backdrop. Runs by itself on Play, so older baked scenes get the look too.
    /// </summary>
    public static class GlowrootStage
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void OnSceneLoaded()
        {
            if (Object.FindAnyObjectByType<PlayerController>() == null) return;   // the level loader does its own
            RetireOldBackdrop();
            GroundMap.FromScene();
            EnsureBackdrop(null);
            ConfigureCamera(Camera.main);
        }

        /// <summary>Scenes baked before the kit still hold the old tree silhouettes. Hide them, for
        /// this run only; rebuilding the level removes them for good.</summary>
        static void RetireOldBackdrop()
        {
            foreach (var s in Object.FindObjectsByType<Environment.Scenery>(FindObjectsSortMode.None))
                s.gameObject.SetActive(false);
            foreach (var root in Object.FindObjectsByType<Level.LevelRoot>(FindObjectsSortMode.None))
                foreach (Transform child in root.GetComponentsInChildren<Transform>())
                    if (child.name == "Backdrop") child.gameObject.SetActive(false);
        }

        public static void EnsureBackdrop(Transform parent, BiomeId biome = BiomeId.Ironwood)
        {
            if (Object.FindAnyObjectByType<ForestBackdrop>() != null) return;
            var go = new GameObject("Forest Backdrop");
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<ForestBackdrop>().biome = biome;
        }

        /// <summary>Render at 640x360 and scale up whole. 720p, 1080p, 1440p and 4K are exact
        /// multiples; other shapes get bars.</summary>
        public static void ConfigureCamera(Camera cam)
        {
            if (cam == null) return;
            cam.orthographic = true;
            cam.orthographicSize = Glowroot.ScreenH / 2f / Glowroot.PPU;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Glowroot.Void[1];

            var ppc = cam.GetComponent<PixelPerfectCamera>();
            if (ppc == null) ppc = cam.gameObject.AddComponent<PixelPerfectCamera>();
            ppc.assetsPPU = Glowroot.PPU;
            ppc.refResolutionX = Glowroot.ScreenW;
            ppc.refResolutionY = Glowroot.ScreenH;
            ppc.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
            ppc.cropFrame = PixelPerfectCamera.CropFrame.StretchFill;
        }
    }
}
