using System;
using System.Collections.Generic;

namespace Ashgrid
{
    /// <summary>
    /// État du monde sous forme de drapeaux texte, sauvegardés tels quels :
    /// « pris:… » (objet ramassé), « ouvert:… » (porte), « mort:… » (ennemi), « courant:… », « reseau-coupe ».
    /// </summary>
    [Serializable]
    public class GameFlags
    {
        readonly HashSet<string> set = new();
        public event Action<string, bool> Changed;

        public bool Has(string flag) => !string.IsNullOrEmpty(flag) && set.Contains(flag);

        public void Set(string flag, bool on = true)
        {
            if (string.IsNullOrEmpty(flag)) return;
            bool changed = on ? set.Add(flag) : set.Remove(flag);
            if (changed) Changed?.Invoke(flag, on);
        }

        public List<string> ToList() => new(set);

        public void Load(IEnumerable<string> flags)
        {
            set.Clear();
            if (flags != null) foreach (var f in flags) set.Add(f);
            Changed?.Invoke(null, true);
        }
    }
}
