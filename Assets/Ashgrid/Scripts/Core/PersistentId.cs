using UnityEngine;

namespace Ashgrid
{
    /// <summary>Identifiant stable d'un objet de scène pour la sauvegarde : scène + position de départ.</summary>
    public static class PersistentId
    {
        public static string For(Component c, string prefix, string overrideId = null)
        {
            if (!string.IsNullOrEmpty(overrideId)) return prefix + overrideId;
            var p = c.transform.position;
            return $"{prefix}{c.gameObject.scene.name}:{c.name}:{Mathf.RoundToInt(p.x * 10)}:{Mathf.RoundToInt(p.y * 10)}:{Mathf.RoundToInt(p.z * 10)}";
        }
    }
}
