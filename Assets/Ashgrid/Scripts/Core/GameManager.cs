using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Le cœur d'une partie : réglages, objets, drapeaux du monde, rangements, messages.
    /// Un seul par scène ; les autres scripts le trouvent par GameManager.Instance.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Données")]
        public GameTuning tuning;
        public ItemDatabase items;
        public RecipeBook recipes;
        public HeroDefinition hero;
        public HeroDefinition[] heroes;
        [Tooltip("Tous les documents du jeu, pour le journal.")]
        public DocumentDefinition[] documents;

        [Header("Départ")]
        public List<ItemStack> startInventory = new();
        public List<StorageSetup> storages = new()
        {
            new StorageSetup { id = "malle", displayName = "MALLE", capacity = 8 },
            new StorageSetup { id = "coffre", displayName = "COFFRE DE LA BANALISÉE", capacity = 24 },
        };

        [Serializable]
        public class StorageSetup
        {
            public string id;
            public string displayName;
            public int capacity = 8;
            public List<ItemStack> contents = new();
        }

        public GameFlags Flags { get; } = new();
        public Player Player { get; private set; }
        public float PlayTime { get; set; }
        readonly Dictionary<string, ItemContainer> containers = new();

        /// <summary>Un message en bas de l'écran (texte, durée).</summary>
        public event Action<string, float> Message;
        /// <summary>Un document s'ouvre à la lecture.</summary>
        public event Action<DocumentDefinition> DocumentOpened;
        /// <summary>Un rangement s'ouvre (malle, coffre).</summary>
        public event Action<ItemContainer> StorageOpened;

        /// <summary>Un clavier à code s'ouvre.</summary>
        public event Action<KeypadLock> KeypadOpened;
        /// <summary>Le tableau du monte-charge s'ouvre.</summary>
        public event Action<Lift> LiftOpened;
        /// <summary>Le niveau est terminé (titre, texte).</summary>
        public event Action<string, string> LevelEnded;

        /// <summary>Un écran (inventaire, document, rangement) met le jeu en pause.</summary>
        public bool UiOpen { get; set; }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            foreach (var s in storages)
            {
                var c = new ItemContainer(s.id, s.displayName, s.capacity);
                foreach (var st in s.contents) c.Add(st.item, st.count);
                containers[s.id] = c;
            }
            if (!GetComponent<LocalizedWorld>()) gameObject.AddComponent<LocalizedWorld>();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update() { if (!UiOpen) PlayTime += Time.deltaTime; }

        public void RegisterPlayer(Player p)
        {
            Player = p;
            var inv = p.Inventory;
            if (inv && !SaveSystem.Loading) foreach (var st in startInventory) inv.Add(st.item, st.count);
        }

        public ItemContainer Storage(string id) => containers.TryGetValue(id, out var c) ? c : null;
        public IEnumerable<ItemContainer> AllStorages() => containers.Values;

        public string Format(string text) => hero ? hero.Format(Loc.T(text)) : Loc.T(text);

        /// <summary>Les documents déjà lus, d'un niveau à l'autre, dans l'ordre du jeu.</summary>
        public List<DocumentDefinition> ReadDocuments()
        {
            var list = new List<DocumentDefinition>();
            void Try(DocumentDefinition d) { if (d && Flags.Has("lu:" + d.id) && !list.Contains(d)) list.Add(d); }
            if (documents != null) foreach (var d in documents) Try(d);
            foreach (var n in FindObjectsByType<DocumentNote>(FindObjectsInactive.Include)) Try(n.document);
            return list;
        }

        public void Say(string text, float seconds = 2.5f)
        {
            if (!string.IsNullOrEmpty(text)) Message?.Invoke(Format(text), seconds);
        }

        public void OpenDocument(DocumentDefinition doc) { if (doc) DocumentOpened?.Invoke(doc); }
        public void OpenKeypad(KeypadLock k) { if (k) KeypadOpened?.Invoke(k); }
        public void OpenLift(Lift l) { if (l) LiftOpened?.Invoke(l); }
        public void EndLevel(string title, string text) => LevelEnded?.Invoke(Format(title), Format(text));
        /// <summary>La carte du niveau s'ouvre.</summary>
        public event Action MapOpened;
        public void OpenMap() => MapOpened?.Invoke();
        public void OpenStorage(string id) { var c = Storage(id); if (c != null) StorageOpened?.Invoke(c); }
    }
}
