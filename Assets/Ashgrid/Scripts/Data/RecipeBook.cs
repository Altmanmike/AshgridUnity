using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>Les combinaisons (deux objets donnent un troisième) et les fausses pistes.</summary>
    [CreateAssetMenu(menuName = "Ashgrid/Livre des combinaisons", fileName = "Combinaisons")]
    public class RecipeBook : ScriptableObject
    {
        [Serializable]
        public class Recipe
        {
            public ItemDefinition a, b, result;
            [TextArea] public string message;
        }

        [Serializable]
        public class NearMiss
        {
            public ItemDefinition a, b;
            [TextArea] public string message;
        }

        public List<Recipe> recipes = new();
        [Tooltip("Paires qui ne vont pas ensemble, mais on comprend pourquoi.")]
        public List<NearMiss> nearMisses = new();
        public string defaultFailure = "Ça ne va pas ensemble.";

        static bool Pair(ItemDefinition x, ItemDefinition y, ItemDefinition a, ItemDefinition b) =>
            (x == a && y == b) || (x == b && y == a);

        public Recipe Find(ItemDefinition x, ItemDefinition y)
        {
            foreach (var r in recipes) if (Pair(x, y, r.a, r.b)) return r;
            return null;
        }

        public string FailureMessage(ItemDefinition x, ItemDefinition y)
        {
            foreach (var n in nearMisses) if (Pair(x, y, n.a, n.b)) return n.message;
            return defaultFailure;
        }
    }
}
