using System.Collections.Generic;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>Tous les objets, retrouvés par identifiant (sauvegardes).</summary>
    [CreateAssetMenu(menuName = "Ashgrid/Base des objets", fileName = "Objets")]
    public class ItemDatabase : ScriptableObject
    {
        public List<ItemDefinition> items = new();
        Dictionary<string, ItemDefinition> byId;

        public ItemDefinition Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (byId == null || byId.Count != items.Count)
            {
                byId = new Dictionary<string, ItemDefinition>();
                foreach (var it in items) if (it) byId[it.id] = it;
            }
            return byId.TryGetValue(id, out var d) ? d : null;
        }

        void OnValidate() => byId = null;
    }
}
