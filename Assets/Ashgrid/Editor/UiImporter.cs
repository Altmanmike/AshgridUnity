using UnityEditor;
using UnityEngine;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Images reprises d'Ashgrid : icônes des objets (UI/Icones), illustrations de l'interface (UI/Interface),
    /// affiches et panneaux du décor (Decor/Affiches). Règle leur import et remplit <see cref="HudArt"/>.
    /// </summary>
    public static class UiImporter
    {
        public const string Icons = "Assets/Ashgrid/UI/Icones";
        public const string Screens = "Assets/Ashgrid/UI/Interface";
        public const string Hud = "Assets/Ashgrid/UI/Interface/HUD";
        public const string Posters = "Assets/Ashgrid/Decor/Affiches";
        const string ArtPath = "Assets/Ashgrid/UI/Interface.asset";

        public static Sprite Icon(string itemId)
        {
            string path = $"{Icons}/{itemId}.png";
            if (!UiTexture(path, true)) return null;
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        public static Texture2D Portrait(string heroId) => Load($"{Screens}/portrait_{heroId}.png");

        public static Texture2D Poster(string name)
        {
            foreach (var ext in new[] { ".png", ".jpg" })
            {
                string path = $"{Posters}/{name}{ext}";
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;
                if (ti.textureType != TextureImporterType.Default || !ti.mipmapEnabled || !ti.sRGBTexture || ti.maxTextureSize != 2048 || ti.npotScale != TextureImporterNPOTScale.None)
                {
                    ti.textureType = TextureImporterType.Default; ti.mipmapEnabled = true; ti.sRGBTexture = true;
                    ti.maxTextureSize = 2048; ti.wrapMode = TextureWrapMode.Clamp;
                    ti.npotScale = TextureImporterNPOTScale.None;   // sinon une affiche 3:4 devient carrée
                    ti.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            Debug.LogWarning($"[Interface] affiche absente : {name}");
            return null;
        }

        public static HudArt Art()
        {
            var art = AssetDatabase.LoadAssetAtPath<HudArt>(ArtPath);
            if (!art) { art = ScriptableObject.CreateInstance<HudArt>(); AssetDatabase.CreateAsset(art, ArtPath); }
            art.slot = Load($"{Hud}/case.png");
            art.slotSelected = Load($"{Hud}/case_sel.png");
            art.slotCombine = Load($"{Hud}/case_comb.png");
            art.button = Load($"{Hud}/bouton.png");
            art.ammo = Load($"{Hud}/munitions.png");
            art.key = Load($"{Hud}/touche.png");
            art.crosshair = Load($"{Hud}/mire.png");
            art.lamp = Load($"{Hud}/lampe.png");
            art.objective = Load($"{Hud}/objectif.png");
            art.ecg = Load($"{Hud}/ecg.png");
            art.blood = Load($"{Hud}/sang.png");
            art.trunk = Load($"{Hud}/coffre.png");
            art.chest = Load($"{Hud}/malle.png");
            art.terminal = Load($"{Hud}/terminal.png");
            art.bossBar = Load($"{Hud}/barre_boss.png");
            art.paper = Load($"{Screens}/papier.png");
            art.titleBackground = Load($"{Screens}/fond_titre.png");
            art.deathBackground = Load($"{Screens}/fond_mort.png");
            art.endBackground = Load($"{Screens}/fond_fin.png");
            art.loading = Load($"{Screens}/chargement.png");
            art.loadingClinic = Load($"{Screens}/chargement_clinique.png");
            art.loadingDescent = Load($"{Screens}/fond_fin_clinique.png");
            art.logo = Load($"{Screens}/logo_alpha.png");
            EditorUtility.SetDirty(art);
            return art;
        }

        static Texture2D Load(string path)
        {
            if (!UiTexture(path, false)) return null;
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Image d'interface : sprite sans mipmaps, transparence nette, pas de redimensionnement.</summary>
        static bool UiTexture(string path, bool sprite)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) { Debug.LogWarning($"[Interface] image absente : {path}"); return false; }
            var type = sprite ? TextureImporterType.Sprite : TextureImporterType.GUI;
            if (ti.textureType == type && !ti.mipmapEnabled && ti.maxTextureSize == 2048 && ti.alphaIsTransparency) return true;
            ti.textureType = type;
            if (sprite) ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            return true;
        }
    }
}
