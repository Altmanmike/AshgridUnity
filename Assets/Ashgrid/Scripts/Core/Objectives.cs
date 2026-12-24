using System.Collections.Generic;
using UnityEngine.SceneManagement;

namespace Ashgrid
{
    /// <summary>
    /// L'objectif en cours et les pistes ouvertes, déduits des drapeaux de la partie : rien de plus à sauvegarder.
    /// Une piste n'apparaît que si le héros a vu l'obstacle (drapeau « vu:… »), et ne donne jamais la solution.
    /// Les textes rendus sont déjà traduits.
    /// </summary>
    public static class Objectives
    {
        static readonly string[] Cores = { "core_ash", "core_storm", "core_silence" };

        // obstacle vu, obstacle levé, piste
        static readonly (string seen, string done, string text)[] ClinicLeads =
        {
            ("vu:cons_key", "fait:cons_key", "Consultations : la porte est fermée à clé."),
            ("vu:pose:vanne", "pose:vanne", "Morgue : l'eau retient la porte. Il faut vidanger."),
            ("vu:vanne", "pose:vanne", "Hydrothérapie : la vanne n'a plus de volant."),
            ("vu:tech_key", "fait:tech_key", "Local technique : il faut une clé Corvane."),
            ("vu:code:vestiaire", "code:vestiaire", "Vestiaire stérile : trouver les quatre chiffres du digicode."),
            ("vu:bloc", "sequence:bloc", "Bloc opératoire : rétablir le courant."),
        };

        static bool InClinic => SceneManager.GetActiveScene().name == "Clinique";

        static bool Holds(GameManager gm, string id)
        {
            var item = gm.items ? gm.items.Get(id) : null;
            return item && gm.Player && gm.Player.Inventory && gm.Player.Inventory.Has(item);
        }

        public static string Current(GameManager gm)
        {
            if (!gm) return "";
            var f = gm.Flags;
            if (!InClinic)
            {
                if (PowerGrid.IsOn("radiologie")) return Loc.T("Traverser la radiologie et prendre la galerie vers la clinique.");
                if (Holds(gm, "fuse")) return Loc.T("Poser le fusible 400 A dans le tableau de la radiologie.");
                if (f.Has("vu:radiologie")) return Loc.T("Refaire un fusible 400 A pour rallumer la radiologie.");
                return Loc.T("Fouiller les urgences, sur la piste du Dr Lask.");
            }
            int placed = 0; bool held = false;
            foreach (var c in Cores) { if (f.Has("pose:" + c)) placed++; else held |= Holds(gm, c); }
            if (placed == Cores.Length) return Loc.T("Descendre par le monte-charge, derrière la porte aux trois socles.");
            if (held) return Loc.T("Visser le noyau sur son socle, dans le hall.");
            if (placed > 0 || f.Has("lu:clinique_noyaux") || f.Has("vu:pose:core_ash") || f.Has("vu:core_ash") || f.Has("vu:core_storm") || f.Has("vu:core_silence"))
                return Loc.F("Réunir les trois noyaux du Dr Lask ({0} sur 3).", placed);
            return Loc.T("Explorer la clinique Corvane.");
        }

        public static List<string> Leads(GameManager gm)
        {
            var list = new List<string>();
            if (!gm || !InClinic) return list;
            foreach (var (seen, done, text) in ClinicLeads)
                if (gm.Flags.Has(seen) && !gm.Flags.Has(done)) list.Add(Loc.T(text));
            return list;
        }
    }
}
