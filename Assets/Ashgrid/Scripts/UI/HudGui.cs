using System.Collections.Generic;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Interface du jeu en IMGUI, dessinée avec les illustrations d'Ashgrid (<see cref="HudArt"/>) :
    /// écran titre et choix du personnage, invites, munitions, viseur, sang, inventaire avec icônes,
    /// rangements, documents sur papier, pause, commandes et mort.
    /// </summary>
    public partial class HudGui : MonoBehaviour
    {
        public HudArt art;
        [Tooltip("Montre l'écran titre au lancement (désactiver pour tester une scène directement).")]
        public bool showTitle = true;

        static readonly Color Cyan = new(0.247f, 0.957f, 1f);
        static readonly Color Amber = new(1f, 0.69f, 0.165f);
        static readonly Color Red = new(0.85f, 0.1f, 0.1f);
        static readonly Color Bone = new(0.85f, 0.81f, 0.74f);
        static readonly Color Grey = new(0.6f, 0.57f, 0.52f);

        // l'écran titre ne revient pas quand on recharge la scène (sauvegarde, recommencer)
        static bool titleDone;
        static string chosenHero;

        enum Screen { None, Title, Hero, Keys, Inventory, Storage, Document, Pause, Dead, Keypad, End, Lift, Options, Journal, Map }

        GameManager gm;
        Player player;
        Screen screen, back;
        bool fromJournal;
        string objective;
        float objectiveT, objectiveCheck;
        int dragging;
        ItemContainer storage;
        DocumentDefinition doc;
        KeypadLock keypad;
        Lift lift;
        float fade;
        string typed = "", endTitle, endText;
        int selected = -1, combineFrom = -1;
        int stored = -1;                     // case choisie dans le rangement (malle, coffre)
        ItemContainer clickedIn; int clickedSlot = -1; float clickedAt;
        const float DoubleClick = 0.4f;
        readonly HeartMonitor monitor = new();
        string detail;
        float ammoShowT, hurtFlash, drift;
        int heroIndex;
        readonly List<(string text, float until)> messages = new();
        GUIStyle label, title, small, paperText, paperTitle, buttonText, slotName, slotCount, big;
        Font serif, mono;
        Texture2D black, gradientLeft, gradientUp;

        void Start()
        {
            gm = GameManager.Instance;
            if (!gm) { enabled = false; return; }
            gm.Message += (t, s) => { messages.Add((t, Time.unscaledTime + s)); if (messages.Count > 3) messages.RemoveAt(0); };
            gm.DocumentOpened += d => { doc = d; fromJournal = false; Open(Screen.Document); };
            gm.KeypadOpened += k => { keypad = k; typed = ""; Open(Screen.Keypad); };
            gm.MapOpened += OpenMap;
            gm.LiftOpened += l => { lift = l; Open(Screen.Lift); };
            gm.LevelEnded += (t, s) => { endTitle = t; endText = s; Open(Screen.End); };
            gm.StorageOpened += c => { storage = c; Open(Screen.Storage); };
            if (!string.IsNullOrEmpty(chosenHero) && gm.heroes != null)
                foreach (var h in gm.heroes) if (h && h.id == chosenHero) gm.hero = h;
        }

        void Update()
        {
            if (!player && gm)
            {
                player = gm.Player;
                if (player && player.Health)
                {
                    player.Health.Died += () => Open(Screen.Dead);
                    player.Health.Hurt += _ => hurtFlash = 1f;
                }
                if (player && showTitle && !titleDone && !SaveSystem.Loading) Open(Screen.Title);
            }
            if (!player) return;
            drift += Time.unscaledDeltaTime;
            fade = Mathf.MoveTowards(fade, 0f, Time.unscaledDeltaTime);
            hurtFlash = Mathf.MoveTowards(hurtFlash, 0f, Time.unscaledDeltaTime * 1.4f);
            var input = player.Input;
            if (input.InventoryPressed)
            {
                if (screen == Screen.None) Open(Screen.Inventory);
                else if (screen == Screen.Document) CloseDocument();
                else if (screen is Screen.Inventory or Screen.Storage or Screen.Journal or Screen.Map) Close();
            }
            else if (input.JournalPressed)
            {
                if (screen is Screen.None or Screen.Inventory) Open(Screen.Journal);
                else if (screen == Screen.Journal) Close();
            }
            else if (input.MapPressed)
            {
                if (screen is Screen.None or Screen.Inventory or Screen.Journal) OpenMap();
                else if (screen == Screen.Map) Close();
            }
            else if (input.PausePressed)
            {
                if (screen == Screen.None) Open(Screen.Pause);
                else if (screen == Screen.Keys) screen = back;
                else if (screen == Screen.Options) CloseOptions();
                else if (screen == Screen.Document) CloseDocument();
                else if (screen is Screen.Inventory or Screen.Storage or Screen.Journal or Screen.Map or Screen.Pause or Screen.Keypad or Screen.Lift) Close();
            }
            if (player.Weapon && (player.Weapon.Aiming || player.Weapon.Reloading || player.Weapon.JustSwapped)) ammoShowT = 2.5f;
            ammoShowT -= Time.unscaledDeltaTime;
            messages.RemoveAll(m => m.until < Time.unscaledTime);
            TrackObjective();
        }

        /// <summary>L'objectif s'affiche quelques secondes quand il change (ou quand on change de langue).</summary>
        void TrackObjective()
        {
            if (screen != Screen.None) return;
            objectiveT -= Time.unscaledDeltaTime;
            if ((objectiveCheck -= Time.unscaledDeltaTime) > 0f) return;
            objectiveCheck = 0.5f;
            var now = Objectives.Current(gm);
            if (now == objective) return;
            objective = now;
            objectiveT = 7f;
        }

        void Open(Screen s)
        {
            screen = s;
            selected = combineFrom = stored = clickedSlot = -1;
            detail = null;
            gm.UiOpen = true;
            player.Input.SetGameplay(false);
            Time.timeScale = s == Screen.Dead ? 1f : 0f;
        }

        /// <summary>Ferme l'écran ouvert et rend la main au joueur.</summary>
        public void CloseScreen() => Close();

        void Close()
        {
            screen = Screen.None;
            gm.UiOpen = false;
            player.Input.SetGameplay(true);
            Time.timeScale = 1f;
        }

        // --- styles et dessin ------------------------------------------------------------

        void Styles()
        {
            if (label != null) return;
            serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman" }, 18);
            mono = Font.CreateDynamicFontFromOSFont(new[] { "Courier New", "Consolas" }, 16);
            label = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true, richText = true };
            label.normal.textColor = Bone;
            small = new GUIStyle(label) { fontSize = 13 };
            small.normal.textColor = Grey;
            title = new GUIStyle(label) { fontSize = 20, fontStyle = FontStyle.Normal };
            title.normal.textColor = Grey;
            big = new GUIStyle(label) { fontSize = 34, alignment = TextAnchor.MiddleLeft };
            big.normal.textColor = Color.white;
            paperText = new GUIStyle(label) { font = serif, fontSize = 18, wordWrap = true };
            paperText.normal.textColor = new Color(0.14f, 0.12f, 0.09f);
            paperTitle = new GUIStyle(paperText) { font = mono, fontSize = 17, fontStyle = FontStyle.Bold };
            buttonText = new GUIStyle(label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            buttonText.normal.textColor = Bone;
            slotName = new GUIStyle(label) { fontSize = 10, alignment = TextAnchor.LowerCenter, wordWrap = true };
            slotName.normal.textColor = Bone;
            slotCount = new GUIStyle(label) { fontSize = 14, alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold };
            slotCount.normal.textColor = Amber;
            black = Solid(Color.black);
            gradientLeft = Gradient(true);
            gradientUp = Gradient(false);
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave }; t.SetPixel(0, 0, c); t.Apply(); return t;
        }

        /// <summary>Dégradé noir : opaque à gauche (ou en bas), transparent de l'autre côté.</summary>
        static Texture2D Gradient(bool horizontal)
        {
            var t = new Texture2D(horizontal ? 256 : 1, horizontal ? 1 : 256) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int i = 0; i < 256; i++)
            {
                float a = 1f - i / 255f;
                var c = new Color(0f, 0f, 0f, a * a);
                if (horizontal) t.SetPixel(i, 0, c); else t.SetPixel(0, i, new Color(0f, 0f, 0f, 1f - i / 255f));
            }
            t.Apply();
            return t;
        }

        static void Tint(Rect r, Texture t, Color c)
        {
            if (!t) return;
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, t, ScaleMode.StretchToFill); GUI.color = old;
        }

        static void Draw(Rect r, Texture t, float alpha = 1f) => Tint(r, t, new Color(1f, 1f, 1f, alpha));

        /// <summary>Image plein écran recadrée (comme « background-size: cover »), avec une lente dérive.</summary>
        void Cover(Texture t, float brightness = 1f, bool drifting = false)
        {
            float w = UnityEngine.Screen.width, h = UnityEngine.Screen.height;
            GUI.DrawTexture(new Rect(0, 0, w, h), black);
            if (!t) return;
            float s = Mathf.Max(w / t.width, h / t.height) * 1.06f;
            if (drifting) s *= 1f + 0.08f * Mathf.PingPong(drift / 46f, 1f);
            float tw = t.width * s, th = t.height * s;
            float k = drifting ? Mathf.PingPong(drift / 46f, 1f) : 0f;
            var r = new Rect((w - tw) / 2f - k * w * 0.015f, (h - th) / 2f - k * h * 0.01f, tw, th);
            Tint(r, t, new Color(brightness, brightness, brightness, 1f));
        }

        /// <summary>Cadre en neuf morceaux : les coins gardent leur forme quelle que soit la taille.</summary>
        static void Slice9(Rect r, Texture t, float src, float dst)
        {
            if (!t) return;
            float u = src / t.width, v = src / t.height;
            float[] xs = { r.x, r.x + dst, r.xMax - dst, r.xMax };
            float[] ys = { r.y, r.y + dst, r.yMax - dst, r.yMax };
            float[] us = { 0f, u, 1f - u, 1f };
            float[] vs = { 1f, 1f - v, v, 0f };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    GUI.DrawTextureWithTexCoords(Rect.MinMaxRect(xs[i], ys[j], xs[i + 1], ys[j + 1]), t,
                        Rect.MinMaxRect(us[i], vs[j + 1], us[i + 1], vs[j]));
        }

        bool Button(Rect r, string text, bool on = true, bool lit = false)
        {
            bool hover = on && r.Contains(Event.current.mousePosition);
            var old = GUI.color;
            GUI.color = !on ? new Color(1f, 1f, 1f, 0.35f) : hover || lit ? new Color(1.25f, 1.25f, 1.25f) : Color.white;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0f, 0f, 0f, 0.35f), 0, 0);
            if (art) Slice9(r, art.button, 40f, 10f);
            GUI.color = old;
            var st = new GUIStyle(buttonText);
            st.normal.textColor = !on ? Grey : hover || lit ? Cyan : Bone;
            Write(r, text, st);
            return on && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void OnGUI()
        {
            if (!player) return;
            Styles();
            float w = UnityEngine.Screen.width, h = UnityEngine.Screen.height;
            GUI.depth = 0;
#if UNITY_EDITOR
            // contrôle automatique : l'écran est dessiné dans une image
            if (Shot)
            {
                w = Shot.width; h = Shot.height;
                if (Event.current.type == EventType.Repaint)
                {
                    var before = RenderTexture.active;
                    RenderTexture.active = Shot;
                    GL.PushMatrix(); GL.LoadPixelMatrix(0, w, h, 0); GL.Clear(true, true, Color.black);
                    Screens(w, h);
                    GL.PopMatrix();
                    RenderTexture.active = before;
                    ShotDone = true;
                    return;
                }
            }
#endif
            Screens(w, h);
        }

