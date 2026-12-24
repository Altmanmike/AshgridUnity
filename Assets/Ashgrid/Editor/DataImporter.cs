using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Crée ou met à jour les données du jeu (objets, recettes, documents, héros, ennemis, réglages)
    /// depuis Data/Source/ashgrid_data.json, exporté du prototype navigateur par outils/exporter_donnees.mjs.
    /// Les réglages déjà retouchés dans Unity sont écrasés : relancer seulement après un nouvel export.
    /// </summary>
    public static class DataImporter
    {
        const string Root = "Assets/Ashgrid/Data";
        const string Source = Root + "/Source/ashgrid_data.json";

#pragma warning disable 0649
        [Serializable] class JTuning { public float walk, run, aimWalk, noiseWalk, noiseRun, noiseShot, dmg, headMul, knife, focusTime, battery; public int mag, slots, startMag; }
        [Serializable] class JHero { public string id, name, title, e, il, desc; public float pitch; }
        [Serializable] class JItem { public string id, name, desc, glyph; public int stack; public bool key; }
        [Serializable] class JRecipe { public string a, b, result, message; }
        [Serializable] class JDoc { public string id, title, text; }
        [Serializable] class JEnemy { public string id; public float hp, speed, chase, sight, sightLit, dmg; }
        [Serializable] class JStore { public string id, name; public int cap; }
        [Serializable] class JStack { public string item; public int count; }
        [Serializable] class JStart { public JStack[] inventory, coffre; }
        [Serializable]
        class JData
        {
            public JTuning tuning; public JHero[] heroes; public JItem[] items; public JRecipe[] recipes, nearMisses;
            public JDoc[] documents; public JEnemy[] enemies; public JStore[] stores; public JStart start;
        }
#pragma warning restore 0649

        public class Result
        {
            public GameTuning tuning; public ItemDatabase items; public RecipeBook recipes; public FootstepBank steps;
            public HeroDefinition[] heroes; public Dictionary<string, EnemyArchetype> enemies = new();
            public Dictionary<string, DocumentDefinition> documents = new();
            public List<ItemStack> startInventory = new(), startCoffre = new();
            public List<GameManager.StorageSetup> storages = new();
            public HudArt hud;
        }

        [MenuItem("Ashgrid/Données/Importer depuis Ashgrid (JSON)")]
        public static void ImportMenu()
        {
            var r = Import();
            EditorUtility.DisplayDialog("Ashgrid", $"Données importées :\n{r.items.items.Count} objets, {r.recipes.recipes.Count} recettes, {r.documents.Count} documents.", "OK");
        }

        /// <summary>Pour le mode batch : Unity.exe -batchmode -executeMethod Ashgrid.EditorTools.DataImporter.ImportBatch</summary>
        public static void ImportBatch()
        {
            try { var r = Import(); Debug.Log($"[Données] {r.items.items.Count} objets, {r.recipes.recipes.Count} recettes, {r.recipes.nearMisses.Count} fausses pistes, {r.documents.Count} documents"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static Result Import()
        {
            var d = JsonUtility.FromJson<JData>(File.ReadAllText(Source));
            foreach (var sub in new[] { "Items", "Documents", "Heroes", "Enemies" }) Folder(Root, sub);
            var res = new Result();

            // réglages
            var t = Asset<GameTuning>(Root + "/Reglages.asset");
            t.walk = d.tuning.walk; t.run = d.tuning.run; t.aimWalk = d.tuning.aimWalk;
            t.noiseWalk = d.tuning.noiseWalk; t.noiseRun = d.tuning.noiseRun; t.noiseShot = d.tuning.noiseShot;
            t.magazine = d.tuning.mag; t.startMagazine = d.tuning.startMag; t.bulletDamage = d.tuning.dmg; t.headMultiplier = d.tuning.headMul;
            t.knifeDamage = d.tuning.knife; t.focusTime = d.tuning.focusTime; t.battery = d.tuning.battery; t.slots = Mathf.Max(12, d.tuning.slots);   // avec le fusil, 8 cases ne suffisent plus
            EditorUtility.SetDirty(t);
            res.tuning = t;

            // objets
            var db = Asset<ItemDatabase>(Root + "/Objets.asset");
            db.items.Clear();
            var byId = new Dictionary<string, ItemDefinition>();
            foreach (var ji in d.items)
            {
                var it = Asset<ItemDefinition>($"{Root}/Items/{ji.id}.asset");
                it.id = ji.id; it.displayName = ji.name; it.description = ji.desc; it.maxStack = Mathf.Max(1, ji.stack);
                it.isKey = ji.key; it.glyph = ji.glyph;
                it.icon = UiImporter.Icon(ji.id);
                switch (ji.id)
                {
                    case "heal": it.use = ItemUse.Heal; it.useAmount = 55f; break;
                    case "battery": it.use = ItemUse.Battery; it.useAmount = 0f; break;
                    case "ammo": it.use = ItemUse.Ammo; break;
                    case "pistol": it.use = ItemUse.Weapon; break;
                }
                EditorUtility.SetDirty(it);
                db.items.Add(it);
                byId[it.id] = it;
            }
            // arme de main propre à la version Unity (absente d'Ashgrid) : le pied-de-biche
            {
                var it = Asset<ItemDefinition>($"{Root}/Items/crowbar.asset");
                it.id = "crowbar"; it.displayName = "Pied-de-biche";
                it.description = "Soixante centimètres d'acier, recourbés au bout. Quand le chargeur est vide, c'est tout ce qui reste entre un Grillé et ta gorge. Trois coups au corps, deux à la tête.";
                it.maxStack = 1; it.isKey = false; it.glyph = "/";
                it.icon = UiImporter.Icon("crowbar");
                it.use = ItemUse.Weapon;
                it.pickupHint = "Clic gauche sans viser (ou V) pour frapper. Chaque coup fait reculer un Grillé ; à la tête, il ne se relève pas.";
                EditorUtility.SetDirty(it);
                db.items.Add(it);
                byId[it.id] = it;
            }
            // fusil à pompe et cartouches : trouvés à la clinique, avant le Brancardier
            void Gun(string id, string name, string desc, string glyph, int stack, ItemUse use, string hint)
            {
                var it = Asset<ItemDefinition>($"{Root}/Items/{id}.asset");
                it.id = id; it.displayName = name; it.description = desc; it.maxStack = stack; it.isKey = false; it.glyph = glyph;
                it.icon = UiImporter.Icon(id); it.use = use; it.pickupHint = hint;
                EditorUtility.SetDirty(it);
                db.items.Add(it);
                byId[id] = it;
            }
            Gun("shotgun", "Fusil à pompe", "Le fusil du gardien, canon raccourci. De près, il couche un Grillé d'un coup. De loin, il fait surtout du bruit.", "⌐", 1, ItemUse.Weapon,
                "1 et 2 (ou la molette) pour changer d'arme. Laissez-les approcher : à deux ou trois mètres, il ne pardonne pas.");
            Gun("shell", "Cartouches", "Calibre 12, chevrotine. Neuf plombs chacune.", "▮", 12, ItemUse.Ammo, null);
            ClinicData.Items(db, byId);
            SanatoriumData.Items(db, byId);
            EditorUtility.SetDirty(db);
            res.items = db;

            // combinaisons
            var book = Asset<RecipeBook>(Root + "/Combinaisons.asset");
            book.recipes.Clear(); book.nearMisses.Clear();
            foreach (var r in d.recipes)
                book.recipes.Add(new RecipeBook.Recipe { a = Get(byId, r.a), b = Get(byId, r.b), result = Get(byId, r.result), message = r.message });
            foreach (var n in d.nearMisses)
                book.nearMisses.Add(new RecipeBook.NearMiss { a = Get(byId, n.a), b = Get(byId, n.b), message = n.message });
            ClinicData.Recipes(book, byId);
            EditorUtility.SetDirty(book);
            res.recipes = book;

            // documents
            foreach (var jd in d.documents)
            {
                var doc = Asset<DocumentDefinition>($"{Root}/Documents/{jd.id}.asset");
                doc.id = jd.id; doc.title = jd.title; doc.text = jd.text;
                EditorUtility.SetDirty(doc);
                res.documents[jd.id] = doc;
            }

            ClinicData.Documents(res);
            SanatoriumData.Documents(res);

            // héros
            var heroes = new List<HeroDefinition>();
            foreach (var jh in d.heroes)
            {
                var h = Asset<HeroDefinition>($"{Root}/Heroes/{jh.id}.asset");
                h.id = jh.id; h.fullName = jh.name; h.title = jh.title; h.feminine = jh.e; h.pronoun = jh.il;
                h.voicePitch = jh.pitch; h.description = jh.desc;
                h.portrait = UiImporter.Portrait(jh.id);
                EditorUtility.SetDirty(h);
                heroes.Add(h);
            }
            res.heroes = heroes.ToArray();
            res.hud = UiImporter.Art();

            // ennemis
            var names = new Dictionary<string, string> { { "husk", "Grillé" }, { "skitter", "Rampeur" }, { "lineman", "The Lineman" } };
            foreach (var je in d.enemies)
            {
                var e = Asset<EnemyArchetype>($"{Root}/Enemies/{je.id}.asset");
                e.id = je.id; e.displayName = names.TryGetValue(je.id, out var nm) ? nm : je.id;
                e.hp = je.hp; e.speed = je.speed; e.chase = je.chase; e.sight = je.sight; e.sightLit = je.sightLit; e.damage = je.dmg;
                switch (je.id)
                {
                    // Le Grillé est lent, comme dans Ashgrid (1,45 m/s) : on le sème au pas (2,3 m/s).
                    // Il ne se rue jamais (lungeRange 0) ; son danger, c'est le nombre, le noir et ceux qui se relèvent.
                    case "husk":
                        e.riseChance = 0.5f; e.attackRange = 1.25f; e.staggerPoints = 2f; e.attackCooldown = 1.0f;
                        e.speed = 0.8f; e.chase = 1.4f; e.lunge = 1f; e.lungeRange = 0f; e.surge = 0.2f; e.screech = 0.75f;
                        break;
                    case "skitter":
                        e.sight = 0f; e.sightLit = 0f; e.hearing = 1.2f; e.attackRange = 3.2f; e.attackCooldown = 1.2f;
                        e.chase = Mathf.Max(e.chase, 5f); e.lunge = 1.25f; e.lungeRange = 3.5f; e.surge = 0.2f; e.screech = 0.35f;
                        break;
                    case "lineman":
                        e.attackRange = 2.2f; e.staggerPoints = 99f;
                        e.chase = 2.3f; e.lunge = 1.4f; e.lungeRange = 5f; e.surge = 0.15f; e.screech = 1.0f;
                        break;
                }
                EditorUtility.SetDirty(e);
                res.enemies[je.id] = e;
            }

            ClinicData.Enemies(res);
            SanatoriumData.Enemies(res);

            // sons de pas (clips à brancher à la main)
            res.steps = Asset<FootstepBank>(Root + "/SonsDePas.asset");

            // départ et rangements
            foreach (var s in d.start.inventory) if (byId.TryGetValue(s.item, out var i1)) res.startInventory.Add(new ItemStack(i1, s.count));
            foreach (var s in d.start.coffre) if (byId.TryGetValue(s.item, out var i2)) res.startCoffre.Add(new ItemStack(i2, s.count));
            foreach (var s in d.stores)
                res.storages.Add(new GameManager.StorageSetup
                {
                    id = s.id, displayName = s.name, capacity = s.cap,
                    contents = s.id == "coffre" ? new List<ItemStack>(res.startCoffre) : new List<ItemStack>(),
                });

            AssetDatabase.SaveAssets();
            return res;
        }

        static ItemDefinition Get(Dictionary<string, ItemDefinition> byId, string id)
        {
            if (byId.TryGetValue(id, out var it)) return it;
            Debug.LogWarning($"[Données] objet inconnu : {id}");
            return null;
        }

        internal static T Asset<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        public static void Folder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
