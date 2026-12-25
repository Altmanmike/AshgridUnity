using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Données propres à la clinique Corvane (niveau 2), ajoutées à celles d'Ashgrid par <see cref="DataImporter"/> :
    /// objets, combinaisons, documents et les trois boss.
    /// </summary>
    public static class ClinicData
    {
        const string Root = "Assets/Ashgrid/Data";
        /// <summary>Chambre du premier branché (4), puis l'heure de sa mort (3 h 17).</summary>
        public const string LockerCode = "4317";
        public static readonly string[] BreakerOrder = { "air", "eau", "gaz", "lumiere" };

        public static void Items(ItemDatabase db, Dictionary<string, ItemDefinition> byId)
        {
            void Add(string id, string name, string desc, string glyph, bool key = true, int stack = 1, ItemUse use = ItemUse.None, float amount = 0f, string hint = null)
            {
                var it = DataImporter.Asset<ItemDefinition>($"{Root}/Items/{id}.asset");
                it.id = id; it.displayName = name; it.description = desc; it.glyph = glyph;
                it.isKey = key; it.maxStack = stack; it.use = use; it.useAmount = amount; it.pickupHint = hint;
                it.icon = UiImporter.Icon(id);
                EditorUtility.SetDirty(it);
                db.items.Add(it);
                byId[id] = it;
            }

            Add("cons_key", "Clé des consultations", "Une clé de porte en laiton, au ruban bleu. Étiquette : « Aile ouest ».", "⚷");
            Add("valve_wheel", "Volant de vanne", "Un volant rouge en fonte. Le trou carré du centre attend un axe.", "✲");
            Add("valve_stem", "Axe carré", "Un axe d'acier à section carrée, encore gras.", "⊸");
            Add("valve", "Volant monté", "Le volant tient sur son axe. De quoi tourner une vanne grippée.", "✲");
            Add("tech_key", "Clé du local technique", "Une clé à panneton, trouvée dans la morgue. Étiquette Corvane.", "⚷");
            Add("core_ash", "Noyau de Cendre", "Une ampoule Corvane, trop chaude. Des braises y couvent sans jamais s'éteindre.", "⬢",
                hint: "Trois socles attendent dans le hall de la clinique.");
            Add("core_storm", "Noyau de Foudre", "Une ampoule Corvane. Un éclair y cherche la sortie, encore et encore.", "⬢");
            Add("core_silence", "Noyau du Silence", "Une ampoule Corvane pleine d'un liquide noir, hérissé de pointes. Près d'elle, on n'entend plus rien.", "⬢");
            Add("bandage", "Bande de gaze", "Une bande propre. Seule, elle ne fait que cacher la plaie.", "▤", false, 3);
            Add("alcohol", "Alcool à 90°", "Un petit flacon. Ça va piquer.", "▯", false, 3);
            Add("dressing", "Pansement désinfecté", "Gaze imbibée d'alcool. Rend un peu de vie.", "✚", false, 3, ItemUse.Heal, 35f);
        }

        public static void Recipes(RecipeBook book, Dictionary<string, ItemDefinition> byId)
        {
            void Mix(string a, string b, string result, string message) =>
                book.recipes.Add(new RecipeBook.Recipe { a = byId[a], b = byId[b], result = byId[result], message = message });
            void Miss(string a, string b, string message) =>
                book.nearMisses.Add(new RecipeBook.NearMiss { a = byId[a], b = byId[b], message = message });

            Mix("valve_wheel", "valve_stem", "valve", "L'axe entre dans le carré du volant. Ça ne bouge plus.");
            Mix("bandage", "alcohol", "dressing", "La gaze boit l'alcool. Un vrai pansement.");
            Miss("valve_wheel", "crank_rod", "La tige est ronde, le trou du volant est carré.");
            Miss("core_ash", "core_storm", "Un arc saute entre les deux ampoules. Chacune veut son socle.");
        }

        public static void Documents(DataImporter.Result res)
        {
            void Doc(string id, string title, string text)
            {
                var d = DataImporter.Asset<DocumentDefinition>($"{Root}/Documents/{id}.asset");
                d.id = id; d.title = title; d.text = text;
                EditorUtility.SetDirty(d);
                res.documents[id] = d;
            }

            Doc("clinique_accueil", "Consigne de l'accueil",
                "CLINIQUE CORVANE — PATIENTS PRIVÉS\n\nL'aile des consultations reste fermée à clé jusqu'à nouvel ordre. " +
                "Le brancardier de nuit y est entré et n'en est pas ressorti.\n\nLa clé est rangée à la pharmacie, avec les boîtes. " +
                "Que personne n'y aille seul.");
            Doc("clinique_noyaux", "Plaque des trois socles",
                "LA FOUDRE. LA CENDRE. LE SILENCE.\n\nCe qui frappe, ce qui reste, ce qui vient après. Le Dr Lask a confié un noyau à chacun de ses " +
                "trois premiers réussis.\n\nLa porte ne s'ouvre que si le circuit est fermé.");
            Doc("clinique_vestiaire", "Mot du chef de bloc",
                "Pour ceux qui oublient encore le code du vestiaire :\n\nle numéro de chambre du PREMIER patient branché, puis l'heure de sa mort. " +
                "Quatre chiffres.\n\nLe dossier est aux consultations. Son heure, il faut la demander à la morgue.\n\nC'est de mauvais goût ? " +
                "C'est pour que vous vous en souveniez.");
            Doc("clinique_dossiers", "Dossiers des branchés",
                "Harlan Pike — chambre 2 — branché le 19 mars\nElias Worth — chambre 4 — branché le 3 mars\n" +
                "Odile Marsh — chambre 6 — branchée le 11 mars\nTom Reyes — chambre 1 — branché le 27 mars\n\nTous volontaires. Tous signés.");
            Doc("clinique_morgue", "Registre de la morgue",
                "MARSH O. — décès 2 h 40\nWORTH E. — décès 3 h 17\nPIKE H. — décès 4 h 05\nREYES T. — décès 1 h 52\n\n" +
                "Note : les tiroirs 1, 2 et 4 ont été retrouvés ouverts. De l'intérieur.\n\nElle n'y voit plus. Elle entend tout. Marchez.");
            Doc("clinique_vanne", "Fiche d'entretien",
                "Hydrothérapie — vanne de vidange.\n\nLe volant a encore été démonté. Je l'ai vu traîner dans la salle d'attente des consultations ; " +
                "l'axe, lui, est resté dans la salle d'examen du fond.\n\nTant qu'on ne vidange pas, la morgue est sous l'eau et la porte ne bougera pas.");
            Doc("clinique_bloc", "Mise en route du bloc",
                "Quatre disjoncteurs, au local technique. Un seul ordre. Rappel pour les nouveaux :\n\n" +
                "On respire avant de boire.\nOn n'endort personne sans eau.\nOn n'éclaire que ceux qui dorment.\n\n" +
                "Au moindre faux pas, tout saute, et le bras avec.");
            Doc("clinique_chirurgien", "Carnet de l'anesthésiste",
                "Le Dr Vane opère encore. Personne ne lui a dit que ses patients étaient morts.\n\nIl s'est relié à deux relais, dans les coins du bloc. " +
                "Tant qu'un seul tient, rien ne l'entame. Il faut couper les deux, et vite : ils se réarment.\n\nSi vous lisez ceci : ne restez pas " +
                "devant lui. Tournez.");
            Doc("clinique_lask", "Dernière page du Dr Lask",
                "Mira n'est plus ici. Je l'ai fait descendre au sous-sol, près du poste, là où le Réseau est le plus calme.\n\n" +
                "Je croyais la protéger du bruit. Je l'ai rapprochée de lui.\n\nCelui qui a réuni les trois noyaux peut prendre le monte-charge. " +
                "Dites-lui que son père…\n\n(La suite est illisible.)");
        }

        public static void Enemies(DataImporter.Result res)
        {
            EnemyArchetype Boss(string id, string name)
            {
                var e = DataImporter.Asset<EnemyArchetype>($"{Root}/Enemies/{id}.asset");
                e.id = id; e.displayName = name; e.heavy = true; e.riseChance = 0f;
                EditorUtility.SetDirty(e);
                res.enemies[id] = e;
                return e;
            }

            // 1. voyant, lent, frappe fort : il apprend à tourner autour
            var a = Boss("boss_porter", "Le Brancardier");
            a.hp = 190f; a.speed = 1.2f; a.chase = 2.5f; a.sight = 16f; a.sightLit = 22f; a.fieldOfView = 160f;
            a.damage = 24f; a.attackRange = 1.6f; a.attackCooldown = 1.5f; a.staggerPoints = 6f;
            a.lunge = 1.7f; a.lungeRange = 5f; a.surge = 0.25f; a.screech = 1f;

            // 2. aveugle et rapide : marcher sans bruit, frapper, s'éloigner
            var b = Boss("boss_brood", "La Couveuse");
            b.hp = 230f; b.speed = 1.3f; b.chase = 4.2f; b.sight = 0f; b.sightLit = 0f; b.hearing = 1.4f;
            b.damage = 20f; b.attackRange = 1.9f; b.attackCooldown = 1.7f; b.staggerPoints = 5f;
            b.lunge = 1.3f; b.lungeRange = 4f; b.surge = 0.3f; b.screech = 0.6f;

            // 3. protégé par deux relais
            var c = Boss("boss_surgeon", "Dr Vane, le Chirurgien");
            c.hp = 280f; c.speed = 1.2f; c.chase = 2f; c.sight = 18f; c.sightLit = 24f; c.fieldOfView = 180f;
            c.damage = 28f; c.attackRange = 1.9f; c.attackCooldown = 1.6f; c.staggerPoints = 8f;
            c.lunge = 1.3f; c.lungeRange = 5f; c.surge = 0.15f; c.screech = 1f;   // plus lent que le héros qui marche (2,3) : on tourne autour
        }
    }
}
