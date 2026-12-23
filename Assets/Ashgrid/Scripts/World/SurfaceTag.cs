using UnityEngine;

namespace Ashgrid
{
    public enum SurfaceType { Linoleum, Tile, Concrete, Metal, Water, Carpet, Wood, Glass }

    /// <summary>
    /// La matière d'un sol, pour le bruit des pas. Sur un collider normal : le sol.
    /// Sur un collider « trigger » (flaque, eau d'un sprinkler) : il l'emporte sur le sol dessous.
    /// </summary>
    public class SurfaceTag : MonoBehaviour
    {
        public SurfaceType surface = SurfaceType.Linoleum;
    }
}
