using NixAndEko.Art;
using UnityEngine;

namespace NixAndEko.Util
{
    /// <summary>
    /// What each colour means in play, drawn from the kit's ramps (<see cref="Glowroot"/>). The
    /// runtime builder and the editor tools both read these, so they stay consistent everywhere.
    /// Ember and spirit are light: only hazards and things the player can use may wear them.
    /// </summary>
    public static class Palette
    {
        // Base hues. Names are kept for existing callers; read them as "the kit's version of".
        public static readonly Color Black = Glowroot.Void[1];
        public static readonly Color DarkBlue = Glowroot.Void[3];
        public static readonly Color Brown = Glowroot.Soil[2];
        public static readonly Color DarkGrey = Glowroot.Stone[1];
        public static readonly Color LightGrey = Glowroot.Mist[3];
        public static readonly Color White = Glowroot.Sand[4];
        public static readonly Color Red = Glowroot.Ember[0];
        public static readonly Color Orange = Glowroot.Clay[4];
        public static readonly Color Yellow = Glowroot.Ember[1];
        public static readonly Color Green = Glowroot.Moss[4];
        public static readonly Color Blue = Glowroot.Spirit[0];
        public static readonly Color Lavender = Glowroot.Bloom[3];

        // Roles.
        public static readonly Color Ground = Brown;
        public static readonly Color GroundEdge = Glowroot.Soil[0];
        public static readonly Color OneWay = Glowroot.Blood[3];
        public static readonly Color Moving = Glowroot.Tide[3];
        public static readonly Color Hazard = Red;
        public static readonly Color Gate = Glowroot.Stone[3];
        public static readonly Color Breakable = Lavender;
        public static readonly Color Player = White;
        public static readonly Color Checkpoint = Glowroot.Spirit[1];
        public static readonly Color Switch = Yellow;
    }
}
