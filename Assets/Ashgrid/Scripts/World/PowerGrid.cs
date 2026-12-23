using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Le courant de l'hôpital, par zones (« secours », « radiologie », « ascenseur »…).
    /// L'état est gardé dans les drapeaux de partie, donc sauvegardé :
    /// « courant+:zone » allumée, « courant-:zone » coupée, « reseau-coupe » tout éteint (la fin).
    /// </summary>
    public class PowerGrid : MonoBehaviour
    {
        public static PowerGrid Instance { get; private set; }

        [Serializable]
        public class Zone
        {
            public string id;
            public bool onAtStart = true;
        }

        public List<Zone> zones = new()
        {
            new Zone { id = "secours", onAtStart = true },
            new Zone { id = "cafeteria", onAtStart = true },
            new Zone { id = "radiologie", onAtStart = false },
            new Zone { id = "ascenseur", onAtStart = false },
            new Zone { id = "poste", onAtStart = true },
        };

        public const string GridDownFlag = "reseau-coupe";
        public event Action Changed;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            var gm = GameManager.Instance;
            if (gm) gm.Flags.Changed += (f, on) => { if (f == null || f.StartsWith("courant") || f == GridDownFlag) Changed?.Invoke(); };
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public static bool IsOn(string zone)
        {
            if (string.IsNullOrEmpty(zone)) return true;
            var gm = GameManager.Instance;
            var flags = gm ? gm.Flags : null;
            if (flags != null && flags.Has(GridDownFlag)) return false;
            if (flags != null && flags.Has("courant+:" + zone)) return true;
            if (flags != null && flags.Has("courant-:" + zone)) return false;
            if (Instance) foreach (var z in Instance.zones) if (z.id == zone) return z.onAtStart;
            return true;
        }

        public static void Set(string zone, bool on)
        {
            var gm = GameManager.Instance;
            if (!gm || string.IsNullOrEmpty(zone)) return;
            gm.Flags.Set("courant+:" + zone, on);
            gm.Flags.Set("courant-:" + zone, !on);
        }

        /// <summary>Le disjoncteur général : tout s'éteint.</summary>
        public static void GridDown() => GameManager.Instance?.Flags.Set(GridDownFlag);
    }
}
