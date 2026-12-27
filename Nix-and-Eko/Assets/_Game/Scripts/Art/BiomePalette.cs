using System.Collections.Generic;
using UnityEngine;
using static NixAndEko.Art.Glowroot;

namespace NixAndEko.Art
{
    /// <summary>Saved in levels and scenes by number, so only ever add to the end.</summary>
    public enum BiomeId { Ironwood, Glade, Emberroot, Tidehollow, Bloomrot }

    /// <summary>
    /// The colours one biome is painted from, by role. The painters (<see cref="ForestBackdrop"/>,
    /// <see cref="ForestTiles"/>, <see cref="LeafFall"/>) only ever ask for a role, so a new biome is a new entry here and no
    /// new drawing code: add a <see cref="BiomeId"/>, then a palette built from
    /// <see cref="Glowroot"/> ramps. All ramps run dark to light.
    /// </summary>
    public class BiomePalette
    {
        /// <summary>Sky bands, screen edge to light source. Any length.</summary>
        public Color32[] sky;
        /// <summary>Five steps. Falling leaves, ground cover, the mid and near crowns, and their lit edges.</summary>
        public Color32[] foliage;
        /// <summary>Solid ground. The first three steps, darkest deepest in; the fourth rims rock faces.</summary>
        public Color32[] earth;

        /// <summary>Tree silhouettes, each layer nearer the sky's colour the further off it is.</summary>
        public Color32 farTrunk, midTrunk, nearTrunk;
        public Color32 farCrown, farCrownLit;
        /// <summary>The 1 px lit edge on mid and near trunks.</summary>
        public Color32 rim;
        /// <summary>Three steps of glowing sap in bark, beams and roots, or null for none.</summary>
        public Color32[] veins;

        /// <summary>Dithered over the feet of the mid trees.</summary>
        public Color32 mist;
        /// <summary>Light falling through the canopy.</summary>
        public Color32 shaft;
        public Color32 vignette = Void[1], frame = Void[0];

        static readonly Dictionary<BiomeId, BiomePalette> All = new Dictionary<BiomeId, BiomePalette>
        {
            // Air stays cold; all the red lives in the trees, so red always means ironwood.
            [BiomeId.Ironwood] = new BiomePalette
            {
                sky = new[] { Void[2], Void[3], Mist[0], Mist[1], Mist[2], Mist[3] },
                foliage = Blood, earth = Soil,
                farTrunk = Stone[1], midTrunk = Stone[0], nearTrunk = Void[1],
                farCrown = Sand[0], farCrownLit = Soil[2],
                rim = Stone[2], veins = new[] { Blood[1], Blood[2], Blood[3] },
                mist = Stone[1], shaft = Mist[4],
            },
            [BiomeId.Glade] = new BiomePalette
            {
                sky = new[] { Void[2], Void[3], Mist[0], Mist[1], Mist[2], Mist[3] },
                foliage = Moss, earth = Soil,
                farTrunk = Mist[1], midTrunk = Mist[0], nearTrunk = Void[3],
                farCrown = Mist[1], farCrownLit = Mist[2],
                rim = Mist[2],
                mist = Mist[1], shaft = Mist[4],
            },
            [BiomeId.Emberroot] = new BiomePalette
            {
                sky = new[] { Void[2], Clay[0], Clay[1], Clay[2], Clay[3], Clay[4] },
                foliage = Clay, earth = Stone,
                farTrunk = Clay[1], midTrunk = Clay[0], nearTrunk = Soil[0],
                farCrown = Clay[1], farCrownLit = Clay[2],
                rim = Clay[2],
                mist = Clay[1], shaft = Ember[2],
            },
            [BiomeId.Tidehollow] = new BiomePalette
            {
                sky = new[] { Void[1], Void[2], Tide[0], Tide[1], Tide[2], Tide[3] },
                foliage = Tide, earth = Stone,
                farTrunk = Tide[1], midTrunk = Tide[0], nearTrunk = Void[2],
                farCrown = Tide[1], farCrownLit = Tide[2],
                rim = Tide[2],
                mist = Tide[1], shaft = Tide[4],
            },
            [BiomeId.Bloomrot] = new BiomePalette
            {
                sky = new[] { Void[2], Bloom[0], Bloom[1], Bloom[2], Bloom[3], Bloom[4] },
                foliage = Bloom, earth = Soil,
                farTrunk = Bloom[1], midTrunk = Bloom[0], nearTrunk = Void[2],
                farCrown = Bloom[1], farCrownLit = Bloom[2],
                rim = Bloom[2],
                mist = Bloom[1], shaft = Bloom[4],
            },
        };

        public static BiomePalette Get(BiomeId id) => All.TryGetValue(id, out var p) ? p : All[BiomeId.Ironwood];
    }
}
