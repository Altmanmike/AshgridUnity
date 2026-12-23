using System;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>Un bruit dans le monde (pas, tir, porte). Les ennemis l'écoutent.</summary>
    public static class Noise
    {
        public static event Action<Vector3, float, GameObject> Emitted;

        /// <param name="radius">rayon (m) où on l'entend, avant que les murs l'étouffent</param>
        public static void Emit(Vector3 position, float radius, GameObject source = null)
        {
            if (radius > 0f) Emitted?.Invoke(position, radius, source);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Emitted = null;
    }
}
