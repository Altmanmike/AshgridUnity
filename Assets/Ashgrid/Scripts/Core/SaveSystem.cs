using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ashgrid
{
    /// <summary>Sauvegarde en JSON dans le dossier de l'utilisateur (Application.persistentDataPath).</summary>
    public static class SaveSystem
    {
        [Serializable]
        public class SaveData
        {
            public int version = 1;
            public string scene;
            public string hero;
            public float playTime;
            public int saves;
            public Vector3 position;
            public float yaw;
            public float hp;
            public int magazine;
            /// <summary>Fusil à pompe : cartouches dans le tube (-1 : sauvegarde d'avant le fusil), et arme en main.</summary>
            public int shells = -1;
            public int gun;
            public float battery;
            public bool lampOn;
            public ItemContainer.Data inventory;
            public List<ItemContainer.Data> storages = new();
            public List<string> flags = new();
            public string date;
            /// <summary>Point d'arrivée (changement de niveau) : remplace la position.</summary>
            public string spawn;
        }

        public static bool Loading { get; private set; }
        /// <summary>Le niveau en cours de chargement, et par où l'on y arrive (vide : une sauvegarde).</summary>
        public static string Destination { get; private set; }
        public static string Arrival { get; private set; }
        public static int SaveCount { get; private set; }

        static string PathFor(int slot) => Path.Combine(Application.persistentDataPath, $"ashgrid_hopital_{slot}.json");

        public static bool Exists(int slot = 0) => File.Exists(PathFor(slot));

        public static SaveData Peek(int slot = 0)
        {
            try { return Exists(slot) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFor(slot))) : null; }
            catch (Exception e) { Debug.LogWarning($"[Sauvegarde] illisible : {e.Message}"); return null; }
        }

        public static bool Save(int slot = 0)
        {
            SaveCount++;
            var d = Capture();
            if (d == null) { SaveCount--; return false; }
            try
            {
                File.WriteAllText(PathFor(slot), JsonUtility.ToJson(d, true));
                return true;
            }
            catch (Exception e) { Debug.LogError($"[Sauvegarde] échec : {e.Message}"); return false; }
        }

        /// <summary>L'état complet de la partie, tel qu'il est maintenant.</summary>
        static SaveData Capture()
        {
            var gm = GameManager.Instance;
            var p = gm ? gm.Player : null;
            if (!gm || !p) return null;
            var d = new SaveData
            {
                scene = SceneManager.GetActiveScene().name,
                hero = gm.hero ? gm.hero.id : "",
                playTime = gm.PlayTime,
                saves = SaveCount,
                position = p.transform.position,
                yaw = p.transform.eulerAngles.y,
                hp = p.Health ? p.Health.Hp : 100f,
                magazine = p.Weapon ? p.Weapon.Magazine : 0,
                shells = p.Weapon ? p.Weapon.Shells : -1,
                gun = p.Weapon ? (int)p.Weapon.Current : 0,
                battery = p.Lamp ? p.Lamp.Battery : 0f,
                lampOn = p.Lamp && p.Lamp.IsOn,
                inventory = p.Inventory.Bag.ToData(),
                flags = gm.Flags.ToList(),
                date = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            };
            foreach (var c in gm.AllStorages()) d.storages.Add(c.ToData());
            return d;
        }

        // l'état à l'entrée du niveau : « Recommencer » y revient, avec l'inventaire apporté
        static SaveData checkpoint;

        /// <summary>Passe dans une autre scène en gardant tout : inventaire, vie, rangements, drapeaux.</summary>
        public static bool Travel(string scene, string spawn)
        {
            var d = Capture();
            if (d == null || !Application.CanStreamedLevelBeLoaded(scene)) return false;
            d.scene = scene;
            d.spawn = spawn;
            Begin(d);
            return true;
        }

        /// <summary>Recommence le niveau, à son entrée si on y est arrivé depuis un autre.</summary>
        public static void RestartScene()
        {
            var name = SceneManager.GetActiveScene().name;
            if (checkpoint != null && checkpoint.scene == name) Begin(checkpoint);
            else SceneManager.LoadScene(name);
        }

        /// <summary>Retour à l'écran titre : la première scène du jeu.</summary>
        public static void ToTitle()
        {
            checkpoint = null;
            SceneManager.LoadScene(0);
        }

        static void Begin(SaveData d)
        {
            checkpoint = d;
            Loading = true;
            pending = d;
            Destination = d.scene; Arrival = d.spawn;
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.LoadScene(string.IsNullOrEmpty(d.scene) ? SceneManager.GetActiveScene().name : d.scene);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { checkpoint = pending = null; Loading = false; SaveCount = 0; SceneManager.sceneLoaded -= OnLoaded; }

        /// <summary>Charge la scène de la sauvegarde puis remet tout en place.</summary>
        public static bool Load(int slot = 0)
        {
            var d = Peek(slot);
            if (d == null) return false;
            Begin(d);
            return true;
        }

        static SaveData pending;

        static void OnLoaded(Scene s, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnLoaded;
            // laisse un temps aux Awake/Start de la scène
            var runner = new GameObject("ChargementSauvegarde").AddComponent<ApplyNextFrame>();
            runner.data = pending;
            pending = null;
        }

        class ApplyNextFrame : MonoBehaviour
        {
            public SaveData data;
            void Start()
            {
                Apply(data);
                Loading = false;
                Destroy(gameObject);
            }
        }

        static void Apply(SaveData d)
        {
            var gm = GameManager.Instance;
            if (!gm || d == null) return;
            SaveCount = d.saves;
            gm.PlayTime = d.playTime;
            if (gm.heroes != null) foreach (var h in gm.heroes) if (h && h.id == d.hero) gm.hero = h;
            gm.Flags.Load(d.flags);
            foreach (var sd in d.storages) gm.Storage(sd.id)?.FromData(sd, gm.items);
            var p = gm.Player;
            if (!p) return;
            var at = d.position; float yaw = d.yaw;
            if (!string.IsNullOrEmpty(d.spawn))
                foreach (var s in UnityEngine.Object.FindObjectsByType<SpawnPoint>())
                    if (s.id == d.spawn) { at = s.transform.position; yaw = s.transform.eulerAngles.y; }
            p.Teleport(at, yaw);
            p.Inventory.Bag.FromData(d.inventory, gm.items);
            if (p.Health) p.Health.SetHp(d.hp);
            if (p.Weapon)
            {
                p.Weapon.Magazine = d.magazine;
                if (d.shells >= 0) p.Weapon.Shells = d.shells;
                p.Weapon.Restore(d.gun);
            }
            if (p.Lamp) p.Lamp.Restore(d.battery, d.lampOn);
        }
    }
}
