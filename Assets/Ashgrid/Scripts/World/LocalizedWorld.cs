using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Ashgrid
{
    /// <summary>
    /// Applique les options au décor : traduit les étiquettes en relief, remplace les panneaux dessinés,
    /// et corrige la luminosité. Ajouté tout seul par <see cref="GameManager"/>.
    /// Pour un panneau traduit, déposer une image du même nom dans Resources/Langues/en ou Resources/Langues/es
    /// (exemple : Resources/Langues/en/plaque_accueil.png). Sans elle, le panneau d'origine reste en place.
    /// </summary>
    public class LocalizedWorld : MonoBehaviour
    {
        static readonly int Map = Shader.PropertyToID("_BaseColorMap");

        readonly List<(TextMesh mesh, string french)> labels = new();
        readonly List<(Renderer r, string image)> posters = new();
        ColorAdjustments color;
        VolumeProfile profile;
        Language shown = Language.French;

        void Start()
        {
            foreach (var m in FindObjectsByType<TextMesh>(FindObjectsInactive.Include)) { labels.Add((m, m.text)); BehindWalls(m); }
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                if (!r.name.StartsWith("Affiche : ")) continue;
                posters.Add((r, r.name.Substring("Affiche : ".Length)));
            }
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            color = profile.Add<ColorAdjustments>();
            var v = gameObject.AddComponent<Volume>();
            v.isGlobal = true; v.priority = 50f; v.sharedProfile = profile;
            GameSettings.Changed += Apply;
            Apply();
        }

        static Material ink;

        /// <summary>L'écriture d'origine d'Unity se dessine par-dessus les murs. Celle-ci reste cachée derrière.</summary>
        static void BehindWalls(TextMesh m)
        {
            if (!m.font) m.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!ink)
            {
                var shader = Resources.Load<Shader>("Etiquette");
                if (!shader) return;
                ink = new Material(shader) { name = "Étiquette" };
            }
            ink.mainTexture = m.font.material.mainTexture;
            m.GetComponent<MeshRenderer>().sharedMaterial = ink;
        }

        void OnDestroy()
        {
            GameSettings.Changed -= Apply;
            if (profile) Destroy(profile);
        }

        void Apply()
        {
            color.postExposure.Override(GameSettings.Brightness);
            if (shown == GameSettings.Language) return;
            shown = GameSettings.Language;
            foreach (var (mesh, french) in labels) if (mesh) mesh.text = Loc.T(french);
            foreach (var (r, image) in posters)
            {
                if (!r) continue;
                var tex = shown == Language.French ? null : Resources.Load<Texture2D>($"Langues/{Loc.Code}/{image}");
                if (!tex) { r.SetPropertyBlock(null); continue; }
                var block = new MaterialPropertyBlock();
                block.SetTexture(Map, tex);
                r.SetPropertyBlock(block);
            }
        }
    }
}
