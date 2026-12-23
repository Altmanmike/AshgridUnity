using System;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>Les sons de pas par surface, et combien chaque surface porte le bruit.</summary>
    [CreateAssetMenu(menuName = "Ashgrid/Sons de pas", fileName = "SonsDePas")]
    public class FootstepBank : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public SurfaceType surface;
            public AudioClip[] clips;
            [Tooltip("Multiplie le rayon du bruit (eau 1,5 : les flaques trahissent).")]
            public float noise = 1f;
            public float volume = 0.7f;
        }

        public Entry[] entries =
        {
            new() { surface = SurfaceType.Linoleum, noise = 1f },
            new() { surface = SurfaceType.Tile, noise = 1.15f },
            new() { surface = SurfaceType.Concrete, noise = 1f },
            new() { surface = SurfaceType.Metal, noise = 1.4f },
            new() { surface = SurfaceType.Water, noise = 1.5f },
            new() { surface = SurfaceType.Carpet, noise = 0.6f },
            new() { surface = SurfaceType.Wood, noise = 1.1f },
            new() { surface = SurfaceType.Glass, noise = 1.6f },
        };

        public Entry Get(SurfaceType s)
        {
            foreach (var e in entries) if (e.surface == s) return e;
            return entries.Length > 0 ? entries[0] : null;
        }
    }
}
