using System.Collections.Generic;
using UnityEditor;

namespace Ashgrid.EditorTools
{
    /// <summary>Données propres au sanatorium de Haute-Veille (niveau 3) : objets, documents, veilleuse et boss. Voir docs/NIVEAU3.md.</summary>
    public static class SanatoriumData
    {
        const string Root = "Assets/Ashgrid/Data";

        public static void Items(ItemDatabase db, Dictionary<string, ItemDefinition> byId)
        {
            void Add(string id, string name, string desc, string glyph, string hint = null)
            {
                var it = DataImporter.Asset<ItemDefinition>($"{Root}/Items/{id}.asset");
                it.id = id; it.displayName = name; it.description = desc; it.glyph = glyph; it.isKey = true; it.maxStack = 1; it.pickupHint = hint;
                it.icon = UiImporter.Icon(id);
                EditorUtility.SetDirty(it);
                db.items.Add(it);
                byId[id] = it;
            }
            Add("thermometer", "Thermomètre médical", "Verre et mercure. Il se glisse sous une langue sans réveiller personne, si on est doux.", "🌡", "Les malades de la galerie dorment encore. On peut prendre leur température.");
            Add("hall_key", "Clé de la grande salle", "Une clé de laiton, au ruban rouge. Elle est tiède.", "⚷");
            Add("stethoscope", "Stéthoscope", "Le sien. Le caoutchouc a gardé la forme de son cou.", "⚕", "Les murs aussi ont des poumons : les conduites de vapeur s'auscultent.");
            Add("service_key", "Clé de service", "Une clé d'acier, au ruban vert. Étiquette : « Salle d'autopsie — couloir des tuyaux ».", "⚷");
            Add("mira_band", "Bracelet de Mira", "Un bracelet d'hôpital, trop petit. « LASK, Mira ». Le fermoir est encore chaud.", "◯");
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
            Doc("sana_accueil", "Règlement de Haute-Veille",
                "SANATORIUM DE HAUTE-VEILLE, fondé en 1907\n\nLe repos est un traitement. Le silence est un traitement. L'air froid est un traitement.\n\n" +
                "L'aile ouest reste fermée la nuit. La veilleuse garde la clé sur elle.\n\nLes malades ne quittent pas leur lit. S'ils ont besoin de quelque chose, ils sonnent. Elle vient toujours.");
            Doc("sana_veilleuse", "Cahier de la veilleuse",
                "Je n'ouvre l'aile ouest à personne. Ni au directeur, ni au pasteur, ni à ceux qui crient derrière la porte.\n\n" +
                "Je n'ouvre que si un lit m'appelle. Alors je déverrouille, je vais jusqu'au lit, je regarde qui souffre.\n\n" +
                "Je n'aime pas trouver un lit vide. Je n'aime pas trouver quelqu'un qui n'est pas malade.");
            Doc("sana_plaques", "Mot glissé sous un oreiller",
                "Sœur Agnès,\n\nJeanne a enfin obtenu de changer de lit avec Odile : le bruit de la porte la rendait folle. On a déplacé les malades, pas les plaques. " +
                "Le directeur n'a pas à le savoir.\n\nC'est à Jeanne que j'ai confié la clé de la grande salle. C'est la seule qui dort vraiment.\n\n" +
                "Les autres ne dorment pas. Elles attendent qu'on les touche.");
            Doc("sana_fievre", "Feuille de température",
                "JEANNE V. — entrée le 4 octobre\n\nMatin 39,8 — soir 40,1\nMatin 38,7 — soir 38,9\nMatin 37,4 — soir 37,2\nMatin 36,9 — soir 36,9\nMatin 36,9 — soir 36,9\n\n" +
                "Guérie. La seule de l'année. Ne pas l'annoncer aux autres.");
            Doc("sana_vent", "Cahier de la gouvernante",
                "La porte du réfectoire a encore gonflé. Trois hommes n'ont pas pu l'ouvrir. Le vent, lui, y arrive très bien.\n\n" +
                "Ici il vient toujours de l'ouest. Laissez-le entrer par ce côté et ne lui laissez aucune autre sortie : ni fenêtre au sud, ni fenêtre à l'est, ni porte du palier. " +
                "Il ira chercher celle qui résiste.\n\nRange les verres avant.");
            Doc("sana_auscultation", "Leçon du médecin-chef",
                "Un bâtiment chauffé à la vapeur est un malade couché. Posez le stéthoscope sur ses conduites.\n\n" +
                "UN SOUFFLE CLAIR : la conduite est saine. On la chauffe.\nUN RÂLE : elle est prise. On l'isole, sinon tout l'étage tousse.\n" +
                "RIEN : elle est morte. Laissez-la ouverte. Les morts prennent la pression que les vivants ne supportent pas.\n\n" +
                "Ensuite seulement, lâchez la vapeur. La porte de la chaufferie ne cède qu'à la bonne pression.");
            Doc("sana_radium", "Étiquette d'un pot de peinture",
                "PEINTURE AU RADIUM — usage du laboratoire\n\nInvisible sous une lampe. Éteignez, attendez, regardez.\n\n" +
                "(À la main, en dessous :) J'ai marché dedans en portant mes affaires à la buanderie. Tant pis. Il faudrait être dans le noir pour me suivre, et ici personne n'éteint sa lampe.");
            Doc("sana_autopsie", "Compte rendu d'autopsie",
                "Sujet : femme, 31 ans, galerie de cure, retrouvée assise.\n\nPoumons : noirs, secs, propres comme un conduit de cheminée. Il n'y a plus rien à infecter.\n\n" +
                "Remarque : pendant l'examen, les poumons se sont remplis d'air. Deux fois. J'ai refermé.\n\nLe directeur parle d'un « Réseau » sous le bâtiment, qui respirerait à leur place.");
            Doc("sana_chauffeur", "Consigne de la chaufferie",
                "Le chauffeur ne sort plus. Il a dit qu'il ne quitterait pas ses feux, et il a tenu parole.\n\n" +
                "Tant que ses deux foyers tirent, rien ne l'arrête : ni les cris, ni les balles. Fermez les deux tirages. Il s'essouffle avec eux.\n\n" +
                "Les tirages se rouvrent seuls. Ne traînez pas.");
            Doc("sana_mira", "Dessin au charbon",
                "Un dessin d'enfant, sur le mur puis sur la feuille. Une maison avec beaucoup de fenêtres. Dessous, très loin dessous, une petite fille et quelque chose de grand qui dort.\n\n" +
                "« Il fait froid en bas mais il me parle. Il dit que papa a fermé le circuit. Il dit que quelqu'un vient. »\n\nMira");
        }