#if UNITY_EDITOR
        public static RenderTexture Shot; public static bool ShotDone;
#endif

        void Screens(float w, float h)
        {

            if (SaveSystem.Loading) { LoadingScreen(w, h); return; }
            if (screen == Screen.None) GameplayHud(w, h);
            else
            {
                switch (screen)
                {
                    case Screen.Title: TitleScreen(w, h); return;
                    case Screen.Hero: HeroScreen(w, h); return;
                    case Screen.Keys: KeysScreen(w, h); return;
                    case Screen.Options: OptionsScreen(w, h); return;
                    case Screen.Journal: JournalScreen(w, h); break;
                    case Screen.Map: MapScreen(w, h); break;
                    case Screen.Inventory: InventoryScreen(w, h, null); break;
                    case Screen.Storage: InventoryScreen(w, h, storage); break;
                    case Screen.Document: DocumentScreen(w, h); break;
                    case Screen.Pause: PauseScreen(w, h); break;
                    case Screen.Dead: DeadScreen(w, h); return;
                    case Screen.Keypad: KeypadScreen(w, h); break;
                    case Screen.Lift: LiftScreen(w, h); break;
                    case Screen.End: EndScreen(w, h); return;
                }
            }
            if (fade > 0f) Tint(new Rect(0, 0, w, h), black, new Color(0f, 0f, 0f, Mathf.Clamp01(fade)));
            // messages
            float y = h - 150f;
            for (int i = messages.Count - 1; i >= 0; i--, y -= 30f)
            {
                var r = new Rect(w * 0.2f, y, w * 0.6f, 28f);
                GUI.DrawTexture(new Rect(w * 0.3f, y, w * 0.4f, 28f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.45f), 0, 0);
                Write(r, messages[i].text, new GUIStyle(label) { alignment = TextAnchor.MiddleCenter });
            }
        }

        // --- en jeu ----------------------------------------------------------------------

        void GameplayHud(float w, float h)
        {
            var wpn = player.Weapon;
            var hp = player.Health;
            // sang aux bords de l'écran : blessure récente, puis état
            if (art && hp)
            {
                float a = hp.State == "Danger" ? 0.55f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f) : hp.State == "Attention" ? 0.22f : 0f;
                a = Mathf.Max(a, hurtFlash * 0.8f);
                if (a > 0.01f) Draw(new Rect(0, 0, w, h), art.blood, a);
            }

            BossBar(w, h);
            ObjectiveBanner(h);

            // invite : [E] icône texte
            var it = player.Interactor ? player.Interactor.Current : null;
            if (it)
            {
                string text = Loc.T(it.Prompt);
                Texture icon = null;
                if (art)
                {
                    if (it is SaveTerminal) icon = art.terminal;
                    else if (it is StorageBox sb) icon = sb.storageId == "coffre" ? art.trunk : art.chest;
                }
                float tw = label.CalcSize(new GUIContent(text)).x + (icon ? 44f : 0f) + 50f;
                var r = new Rect(w / 2f - tw / 2f - 30f, h * 0.66f, tw + 60f, 46f);
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.5f), 0, 12f);
                float x = r.x + 30f;
                if (art) Draw(new Rect(x, r.y + 6f, 34f, 34f), art.key);
                Write(new Rect(x, r.y + 4f, 34f, 34f), "E", new GUIStyle(buttonText) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.75f, 0.98f, 1f) } });
                x += 44f;
                if (icon) { GUI.DrawTexture(new Rect(x, r.y + 8f, 30f * icon.width / icon.height, 30f), icon); x += 30f * icon.width / icon.height + 10f; }
                Write(new Rect(x, r.y, tw, r.height), text, new GUIStyle(label) { alignment = TextAnchor.MiddleLeft, wordWrap = false });
            }

            // viseur : large dès qu'on lève l'arme, il se resserre à l'arrêt et se rouvre à chaque tir.
            // Sa taille est celle du cône de dispersion : la balle part toujours à l'intérieur.
            if (wpn && wpn.Aiming)
            {
                var view = Camera.main;
                float half = (view ? view.fieldOfView : 50f) * 0.5f * Mathf.Deg2Rad;
                float size = Mathf.Round(h * Mathf.Max(0.04f, Mathf.Tan(wpn.Spread * Mathf.Deg2Rad) / Mathf.Tan(half)));
                var c = wpn.Focus > 0.95f ? Amber : new Color(0.9f, 0.95f, 1f, 0.9f);
                if (art && art.crosshair) Tint(new Rect(w / 2f - size / 2f, h / 2f - size / 2f, size, size), art.crosshair, c);
                Tint(new Rect(w / 2f - 1.5f, h / 2f - 1.5f, 3f, 3f), Texture2D.whiteTexture, c);
            }

            // munitions : chargeur / réserve
            if (wpn && (ammoShowT > 0f || wpn.Aiming))
            {
                var r = new Rect(w - 252f, h - 123f, 230f, 105f);
                if (art) Draw(r, art.ammo);
                var st = new GUIStyle(label) { fontSize = 38, alignment = TextAnchor.MiddleCenter, wordWrap = false };
                st.normal.textColor = new Color(1f, 0.89f, 0.69f);
                var inner = new Rect(r.x + 62f, r.y, r.width - 62f, r.height);
                if (wpn.Reloading && !wpn.Shotgun) Write(inner, "…", st);
                else Write(inner, $"{wpn.Loaded} <size=20><color=#b8935a>/ {wpn.Reserve}</color></size>", st);
            }

            // lampe faible, qui clignote
            if (player.Lamp && player.Lamp.IsOn && player.Lamp.Charge01 < 0.2f && Mathf.Repeat(Time.unscaledTime, 1.1f) < 0.55f)
            {
                var r = new Rect(w - 250f, h - 170f, 210f, 36f);
                if (art) Draw(new Rect(r.x, r.y, 45f, 34f), art.lamp);
                Write(new Rect(r.x + 54f, r.y, 160f, 36f), "LAMPE FAIBLE", new GUIStyle(label) { alignment = TextAnchor.MiddleLeft, normal = { textColor = Amber } });
            }
        }

        /// <summary>Le nom et la vie du boss, en haut de l'écran, pendant le combat.</summary>
        void BossBar(float w, float h)
        {
            var b = Boss.Active;
            if (!b) return;
            float bw = Mathf.Min(620f, w * 0.5f), x = w / 2f - bw / 2f, y = h * 0.06f;
            Write(new Rect(x, y, bw, 28f), Spaced(Loc.T(b.title).ToUpperInvariant()), new GUIStyle(title) { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = false });
            y += 32f;
            Tint(new Rect(x - 2f, y - 2f, bw + 4f, 14f), Texture2D.whiteTexture, new Color(0f, 0f, 0f, 0.7f));
            Tint(new Rect(x, y, bw * b.Health01, 10f), Texture2D.whiteTexture, b.Shielded ? Cyan : Red);
            if (b.Shielded)
                Write(new Rect(x, y + 14f, bw, 24f), "PROTÉGÉ PAR LES RELAIS", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Cyan } });
        }

        // --- écran titre et choix du personnage --------------------------------------------

        void TitleScreen(float w, float h)
        {
            Cover(art ? art.titleBackground : null, 1f, true);
            GUI.DrawTexture(new Rect(0, 0, w * 0.75f, h), gradientLeft);
            GUI.DrawTexture(new Rect(0, h * 0.6f, w, h * 0.4f), gradientUp);
            float x = w * 0.07f, y = h * 0.2f;
            if (art && art.logo)
            {
                float lw = Mathf.Min(560f, w * 0.42f), lh = lw * art.logo.height / art.logo.width;
                GUI.DrawTexture(new Rect(x - 10f, y, lw, lh), art.logo);
                y += lh + 6f;
            }
            Write(new Rect(x + 6f, y, 600f, 28f), "Centre hospitalier Saint-Volt · rez-de-chaussée", title);
            y += 60f;
            // cinq boutons : ils se resserrent si l'écran est petit
            float step = Mathf.Clamp((h - 100f - y) / 5f, 34f, 56f), bh = step - 10f;
            if (Button(new Rect(x, y, 260f, bh), "Nouvelle partie")) { heroIndex = 0; screen = Screen.Hero; }
            y += step;
            if (Button(new Rect(x, y, 260f, bh), "Continuer", SaveSystem.Exists())) { titleDone = true; Time.timeScale = 1f; gm.UiOpen = false; SaveSystem.Load(); }
            y += step;
            if (Button(new Rect(x, y, 260f, bh), "Options")) { back = Screen.Title; screen = Screen.Options; }
            y += step;
            if (Button(new Rect(x, y, 260f, bh), "Commandes")) { back = Screen.Title; screen = Screen.Keys; }
            y += step;
            if (Button(new Rect(x, y, 260f, bh), "Quitter")) Quit();
            Choice(new Rect(w - 3 * 120f - 40f, 30f, 3 * 120f, 38f), Loc.Names, (int)GameSettings.Language, i => GameSettings.Language = (Language)i);
            Write(new Rect(x, h - 90f, 460f, 60f), "Casque recommandé. Le son est la moitié du jeu.", small);
        }

        void HeroScreen(float w, float h)
        {
            Cover(art ? art.titleBackground : null, 0.3f);
            var heroes = gm.heroes ?? new HeroDefinition[0];
            heroIndex = Mathf.Clamp(heroIndex, 0, Mathf.Max(0, heroes.Length - 1));
            var hero = heroes.Length > 0 ? heroes[heroIndex] : null;
            if (hero && hero.portrait)
            {
                float ph = h * 0.94f, pw = ph * hero.portrait.width / hero.portrait.height;
                GUI.DrawTexture(new Rect(w - pw - w * 0.05f, h - ph, pw, ph), hero.portrait);
            }
            GUI.DrawTexture(new Rect(0, 0, w * 0.8f, h), gradientLeft);
            float x = w * 0.07f, y = Mathf.Min(h * 0.2f, h - 580f);
            Write(new Rect(x, y, 600f, 30f), "CHOIX DU PERSONNAGE", title);
            y += 50f;
            for (int i = 0; i < heroes.Length; i++)
                if (heroes[i] && Button(new Rect(x + i * 190f, y, 180f, 46f), heroes[i].fullName, true, i == heroIndex)) heroIndex = i;
            y += 76f;
            if (hero)
            {
                Write(new Rect(x, y, 600f, 46f), hero.fullName, big);
                Write(new Rect(x, y + 44f, 600f, 26f), hero.title, small);
                Write(new Rect(x, y + 76f, 440f, 120f), hero.description, label);
            }
            y += 200f;
            Write(new Rect(x, y, 300f, 26f), "DIFFICULTÉ", new GUIStyle(title) { fontSize = 15 });
            DifficultyChoice(new Rect(x, y + 28f, 390f, 40f));
            Write(new Rect(x, y + 72f, 520f, 24f), DifficultyHint(), small);
            y += 108f;
            if (Button(new Rect(x, y, 300f, 46f), "Entrer dans l'hôpital"))
            {
                if (hero) { gm.hero = hero; chosenHero = hero.id; }
                titleDone = true;
                Close();
            }
            if (Button(new Rect(x, y + 56f, 300f, 46f), "Retour")) screen = Screen.Title;
        }

        void KeysScreen(float w, float h)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.92f), 0, 0);
            float x = w / 2f - 320f, y = h * 0.16f;
            Write(new Rect(x, y, 640f, 40f), "COMMANDES", new GUIStyle(title) { fontSize = 24, alignment = TextAnchor.MiddleCenter });
            y += 60f;
            string[,] keys =
            {
                { "Z Q S D", "se déplacer (marcher, silencieux)" },
                { "Maj", "courir (bruyant)" },
                { "Souris", "regarder" },
                { "Clic droit (maintenir)", "viser — la mire se resserre si vous restez immobile" },
                { "Clic gauche", "tirer en visant" },
                { "1, 2 ou molette", "pistolet, fusil à pompe" },
                { "V", "coup de couteau" },
                { "R", "recharger" },
                { "F", "allumer / éteindre la lampe d'épaule" },
                { "E", "ouvrir, ramasser, lire, sauvegarder" },
                { "Tab / I", "inventaire (12 cases)" },
                { "C (inventaire)", "combiner deux objets" },
                { "J", "journal : objectif et documents lus" },
                { "M", "carte : pièces, objets, énigmes" },
                { "Échap", "pause" },
            };
            var kst = new GUIStyle(label) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold, normal = { textColor = Cyan } };
            for (int i = 0; i < keys.GetLength(0); i++, y += 30f)
            {
                Write(new Rect(x, y, 230f, 28f), keys[i, 0], kst);
                Write(new Rect(x + 250f, y, 420f, 28f), keys[i, 1], new GUIStyle(label) { alignment = TextAnchor.MiddleLeft });
            }
            if (Button(new Rect(w / 2f - 110f, y + 30f, 220f, 44f), "Retour")) screen = back;
        }

        // --- options -------------------------------------------------------------------------

        void CloseOptions() { GameSettings.Save(); dragging = 0; screen = back; }

        /// <summary>Des boutons côte à côte, un seul allumé.</summary>
        void Choice(Rect r, string[] names, int current, System.Action<int> set)
        {
            float cw = r.width / names.Length;
            for (int i = 0; i < names.Length; i++)
                if (Button(new Rect(r.x + i * cw, r.y, cw - 6f, r.height), names[i], true, i == current)) set(i);
        }

        static readonly string[] DifficultyNames = { "Facile", "Normal", "Difficile" };

        void DifficultyChoice(Rect r) => Choice(r, DifficultyNames, (int)GameSettings.Difficulty, i => GameSettings.Difficulty = (Difficulty)i);

        static string DifficultyHint() => GameSettings.Difficulty switch
        {
            Difficulty.Easy => "Coups moins forts, monstres moins résistants, plus de munitions.",
            Difficulty.Hard => "Coups plus forts, monstres plus résistants, moins de munitions.",
            _ => "Le jeu tel qu'il a été réglé.",
        };

        /// <summary>Un curseur : clic ou glisser. « id » le distingue des autres pendant qu'on le tient.</summary>
        float Slider(Rect r, int id, float value, float min, float max)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && r.Contains(e.mousePosition)) { dragging = id; e.Use(); value = At(e.mousePosition.x); }
            else if (e.type == EventType.MouseDrag && dragging == id) { e.Use(); value = At(e.mousePosition.x); }
            else if (e.rawType == EventType.MouseUp && dragging == id) dragging = 0;
            float At(float x) => Mathf.Lerp(min, max, Mathf.InverseLerp(r.x + 8f, r.xMax - 8f, x));
            float k = Mathf.InverseLerp(min, max, value), px = Mathf.Lerp(r.x + 8f, r.xMax - 8f, k);
            Tint(new Rect(r.x, r.center.y - 3f, r.width, 6f), Texture2D.whiteTexture, new Color(1f, 1f, 1f, 0.15f));
            Tint(new Rect(r.x, r.center.y - 3f, px - r.x, 6f), Texture2D.whiteTexture, Cyan);
            Tint(new Rect(px - 6f, r.center.y - 11f, 12f, 22f), Texture2D.whiteTexture, dragging == id ? Color.white : Bone);
            return value;
        }

        void OptionsScreen(float w, float h)
        {
            // en pause, le fond reste léger : on voit l'effet de la luminosité
            if (back == Screen.Title) Cover(art ? art.titleBackground : null, 0.25f);
            float pw = Mathf.Min(720f, w - 40f), x = w / 2f - pw / 2f, y = Mathf.Max(20f, h / 2f - 290f);
            GUI.DrawTexture(new Rect(x - 30f, y - 16f, pw + 60f, 590f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0f, 0f, 0f, 0.82f), 0, 6f);
            Write(new Rect(x, y, pw, 40f), "OPTIONS", new GUIStyle(title) { fontSize = 24, alignment = TextAnchor.MiddleCenter });
            y += 62f;
            const float row = 58f, left = 230f;
            var name = new GUIStyle(label) { alignment = TextAnchor.MiddleLeft };
            var value = new GUIStyle(name) { alignment = TextAnchor.MiddleRight, normal = { textColor = Cyan } };
            Rect Line(string text)
            {
                Write(new Rect(x, y, left - 10f, 40f), text, name);
                var r = new Rect(x + left, y, pw - left, 40f);
                y += row;
                return r;
            }
            void Bar(string text, int id, float current, float min, float max, System.Func<float, string> show, System.Action<float> set)
            {
                var r = Line(text);
                float v = Slider(new Rect(r.x, r.y, r.width - 80f, r.height), id, current, min, max);
                if (!Mathf.Approximately(v, current)) set(v);
                Write(new Rect(r.xMax - 74f, r.y, 74f, r.height), show(v), value);
            }
            Choice(Line("Langue"), Loc.Names, (int)GameSettings.Language, i => GameSettings.Language = (Language)i);
            DifficultyChoice(Line("Difficulté"));
            Write(new Rect(x + left, y - 16f, pw - left, 24f), DifficultyHint(), small);
            y += 14f;
            Bar("Volume", 1, GameSettings.Volume, 0f, 1f, v => Mathf.RoundToInt(v * 100f) + " %", v => GameSettings.Volume = v);
            Bar("Sensibilité de la souris", 2, GameSettings.Sensitivity, 0.2f, 3f, v => "× " + v.ToString("0.0"), v => GameSettings.Sensitivity = v);
            Bar("Luminosité", 3, GameSettings.Brightness, GameSettings.MinBrightness, GameSettings.MaxBrightness, v => v.ToString("+0.0;-0.0;0"), v => GameSettings.Brightness = v);
            Choice(Line("Axe vertical"), new[] { "Normal", "Inversé" }, GameSettings.InvertY ? 1 : 0, i => GameSettings.InvertY = i == 1);
            y += 8f;
            if (Button(new Rect(x, y, 240f, 44f), "Valeurs par défaut"))
            { GameSettings.Volume = 1f; GameSettings.Sensitivity = 1f; GameSettings.Brightness = 0f; GameSettings.InvertY = false; }
            if (Button(new Rect(x + pw - 240f, y, 240f, 44f), "Retour")) CloseOptions();
        }

        // --- objectif et journal ---------------------------------------------------------------

        void ObjectiveBanner(float h)
        {
            if (objectiveT <= 0f || string.IsNullOrEmpty(objective) || Boss.Active) return;
            float a = Mathf.Clamp01(objectiveT) * Mathf.Clamp01((7f - objectiveT) * 2f);
            var old = GUI.color; GUI.color = new Color(1f, 1f, 1f, a);
            float tw = 420f, th = label.CalcHeight(new GUIContent(objective), tw);
            var r = new Rect(28f, h * 0.12f, tw + 84f, th + 44f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0f, 0f, 0f, 0.5f * a), 0, 6f);
            if (art && art.objective) GUI.DrawTexture(new Rect(r.x + 12f, r.y + 12f, 44f, 44f), art.objective, ScaleMode.ScaleToFit);
            Write(new Rect(r.x + 70f, r.y + 8f, tw, 22f), "OBJECTIF", new GUIStyle(title) { fontSize = 13 });
            Write(new Rect(r.x + 70f, r.y + 30f, tw, th + 4f), objective, label);
            GUI.color = old;
        }

        void CloseDocument()
        {
            if (fromJournal) { fromJournal = false; screen = Screen.Journal; } else Close();
        }

        /// <summary>L'objectif, les pistes ouvertes, et tous les documents déjà lus : un clic pour les relire.</summary>
        void JournalScreen(float w, float h)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.03f, 0.025f, 0.02f, 0.9f), 0, 0);
            float pw = Mathf.Min(1040f, w - 60f), x = w / 2f - pw / 2f, y = h * 0.08f, lw = pw * 0.4f;
            var head = new GUIStyle(title) { fontSize = 15 };
            Write(new Rect(x, y, pw, 40f), "JOURNAL", new GUIStyle(title) { fontSize = 24 });
            y += 60f;
            float ly = y;
            Write(new Rect(x, ly, lw, 24f), "OBJECTIF", head); ly += 28f;
            var goal = Objectives.Current(gm);
            float gh = label.CalcHeight(new GUIContent(goal), lw - 30f);
            Write(new Rect(x, ly, lw - 30f, gh + 4f), goal, label); ly += gh + 28f;
            var leads = Objectives.Leads(gm);
            if (leads.Count > 0)
            {
                Write(new Rect(x, ly, lw, 24f), "PISTES", head); ly += 28f;
                foreach (var l in leads)
                {
                    var line = "– " + l;
                    float lh = label.CalcHeight(new GUIContent(line), lw - 30f);
                    Write(new Rect(x, ly, lw - 30f, lh + 4f), line, label); ly += lh + 8f;
                }
            }
            float dx = x + lw, dw = pw - lw, dy = y + 28f, bottom = h - 90f;
            Write(new Rect(dx, y, dw, 24f), "DOCUMENTS LUS", head);
            var docs = gm.ReadDocuments();
            if (docs.Count == 0) Write(new Rect(dx, dy, dw, 30f), "Rien pour l'instant.", small);
            // autant de colonnes qu'il en faut pour que tout tienne à l'écran
            int rows = Mathf.Max(1, Mathf.FloorToInt((bottom - dy) / 48f)), cols = Mathf.Max(1, Mathf.CeilToInt(docs.Count / (float)rows));
            float cw = dw / cols;
            for (int i = 0; i < docs.Count; i++)
                if (Button(new Rect(dx + i / rows * cw, dy + i % rows * 48f, cw - 8f, 40f), gm.Format(docs[i].title)))
                { doc = docs[i]; fromJournal = true; screen = Screen.Document; return; }
            if (Button(new Rect(x + pw - 200f, h - 70f, 200f, 42f), "Fermer (J)")) Close();
        }

        // --- inventaire et rangements --------------------------------------------------------

        void InventoryScreen(float w, float h, ItemContainer other)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.03f, 0.025f, 0.02f, 0.88f), 0, 0);
            var inv = player.Inventory.Bag;
            float cell = 104f, gap = 8f;
            float gridW = 4 * cell + 3 * gap;
            float statusW = 300f, storeW = other != null ? 4 * 70f + 3 * 6f : 0f;
            float total = gridW + statusW + 40f + (other != null ? storeW + 40f : 0f);
            float x = (w - total) / 2f, top = h * 0.14f;

            // rangement (malle ou coffre)
            if (other != null)
            {
                var ic = art ? (other.id == "coffre" ? art.trunk : art.chest) : null;
                if (ic) GUI.DrawTexture(new Rect(x, top - 6f, 44f * ic.width / ic.height, 44f), ic);
                float tx = x + (ic ? 44f * ic.width / ic.height + 10f : 0f);
                Write(new Rect(tx, top - 8f, storeW, 26f), Loc.T(other.displayName).ToUpperInvariant(), new GUIStyle(title) { fontSize = 15 });
                int used = 0; for (int i = 0; i < other.Capacity; i++) if (!other[i].IsEmpty) used++;
                Write(new Rect(tx, top + 14f, storeW, 22f), Loc.F("{0} / {1} places", used, other.Capacity), small);
                if (Button(new Rect(x + storeW - 90f, top + 14f, 90f, 28f), "Trier", used > 1)) SortBag(other);
                SlotGrid(other, new Rect(x, top + 50f, storeW, h * 0.7f), 4, 70f, 6f, false);
                x += storeW + 40f;
            }

            // état
            if (art && art.ecg) GUI.DrawTexture(new Rect(x, top - 4f, 30f * art.ecg.width / art.ecg.height, 30f), art.ecg);
            Write(new Rect(x + 60f, top - 6f, 200f, 30f), "ÉTAT", new GUIStyle(title) { fontSize = 15 });
            var hp = player.Health;
            string state = hp ? hp.State : "Bien";
            var stateColor = state == "Bien" ? HeartMonitor.Green : state == "Attention" ? Amber : Red;
            Monitor(new Rect(x, top + 32f, statusW - 20f, 130f), stateColor, state);
            if (player.Weapon)
                Write(new Rect(x, top + 170f, statusW, 24f), Loc.F(player.Weapon.Shotgun ? "Fusil à pompe : {0} / {1} · réserve {2}" : "Pistolet : {0} / {1} · réserve {2}", player.Weapon.Loaded, player.Weapon.Capacity, player.Weapon.Reserve), small);
            if (player.Lamp)
                Write(new Rect(x, top + 194f, statusW, 24f), Loc.F(player.Lamp.IsOn ? "Lampe : {0} %" : "Lampe : {0} % (éteinte)", Mathf.CeilToInt(player.Lamp.Charge01 * 100)), small);
            Write(new Rect(x, top + 232f, statusW, 24f), "OBJECTIF", new GUIStyle(title) { fontSize = 15 });
            Write(new Rect(x, top + 258f, statusW - 20f, 80f), Objectives.Current(gm), new GUIStyle(label) { fontSize = 15 });
            if (Button(new Rect(x, top + 344f, statusW - 20f, 40f), "Journal (J)")) { Open(Screen.Journal); return; }
            if (Button(new Rect(x, top + 392f, statusW - 20f, 40f), "Carte (M)", LevelMap.Instance)) { OpenMap(); return; }
            x += statusW + 40f;

            // sac
            Write(new Rect(x, top - 6f, gridW, 30f), "INVENTAIRE", new GUIStyle(title) { fontSize = 15 });
            if (Button(new Rect(x + gridW - 110f, top - 8f, 110f, 30f), "Trier (T)")) SortBag(inv);
            var gridRect = new Rect(x, top + 30f, gridW, Mathf.CeilToInt(inv.Capacity / 4f) * (cell + gap) - gap);
            SlotGrid(inv, gridRect, 4, cell, gap, true, other);
            float y = gridRect.yMax + 16f;
            string text = detail;
            if (text == null && selected >= 0 && !inv[selected].IsEmpty)
                text = $"<b>{gm.Format(inv[selected].item.displayName)}</b>\n{gm.Format(inv[selected].item.description)}";
            bool take = other != null && stored >= 0 && !other[stored].IsEmpty;
            if (text == null && take)
                text = $"<b>{gm.Format(other[stored].item.displayName)}</b>\n{gm.Format(other[stored].item.description)}";
            if (!string.IsNullOrEmpty(text)) Write(new Rect(x, y, gridW, 90f), text, label);
            else if (other != null) Write(new Rect(x, y, gridW, 90f), "Un clic : lire. Double clic ou X : prendre ou ranger.", small);
            y += 100f;

            // actions
            bool has = selected >= 0 && !inv[selected].IsEmpty;
            var sl = has ? inv[selected] : default;
            float bx = x, bw = other != null ? (gridW - 24f) / 4f : 128f;
            if (Button(new Rect(bx, y, bw, 40f), has && sl.item.use == ItemUse.Weapon ? "Prendre en main" : "Utiliser",
                has && sl.item.use != ItemUse.None && (sl.item.use != ItemUse.Weapon || player.Weapon && player.Weapon.CanEquip(sl.item)))) Use(selected);
            bx += bw + 8f;
            if (Button(new Rect(bx, y, bw, 40f), "Combiner (C)", has, combineFrom >= 0)) StartCombine();
            bx += bw + 8f;
            if (other != null)
            {
                if (take ? Button(new Rect(bx, y, bw, 40f), "Prendre (X)") : Button(new Rect(bx, y, bw, 40f), "Ranger (X)", has)) Transfer(other);
                bx += bw + 8f;
            }
            if (Button(new Rect(bx, y, bw, 40f), "Jeter", has && player.Inventory.CanDiscard(selected)))
            { player.Inventory.Discard(selected); selected = -1; detail = null; }
            if (Button(new Rect(x + gridW - 150f, y + 52f, 150f, 40f), "Fermer (Tab)")) Close();

            var e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.T) { SortBag(inv); e.Use(); }
                else if (e.keyCode == KeyCode.C && has) { StartCombine(); e.Use(); }
                else if (e.keyCode == KeyCode.X && other != null && (has || take)) { Transfer(other); e.Use(); }
            }
        }

        /// <summary>Range les cases ; plus rien n'est choisi, puisque les objets ont changé de place.</summary>
        void SortBag(ItemContainer c)
        {
            c.Sort();
            selected = stored = combineFrom = clickedSlot = -1; detail = null;
        }

        void StartCombine()
        {
            combineFrom = selected;
            detail = "Combiner avec… (choisissez une autre case)";
        }

        /// <summary>L'objet choisi change de côté : du rangement vers le sac, ou du sac vers le rangement.</summary>
        void Transfer(ItemContainer other)
        {
            var bag = player.Inventory.Bag;
            bool take = stored >= 0;
            var from = take ? other : bag;
            int slot = take ? stored : selected;
            if (slot < 0 || from[slot].IsEmpty) return;
            int moved = from.MoveTo(slot, take ? bag : other);
            combineFrom = clickedSlot = -1;
            detail = from[slot].IsEmpty ? null : take ? "Inventaire plein." : moved > 0 ? "Plus assez de place : une partie seulement est rangée." : "Plus de place ici.";
            if (from[slot].IsEmpty) selected = stored = -1;
        }

        /// <summary>
        /// Un clic sur une case, rangement ouvert. Le premier choisit l'objet et affiche ce que c'est ;
        /// le second, sur la même case et aussitôt après, le fait changer de côté.
        /// </summary>
        public void ClickSlot(ItemContainer c, int i, ItemContainer other, float now)
        {
            bool bag = c == player.Inventory.Bag;
            bool twice = clickedIn == c && clickedSlot == i && now - clickedAt <= DoubleClick;
            clickedIn = c; clickedSlot = i; clickedAt = now;
            selected = stored = -1; detail = null;
            if (c[i].IsEmpty) { clickedSlot = -1; return; }
            if (bag) selected = i; else stored = i;
            if (twice) Transfer(other);
        }

        /// <summary>L'objet choisi à l'écran, dans le sac ou le rangement.</summary>
        public ItemDefinition Chosen => stored >= 0 && storage != null ? storage[stored].item : selected >= 0 ? player.Inventory.Bag[selected].item : null;

        void SlotGrid(ItemContainer c, Rect area, int cols, float cell, float gap, bool isBag, ItemContainer other = null)
        {
            for (int i = 0; i < c.Capacity; i++)
            {
                var r = new Rect(area.x + (i % cols) * (cell + gap), area.y + (i / cols) * (cell + gap), cell, cell);
                var s = c[i];
                bool sel = i == (isBag ? selected : stored), comb = isBag && i == combineFrom;
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.06f, 0.05f, 0.045f, 0.55f), 0, 0);
                if (art) Draw(r, comb ? art.slotCombine : sel ? art.slotSelected : art.slot, s.IsEmpty ? 0.55f : 1f);
                if (!s.IsEmpty)
                {
                    float isz = cell * 0.7f;
                    var ir = new Rect(r.center.x - isz / 2f, r.y + cell * 0.08f, isz, isz);
                    if (s.item.icon) GUI.DrawTexture(ir, s.item.icon.texture);
                    else Write(ir, s.item.Glyph, new GUIStyle(big) { alignment = TextAnchor.MiddleCenter, fontSize = (int)(cell * 0.35f) });
                    if (cell >= 90f) Write(new Rect(r.x + 4f, r.y, r.width - 8f, r.height - 6f), s.item.displayName, slotName);
                    if (s.item.maxStack > 1 || s.count > 1) Write(new Rect(r.x, r.y + 6f, r.width - 10f, 22f), "×" + s.count, slotCount);
                }
                if (!GUI.Button(r, GUIContent.none, GUIStyle.none)) continue;
                if (!isBag || other != null && combineFrom < 0) { combineFrom = -1; ClickSlot(c, i, isBag ? other : c, Time.unscaledTime); continue; }
                if (s.IsEmpty) { selected = -1; detail = null; continue; }
                if (combineFrom >= 0 && combineFrom != i)
                {
                    detail = gm.Format(player.Inventory.Combine(combineFrom, i, gm.recipes));
                    combineFrom = -1; selected = -1;
                }
                else { selected = i; combineFrom = -1; detail = null; }
            }
        }

        /// <summary>Le moniteur du héros : état, tracé du cœur, battements et oxygène. Vert, puis ambre, puis rouge.</summary>
        void Monitor(Rect r, Color c, string state)
        {
            var hp = player.Health;
            bool danger = state == "Danger";
            if (Event.current.type == EventType.Repaint) monitor.Tick(Time.unscaledTime, hp ? hp.Hp / hp.MaxHp : 1f, c);
            float beat = monitor.Beat;
            // le cadre de l'appareil, puis sa vitre
            GUI.DrawTexture(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.13f, 0.14f, 0.14f, 1f), 0, 8f);
            GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0f, 0.02f, 0.012f, 1f), 0, 4f);
            float side = 72f, head = 24f;
            if (monitor.Image) GUI.DrawTexture(new Rect(r.x, r.y + head, r.width - side, r.height - head), monitor.Image);
            // bandeau : l'état, qui clignote en cas de danger
            float blink = danger ? 0.45f + 0.55f * Mathf.PingPong(Time.unscaledTime * 2.4f, 1f) : 1f;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, head), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(c.r, c.g, c.b, 0.16f * blink), 0, 0);
            Write(new Rect(r.x + 8f, r.y, r.width * 0.6f, head), Loc.T(state).ToUpperInvariant(),
                new GUIStyle(big) { fontSize = 18, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(c.r, c.g, c.b, blink) } });
            // chiffres, à droite
            float nx = r.xMax - side + 6f, nw = side - 12f;
            var line = new Color(c.r, c.g, c.b, 0.25f);
            Tint(new Rect(r.xMax - side, r.y + head, 1f, r.height - head), Texture2D.whiteTexture, line);
            Figure(new Rect(nx, r.y + head + 2f, nw, 62f), "FC", monitor.Bpm.ToString(), new Color(c.r, c.g, c.b, 0.72f + 0.28f * beat), 30);
            Heart(new Vector2(r.xMax - 14f, r.y + head + 13f), 9f + 4f * beat, new Color(c.r, c.g, c.b, 0.35f + 0.65f * beat));
            Figure(new Rect(nx, r.y + head + 60f, nw, 44f), "SpO₂", monitor.Oxygen + "%", new Color(0.25f, 0.85f, 1f, 0.95f), 20);
        }

        void Figure(Rect r, string name, string value, Color c, int size)
        {
            Write(new Rect(r.x, r.y, r.width, 18f), name, new GUIStyle(small) { fontSize = 12, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(c.r, c.g, c.b, 0.75f) } });
            Write(new Rect(r.x, r.y + 16f, r.width, size + 8f), value, new GUIStyle(big) { fontSize = size, alignment = TextAnchor.MiddleLeft, wordWrap = false, normal = { textColor = c } });
        }

        static Texture2D heartShape;
        /// <summary>Un petit cœur plein, dessiné une fois pour toutes.</summary>
        static void Heart(Vector2 at, float size, Color c)
        {
            if (!heartShape)
            {
                const int n = 48;
                heartShape = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n * 2.6f - 1.3f, v = (y + 0.5f) / n * 2.6f - 1.2f;
                        float k = u * u + v * v - 1f, f = k * k * k - u * u * v * v * v;
                        heartShape.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - f * 12f)));
                    }
                heartShape.Apply();
            }
            Tint(new Rect(at.x - size / 2f, at.y - size / 2f, size, size), heartShape, c);
        }

        void Use(int slot)
        {
            var s = player.Inventory.Bag[slot];
            switch (s.item.use)
            {
                case ItemUse.Heal:
                    if (player.Health.Hp >= player.Health.MaxHp) { detail = "Vous n'en avez pas besoin."; return; }
                    player.Inventory.Bag.RemoveAt(slot, 1);
                    player.Health.Heal(s.item.useAmount > 0f ? s.item.useAmount : gm.tuning ? gm.tuning.healAmount : 55f);
                    detail = "Ça va mieux.";
                    break;
                case ItemUse.Battery:
                    if (!player.Lamp) return;
                    player.Inventory.Bag.RemoveAt(slot, 1);
                    player.Lamp.Recharge(s.item.useAmount);
                    detail = "Lampe rechargée.";
                    break;
                case ItemUse.Ammo:
                    Close();
                    player.Weapon?.LoadWith(s.item);
                    return;
                case ItemUse.Weapon:
                    Close();
                    player.Weapon?.Equip(s.item);
                    return;
            }
            selected = -1;
        }

        // --- documents, pause, mort, chargement ------------------------------------------------

        /// <summary>
        /// Écrit un texte dans sa couleur, que la souris soit dessus ou non.
        /// GUI.Label, lui, passe au blanc au survol : une lettre devenait illisible sur son papier.
        /// </summary>
        static void Write(Rect r, string text, GUIStyle style)
        {
            if (Event.current.type == EventType.Repaint) style.Draw(r, Loc.T(text), false, false, false, false);
        }

        void DocumentScreen(float w, float h)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.8f), 0, 0);
            if (!doc) return;
            float pw = Mathf.Min(640f, w * 0.88f), ph = Mathf.Min(h * 0.8f, 800f);
            var r = new Rect(w / 2f - pw / 2f, h / 2f - ph / 2f - 10f, pw, ph);
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(-0.6f, r.center);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.85f, 0.81f, 0.72f, 1f), 0, 0);
            if (art) GUI.DrawTexture(r, art.paper, ScaleMode.StretchToFill);
            Write(new Rect(r.x + 64f, r.y + 56f, r.width - 128f, 30f), gm.Format(doc.title).ToUpperInvariant(), paperTitle);
            Write(new Rect(r.x + 64f, r.y + 96f, r.width - 128f, r.height - 150f), gm.Format(doc.text), paperText);
            GUI.matrix = m;
            Write(new Rect(0, r.yMax + 10f, w, 24f), fromJournal ? "Tab ou clic pour revenir au journal" : "Tab ou clic pour fermer", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
            if (Event.current.type == EventType.MouseDown) { CloseDocument(); Event.current.Use(); }
        }

        void KeypadScreen(float w, float h)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.75f), 0, 0);
            if (!keypad) { Close(); return; }
            const float k = 72f, g = 10f;
            float pw = 3 * k + 2 * g, x = w / 2f - pw / 2f, y = h * 0.2f;
            Write(new Rect(w / 2f - 300f, y - 44f, 600f, 30f), Loc.T(keypad.label).ToUpperInvariant(), new GUIStyle(title) { alignment = TextAnchor.MiddleCenter });
            GUI.DrawTexture(new Rect(x, y, pw, 64f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0f, 0.06f, 0.06f, 1f), 0, 4f);
            Write(new Rect(x, y, pw, 64f), Spaced(typed.PadRight(keypad.code.Length, '_')), new GUIStyle(big) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Cyan } });
            y += 64f + g;
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "OK" };
            for (int i = 0; i < keys.Length; i++)
                if (Button(new Rect(x + i % 3 * (k + g), y + i / 3 * (k + g), k, k), keys[i])) KeypadPress(keys[i]);
            if (screen == Screen.Keypad && Button(new Rect(x, y + 4 * (k + g) + 6f, pw, 42f), "Fermer")) Close();
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            // en AZERTY, les chiffres de la rangée du haut arrivent par leur position (Alpha0…9)
            if (e.keyCode is >= KeyCode.Alpha0 and <= KeyCode.Alpha9) { KeypadPress(((int)(e.keyCode - KeyCode.Alpha0)).ToString()); e.Use(); }
            else if (e.keyCode is >= KeyCode.Keypad0 and <= KeyCode.Keypad9) { KeypadPress(((int)(e.keyCode - KeyCode.Keypad0)).ToString()); e.Use(); }
            else if (e.keyCode == KeyCode.Backspace) { if (typed.Length > 0) typed = typed[..^1]; e.Use(); }
            else if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) { KeypadPress("OK"); e.Use(); }
        }

        void KeypadPress(string key)
        {
            if (!keypad || screen != Screen.Keypad) return;
            if (key == "C") { typed = ""; return; }
            if (key != "OK")
            {
                if (typed.Length < keypad.code.Length) { typed += key; keypad.Beep(); }
                return;
            }
            if (keypad.TryCode(typed)) Close(); else typed = "";
        }

        void LiftScreen(float w, float h)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.75f), 0, 0);
            if (!lift) { Close(); return; }
            float x = w / 2f - 160f, y = h * 0.3f;
            Write(new Rect(x, y - 50f, 320f, 34f), "MONTE-CHARGE", new GUIStyle(title) { alignment = TextAnchor.MiddleCenter });
            for (int i = lift.stops.Length - 1; i >= 0; i--, y += 58f)   // le plus haut en premier
                if (Button(new Rect(x, y, 320f, 48f), lift.stops[i].label, i != lift.here, i == lift.here))
                {
                    var l = lift; Close();
                    fade = 1.6f;
                    l.Go(i);
                    return;
                }
            if (Button(new Rect(x, y + 14f, 320f, 42f), "Annuler")) Close();
        }

        void EndScreen(float w, float h)
        {
            Cover(art ? art.endBackground : null, 0.7f, true);
            GUI.DrawTexture(new Rect(0, h * 0.4f, w, h * 0.6f), gradientUp);
            Write(new Rect(0, h * 0.3f, w, 60f), Spaced(endTitle.ToUpperInvariant()), new GUIStyle(big) { fontSize = 40, alignment = TextAnchor.MiddleCenter, wordWrap = false });
            Write(new Rect(w / 2f - 340f, h * 0.42f, 680f, 160f), endText, new GUIStyle(label) { alignment = TextAnchor.UpperCenter });
            var t = System.TimeSpan.FromSeconds(gm.PlayTime);
            Write(new Rect(0, h * 0.66f, w, 26f), Loc.F("Temps de jeu : {0}", $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"), new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
            if (Button(new Rect(w / 2f - 150f, h * 0.74f, 300f, 46f), "Retour au titre")) QuitToTitle();
        }

        void PauseScreen(float w, float h)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.8f), 0, 0);
            float x = w / 2f - 140f, y = h * 0.3f;
            Write(new Rect(0, y, w, 50f), "PAUSE", new GUIStyle(title) { fontSize = 28, alignment = TextAnchor.MiddleCenter });
            y += 80f;
            if (Button(new Rect(x, y, 280f, 46f), "Reprendre")) Close();
            y += 56f;
            if (Button(new Rect(x, y, 280f, 46f), "Carte", LevelMap.Instance)) { OpenMap(); return; }
            if (Button(new Rect(x, y + 56f, 280f, 46f), "Charger la sauvegarde", SaveSystem.Exists())) { Time.timeScale = 1f; gm.UiOpen = false; SaveSystem.Load(); }
            if (Button(new Rect(x, y + 112f, 280f, 46f), "Options")) { back = Screen.Pause; screen = Screen.Options; }
            if (Button(new Rect(x, y + 168f, 280f, 46f), "Commandes")) { back = Screen.Pause; screen = Screen.Keys; }
            if (Button(new Rect(x, y + 224f, 280f, 46f), "Quitter vers le titre")) QuitToTitle();
        }

        void DeadScreen(float w, float h)
        {
            Cover(art ? art.deathBackground : null);
            GUI.DrawTexture(new Rect(0, h * 0.5f, w, h * 0.5f), gradientUp);
            var st = new GUIStyle(label) { fontSize = 54, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            st.normal.textColor = new Color(0.69f, 0.09f, 0.09f);
            Write(new Rect(0, h * 0.34f, w, 70f), Spaced(gm.Format("VOUS ÊTES MORT{E}")), st);
            if (Button(new Rect(w / 2f - 150f, h * 0.55f, 300f, 46f), "Charger la sauvegarde", SaveSystem.Exists())) { gm.UiOpen = false; SaveSystem.Load(); }
            if (Button(new Rect(w / 2f - 150f, h * 0.55f + 56f, 300f, 46f), "Recommencer")) Restart();
        }

        void LoadingScreen(float w, float h)
        {
            var view = art ? art.loading : null;
            if (art && SaveSystem.Destination == "Clinique" && art.loadingClinic) view = art.loadingClinic;
            else if (art && SaveSystem.Arrival == "tunnel" && art.loadingDescent) view = art.loadingDescent;
            Cover(view);
            GUI.DrawTexture(new Rect(0, h * 0.6f, w, h * 0.4f), gradientUp);
            Write(new Rect(0, h * 0.86f, w, 30f), Spaced(Loc.T("CHARGEMENT…")), new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.6f, 0.72f, 0.75f) } });
        }

        static string Spaced(string s) => string.Join(" ", s.ToCharArray());

        void Restart()
        {
            gm.UiOpen = false;
            Time.timeScale = 1f;
            SaveSystem.RestartScene();
        }

        void QuitToTitle()
        {
            titleDone = false;
            gm.UiOpen = false;
            Time.timeScale = 1f;
            SaveSystem.ToTitle();
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
