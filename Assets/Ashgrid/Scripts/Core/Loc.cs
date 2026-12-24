using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Les langues. Le texte français, écrit dans le code, les données et les scènes, sert de clé ;
    /// sa traduction est cherchée au moment de l'afficher. Un texte sans traduction reste en français.
    /// Le fichier Resources/Langues/textes.txt se modifie à la main :
    ///   fr: texte d'origine (\n = retour à la ligne)
    ///   en: traduction anglaise
    ///   es: traduction espagnole
    /// </summary>
    public static class Loc
    {
        public static readonly string[] Codes = { "fr", "en", "es" };
        public static readonly string[] Names = { "Français", "English", "Español" };
        public static string Code => Codes[(int)GameSettings.Language];

        static Dictionary<string, string>[] tables;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => tables = null;

        /// <summary>Le texte dans la langue choisie.</summary>
        public static string T(string french) => In(GameSettings.Language, french);

        /// <summary>Une phrase à trous ({0}, {1}…), traduite puis remplie. Les trous sont donnés déjà traduits.</summary>
        public static string F(string french, params object[] args) => string.Format(T(french), args);

        public static string In(Language lang, string french)
        {
            if (string.IsNullOrEmpty(french) || lang == Language.French) return french;
            tables ??= Read(Resources.Load<TextAsset>("Langues/textes"));
            return tables[(int)lang].TryGetValue(french, out var s) ? s : french;
        }

        static Dictionary<string, string>[] Read(TextAsset file)
        {
            var t = new[] { new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>() };
            if (!file) { Debug.LogWarning("[Langues] Resources/Langues/textes.txt est absent."); return t; }
            string key = null;
            foreach (var raw in file.text.Split('\n'))
            {
                var line = raw.TrimEnd('\r', ' ');
                if (line.Length < 4 || line[0] == '#' || line[2] != ':') continue;
                var text = Unescape(line.Substring(3).TrimStart(' '));
                if (line.StartsWith("fr")) key = text;
                else if (key != null && line.StartsWith("en")) t[1][key] = text;
                else if (key != null && line.StartsWith("es")) t[2][key] = text;
            }
            return t;
        }

        static string Unescape(string s) => s.IndexOf('\\') < 0 ? s : new StringBuilder(s).Replace("\\n", "\n").ToString();
    }
}