        public static void Enemies(DataImporter.Result res)
        {
            EnemyArchetype Make(string id, string name)
            {
                var e = DataImporter.Asset<EnemyArchetype>($"{Root}/Enemies/{id}.asset");
                e.id = id; e.displayName = name; e.heavy = true; e.riseChance = 0f;
                EditorUtility.SetDirty(e);
                res.enemies[id] = e;
                return e;
            }
            // la veilleuse : lente, solide ; on peut l'abattre, mais il vaut mieux la laisser passer
            var n = Make("night_nurse", "La Veilleuse");
            n.hp = 150f; n.speed = 1.15f; n.chase = 2f; n.sight = 9f; n.sightLit = 15f; n.fieldOfView = 110f; n.hearing = 1f;
            n.damage = 26f; n.attackRange = 1.5f; n.attackCooldown = 1.4f; n.staggerPoints = 6f; n.lunge = 1.2f; n.lungeRange = 0f; n.surge = 0.2f; n.screech = 0.8f;

            var a = Make("boss_matron", "Sœur Agnès");
            a.hp = 260f; a.speed = 1.2f; a.chase = 2.7f; a.sight = 16f; a.sightLit = 22f; a.fieldOfView = 170f;
            a.damage = 24f; a.attackRange = 1.7f; a.attackCooldown = 1.5f; a.staggerPoints = 6f; a.lunge = 1.5f; a.lungeRange = 4.5f; a.surge = 0.25f; a.screech = 0.9f;

            var c = Make("boss_stoker", "Le Chauffeur");
            c.hp = 320f; c.speed = 1.1f; c.chase = 2.4f; c.sight = 20f; c.sightLit = 26f; c.fieldOfView = 180f;
            c.damage = 30f; c.attackRange = 2f; c.attackCooldown = 1.7f; c.staggerPoints = 9f; c.lunge = 1.5f; c.lungeRange = 5f; c.surge = 0.15f; c.screech = 1f;
        }
    }
}
