using UnityEngine;

namespace Ashgrid
{
    /// <summary>Règle un paramètre d'Animator seulement s'il existe (les modèles n'ont pas tous les mêmes).</summary>
    public static class AnimatorParams
    {
        public static bool Has(this Animator a, int id)
        {
            if (!a || !a.runtimeAnimatorController) return false;
            foreach (var p in a.parameters) if (p.nameHash == id) return true;
            return false;
        }

        public static void TrySetFloat(this Animator a, int id, float v, float damp, float dt) { if (a.Has(id)) a.SetFloat(id, v, damp, dt); }
        public static void TrySetBool(this Animator a, int id, bool v) { if (a.Has(id)) a.SetBool(id, v); }
        public static void TrySetTrigger(this Animator a, int id) { if (a.Has(id)) a.SetTrigger(id); }
    }
}
