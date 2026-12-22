using NixAndEko.Art;
using UnityEngine;

namespace NixAndEko.Combat
{
    /// <summary>
    /// The bow-blade smear: one full shape on the active hit, one thin trailing arc, then gone.
    /// Left in the world where she struck rather than dragged along with her.
    /// </summary>
    public static class MeleeSmear
    {
        /// <param name="hitIndex">0 = swing, 1 = thrust, 2 = overhead.</param>
        /// <param name="range">The strike's reach, so what is drawn matches what is hit.</param>
        /// <param name="activeTime">Length of the active window; the two frames share it.</param>
        public static void Play(Vector3 origin, int facing, int hitIndex, float range, float activeTime)
        {
            float step = Mathf.Max(.045f, activeTime / 2);
            SpriteBurst.Play(origin, facing, 21, i => EffectArt.Smear(hitIndex, i, range), new[] { step, step * 2.2f });
        }
    }
}
