using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Contrôle de la clinique en mode batch : joue toute la chaîne d'énigmes, du hall au monte-charge final,
    /// et vérifie que rien ne s'ouvre trop tôt, que chaque objet est accessible à pied et que chaque boss laisse son noyau.
    /// Photos et rapport dans Logs/Ashgrid/clinique_*. Code de sortie 0 si tout passe.
    /// Lancement : Unity -batchmode -projectPath … -executeMethod Ashgrid.EditorTools.ClinicCheck.RunBatch (sans -quit).
    /// </summary>
    [InitializeOnLoad]
    public static class ClinicCheck
    {
        const string Key = "ashgrid.cliniccheck";
        const string Out = "Logs/Ashgrid";
        static readonly StringBuilder report = new();
        static float deadline, wait;
        static int step = -1, failures;
        static bool ended;

        static ClinicCheck()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void RunBatch()
        {
            ShaderUtil.allowAsyncCompilation = false;
            Directory.CreateDirectory(Out);
            EditorSceneManager.OpenScene(ClinicBuilder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        static void Check(bool ok, string what)
        {
            if (!ok) failures++;
            report.AppendLine($"[{(ok ? "ok" : "ÉCHEC")}] {what}");
        }

        static T Find<T>(string name) where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include).FirstOrDefault(o => o.name.StartsWith(name));
        static Door DoorOf(string rooms) => Object.FindObjectsByType<Door>().FirstOrDefault(d => d.name.Contains(rooms));

        static void Tick()
        {
            if (deadline <= 0f) deadline = (float)EditorApplication.timeSinceStartup + 120f;
            if (EditorApplication.timeSinceStartup > deadline) { Check(false, $"délai dépassé à l'étape {step}"); Finish(); return; }
            var gm = GameManager.Instance;
            if (!EditorApplication.isPlaying || !gm || !gm.Player || Time.frameCount < 10 || Time.time < wait) return;
            try { Step(gm, gm.Player); }
            catch (System.Exception e) { Check(false, $"étape {step} : {e}"); Finish(); }
        }

        const float Up = ClinicBuilder.FloorGap, Down = -ClinicBuilder.FloorGap;

        static void Step(GameManager gm, Player p)
        {
            var core = DoorOf("Chambre de Mira / Hall");
            var consult = DoorOf("Consultations / Hall");
            var exam = DoorOf("Salle d'examen / Consultations");
            var morgue = DoorOf("Morgue / Hydrothérapie");
            var locker = DoorOf("Vestiaire stérile / Couloir");
            var theatre = DoorOf("Bloc opératoire / Vestiaire");
            var tech = DoorOf("Couloir du sous-sol / Local");
            p.Health.SetHp(p.Health.MaxHp);
            switch (step++)
            {
                case -1:   // les portes ne quittent le navmesh qu'à l'image suivante
                    foreach (var o in Object.FindObjectsByType<NavMeshObstacle>()) o.enabled = false;
                    wait = Time.time + 0.5f;
                    break;
                case 0:
                    var stuck = GlassLeft();
                    Check(stuck.Count == 0, $"les vitres suivent leur porte ({(stuck.Count == 0 ? "toutes" : string.Join(", ", stuck))})");
                    var picks = Object.FindObjectsByType<Pickup>();
                    Check(picks.All(k => k.TryGetComponent<Glint>(out var g) && g.Ready), $"les {picks.Length} objets à prendre ont leur éclat");
                    Check(picks.All(k => !k.InReach(k.FocusPosition + Vector3.right * 1.75f)), "aucun objet n'est proposé à 1,75 m");
                    Options(gm);
                    Chest(gm, p);
                    Map(gm, p);
                    gm.LevelEnded += (_, _) => ended = true;
                    p.Health.Hurt += amount => specialHp += amount;
                    p.Inventory.Bag.Clear();
                    Reach();
                    var doors = DoorCheck.Problems(out int swung);
                    Check(doors.Count == 0 && swung > 0, $"{swung} portes poussées des deux côtés s'ouvrent vers l'avant{string.Concat(doors.Select(x => "\n  " + x))}");
                    var lift = Object.FindObjectsByType<Lift>().First(l => l.here == 1);
                    lift.Go(2); Check(Mathf.Abs(p.transform.position.y - Up) < 1f, "le monte-charge monte à l'étage");
                    lift.Go(0); Check(Mathf.Abs(p.transform.position.y - Down) < 1f, "le monte-charge descend au sous-sol");
                    foreach (var (d, n) in new[] { (core, "noyaux"), (consult, "consultations"), (morgue, "morgue"), (locker, "vestiaire"), (theatre, "bloc"), (tech, "local technique") })
                    {
                        d.Interact(p);
                        Check(!d.IsOpen, $"porte {n} fermée au départ");
                    }
                    Check(Objectives.Leads(gm).Count == 5, $"chaque porte essayée devient une piste ({Objectives.Leads(gm).Count} sur 5)");
                    break;
                case 1:
                    if (!Application.isBatchMode) { step = 1; if (Screens(gm, p)) Finish(); break; }   // ScreensWindow : les menus seulement
                    if (!BehindDoor(consult, p)) { step = 1; break; }
                    if (gunStep == 0)
                    {
                        Take(p, "cons_key"); consult.Interact(p);
                        Check(consult.IsOpen, "la clé ouvre les consultations");
                        Take(p, "valve_wheel");
                    }
                    if (!Shotgun(gm, p)) { step = 1; break; }
                    Enter(p, new Vector3(3.2f, 0f, 19.6f));
                    break;
                case 2:
                    if (!charged) { charged = Special("Le Brancardier", p); step = 2; break; }
                    if (!Blasts("Le Brancardier", p)) { step = 2; break; }
                    Fight("Le Brancardier", p, exam);
                    break;
                case 3:
                    if (!WalkOver("Le Brancardier", p)) { step = 3; break; }
                    if (!Bleeds("Le Brancardier")) { step = 3; walked = true; break; }
                    Looted(p, "core_ash");
                    Take(p, "valve_stem");
                    int a = Slot(p, "valve_wheel"), b = Slot(p, "valve_stem");
                    p.Inventory.Combine(a, b, gm.recipes);
                    Check(Slot(p, "valve") >= 0, "volant + axe = volant monté");
                    var valve = Find<ItemSocket>("Vanne");
                    var vat = valve.transform.position;
                    LitPhoto("vanne_vide", vat + new Vector3(-0.7f, 0.5f, -1.4f), vat);
                    Check(!Interactor.Hidden(vat + new Vector3(0f, 0f, -1.2f), valve, null, ~0), "la vanne est proposée de face");
                    valve.Interact(p);
                    LitPhoto("vanne_posee", vat + new Vector3(-0.7f, 0.5f, -1.4f), vat);
                    morgue.Interact(p);
                    Check(morgue.IsOpen, "la vanne libère la morgue");
                    Enter(p, new Vector3(18.2f, Down, 19.6f));
                    break;
                case 4:
                    if (!Special("La Couveuse", p)) { step = 4; break; }
                    Fight("La Couveuse", p, morgue);
                    break;
                case 5:
                    Looted(p, "core_silence");
                    Take(p, "tech_key"); tech.Interact(p);
                    Check(tech.IsOpen, "la clé ouvre le local technique");
                    var pad = Find<KeypadLock>("Digicode");
                    var kat = pad.transform.position;
                    LitPhoto("digicode", kat + new Vector3(-0.25f, 0.1f, -0.65f), kat);
                    Check(!Interactor.Hidden(kat + new Vector3(0f, -0.2f, -1f), pad, null, ~0), "le digicode est proposé de face");
                    Labels();
                    Check(!pad.TryCode("0000"), "mauvais code refusé");
                    Check(pad.TryCode(ClinicData.LockerCode), "bon code accepté");
                    locker.Interact(p);
                    Check(locker.IsOpen, "le code ouvre le vestiaire");
                    Press(p, "lumiere");
                    Check(p.Health.Hp < p.Health.MaxHp, "une erreur de séquence blesse");
                    foreach (var id in ClinicData.BreakerOrder) Press(p, id);
                    Check(PowerGrid.IsOn("bloc"), "la bonne séquence alimente le bloc");
                    theatre.Interact(p);
                    Check(theatre.IsOpen, "le bloc s'ouvre");
                    Enter(p, new Vector3(15.6f, Up, 19.4f));
                    break;
                case 6:
                    if (!Circle("Le Chirurgien", p)) { step = 6; break; }
                    var vane = Find<EnemyBrain>("Le Chirurgien");
                    float hp = vane.Hp;
                    Hit(vane, 50f);
                    Check(Mathf.Approximately(vane.Hp, hp), "le Chirurgien est protégé par ses relais");
                    foreach (var r in Object.FindObjectsByType<ShieldRelay>()) r.Interact(p);
                    wait = Time.time + 0.3f;
                    break;
                case 7:
                    if (!Special("Le Chirurgien", p)) { step = 7; break; }
                    Fight("Le Chirurgien", p, theatre);
                    break;
                case 8:
                    Looted(p, "core_storm");
                    foreach (var s in Object.FindObjectsByType<ItemSocket>().Where(s => s.name.StartsWith("Socle"))) s.Interact(p);
                    Check(core.IsOpen, "les trois noyaux ouvrent la porte");
                    Check(Objectives.Leads(gm).Count == 0, "plus aucune piste ouverte à la fin");
                    wait = Time.time + 1.5f;
                    break;
                case 9:
                    var next = Object.FindObjectsByType<SceneExit>().First(x => x.targetScene == "Sanatorium");
                    Check(Application.CanStreamedLevelBeLoaded(next.targetScene) && next.targetSpawn == "tunnel", "le monte-charge mène au sanatorium");
                    Finish();
                    break;
            }
        }

        /// <summary>La malle : un clic choisit et montre l'objet, un second aussitôt le fait changer de côté, dans les deux sens.</summary>
        static void Chest(GameManager gm, Player p)
        {
            var hud = Object.FindAnyObjectByType<HudGui>();
            var box = gm.Storage("malle"); var bag = p.Inventory.Bag;
            var heal = gm.items.Get("heal");
            bag.Clear(); box.Clear(); box.Add(heal, 1);
            gm.OpenStorage("malle");
            hud.ClickSlot(box, 0, box, 10f);
            Check(hud.Chosen == heal && !box[0].IsEmpty && bag[0].IsEmpty, "malle : un clic choisit l'objet sans le prendre");
            hud.ClickSlot(box, 0, box, 11f);
            Check(!box[0].IsEmpty, "malle : deux clics espacés ne prennent rien");
            hud.ClickSlot(box, 0, box, 11.2f);
            Check(box[0].IsEmpty && !bag[0].IsEmpty, "malle : un double clic prend l'objet");
            hud.ClickSlot(bag, 0, box, 12f);
            Check(hud.Chosen == heal && !bag[0].IsEmpty, "sac : un clic choisit l'objet sans le ranger");
            hud.ClickSlot(bag, 0, box, 12.2f);
            Check(bag[0].IsEmpty && !box[0].IsEmpty, "sac : un double clic range l'objet");
            box.Clear(); bag.Clear();
            // le tri : armes, munitions, soins, matériaux, énigmes ; les petits tas se regroupent, rien ne se perd
            foreach (var (id, n) in new[] { ("fuse", 1), ("ammo", 5), ("alcohol", 1), ("pistol", 1), ("heal", 1), ("shell", 3), ("bandage", 1) }) bag.Add(gm.items.Get(id), n);
            bag.RemoveAt(2, 1); bag.Add(gm.items.Get("battery"), 1);
            int had = bag.Stacks().Sum(s => s.count);
            bag.Sort();
            var order = bag.Stacks().Select(s => s.item.id).ToArray();
            Check(bag.Stacks().Sum(s => s.count) == had && order[0] == "pistol" && order[^1] == "fuse" && System.Array.IndexOf(order, "ammo") < System.Array.IndexOf(order, "heal") && !bag[order.Length - 1].IsEmpty, $"tri de l'inventaire : {string.Join(", ", order)}");
            bag.Clear();
            hud.CloseScreen();
        }

        static int screenStep;

        /// <summary>À lancer sans -batchmode (sans fenêtre, Unity ne dessine pas les menus) : photographie les écrans, puis quitte.</summary>
        public static void ScreensWindow()
        {
            var game = EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));
            game.maximized = true; game.Focus();
            RunBatch();
        }

        /// <summary>Les écrans tels que le joueur les voit : carte de chaque étage, malle, inventaire (clinique_ecran_*.png).</summary>
        static bool Screens(GameManager gm, Player p)
        {
            var names = new[] { "carte", "malle", "inventaire", "vers_clinique", "vers_sanatorium" };
            if (HudGui.Shot)
            {
                if (!HudGui.ShotDone) { if (--shotWait >= 0) return false; Check(false, "écran jamais dessiné"); return true; }
                var rt = HudGui.Shot; var old = RenderTexture.active; RenderTexture.active = rt;
                var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply(); RenderTexture.active = old;
                File.WriteAllBytes($"{Out}/clinique_ecran_{names[screenStep]}.png", img.EncodeToPNG());
                HudGui.Shot = null; Travelling(false, null, null); Object.FindAnyObjectByType<HudGui>().CloseScreen();
                report.AppendLine($"[info] écran photographié : {names[screenStep]}");
                if (++screenStep >= names.Length) return true;
            }
            var heal = gm.items.Get("heal");
            if (screenStep == 0) { p.Teleport(new Vector3(16.25f, 0f, 5f), 0f); Physics.SyncTransforms(); gm.OpenMap(); }
            else if (screenStep >= 3) Travelling(true, screenStep == 3 ? "Clinique" : "Sanatorium", screenStep == 3 ? "entree" : "tunnel");
            else
            {
                p.Health.SetHp(p.Health.MaxHp);
                p.Inventory.Add(heal, 1); gm.Storage("malle").Add(heal, 1);
                gm.OpenStorage("malle");
                Object.FindAnyObjectByType<HudGui>().ClickSlot(screenStep == 1 ? gm.Storage("malle") : p.Inventory.Bag, 0, gm.Storage("malle"), 50f + screenStep);
            }
            HudGui.ShotDone = false; shotWait = 400;
            HudGui.Shot = new RenderTexture(UnityEngine.Screen.width, UnityEngine.Screen.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            return false;
        }
        static int shotWait;

        /// <summary>Fait croire qu'un niveau se charge, pour voir l'écran qui s'affiche alors.</summary>
        static void Travelling(bool on, string scene, string spawn)
        {
            foreach (var (name, value) in new (string, object)[] { ("Loading", on), ("Destination", scene), ("Arrival", spawn) }) typeof(SaveSystem).GetProperty(name).GetSetMethod(true).Invoke(null, new[] { value });
        }

        /// <summary>La carte : chaque objet et chaque énigme dans une pièce, les pièces vues se colorent, la carte murale montre le reste.</summary>
        static void Map(GameManager gm, Player p)
        {
            var map = LevelMap.Instance;
            Check(map && map.floors.Length == 3, "la carte a trois étages");
            int things = Object.FindObjectsByType<Pickup>().Length + Object.FindObjectsByType<DocumentNote>().Length + Object.FindObjectsByType<ItemSocket>().Length + 4 + Object.FindObjectsByType<Boss>().Length;
            int marks = map.marks.Count(m => !m.Fixed);
            Check(marks >= things - 3, $"tout est placé sur la carte ({marks} repères)");
            Check(map.floors.All(f => f.rooms.All(r => f.rows.Any(row => row.Contains(r.key)))), "chaque pièce nommée existe sur le plan");
            Check(!map.HasPlan && map.StateOf(2, 'J') == LevelMap.State.Hidden, "le bureau, jamais visité, est caché");
            Object.FindAnyObjectByType<WallMap>().Interact(p);
            Object.FindAnyObjectByType<HudGui>().CloseScreen();
            Check(map.HasPlan && !Object.FindAnyObjectByType<WallMap>(), "la carte du mur se prend, et disparaît du mur");
            gm.Flags.Set("piece:Clinique:1:T");
            Check(map.StateOf(1, 'T') == LevelMap.State.Open && map.Left(1, 'T') == 2, $"toilettes : 2 objets à trouver ({map.Left(1, 'T')})");
            foreach (var pk in Object.FindObjectsByType<Pickup>().Where(k => map.Locate(k.transform.position, out int f, out _, out char room) && f == 1 && room == 'T').ToArray()) pk.Interact(p);
            Check(map.StateOf(1, 'T') == LevelMap.State.Done, "une fois vidée, la pièce est marquée terminée");
            foreach (var k in "AXKD") gm.Flags.Set("piece:Clinique:1:" + k);
            p.Inventory.Bag.Clear();
        }

        static bool walked, glinted;

        static void LitPhoto(string name, Vector3 from, Vector3 to)
        {
            var l = new GameObject("Lampe photo").AddComponent<Light>();
            l.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
            l.type = LightType.Point; l.lightUnit = UnityEngine.Rendering.LightUnit.Candela; l.intensity = 14f; l.range = 6f; l.shadows = LightShadows.None;
            l.transform.position = from + Vector3.up * 0.4f;
            Photo(name, from, to);
            Object.DestroyImmediate(l.gameObject);
        }

        /// <summary>Les étiquettes du sous-sol se lisent de face et ne traversent pas les murs. L'écriture d'Unity sert de témoin : elle, on la voit.</summary>
        static void Labels()
        {
            var all = Object.FindObjectsByType<TextMesh>();
            var cam = new GameObject("Photo").AddComponent<Camera>();
            cam.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
            cam.fieldOfView = 65f; cam.nearClipPlane = 0.05f; cam.enabled = false;
            int Pink(Vector3 from)
            {
                cam.transform.position = from; cam.transform.LookAt(all[0].transform.position);
                return PackPreview.Grab(cam, 960, 540).GetPixels32().Count(c => c.r > c.g + 50 && c.b > c.g + 50);
            }
            LitPhoto("disjoncteurs", all[0].transform.position + new Vector3(-0.6f, 0.2f, 2f), all[0].transform.position + Vector3.left * 0.6f);
            var before = all.Select(m => (m.color, m.GetComponent<MeshRenderer>().sharedMaterial)).ToArray();
            foreach (var m in all) m.color = Color.magenta;
            var far = new[] { new Vector3(18.2f, Down + 1.6f, 19.6f), new Vector3(17f, Down + 1.6f, 14.6f), new Vector3(16f, Down + 1.6f, 8f) };
            int front = Pink(all[0].transform.position + Vector3.forward * 1.8f), through = far.Sum(Pink);
            foreach (var m in all) m.GetComponent<MeshRenderer>().sharedMaterial = m.font.material;
            int old = far.Sum(Pink);
            for (int i = 0; i < all.Length; i++) { all[i].color = before[i].color; all[i].GetComponent<MeshRenderer>().sharedMaterial = before[i].sharedMaterial; }
            Object.DestroyImmediate(cam.gameObject);
            Check(front > 200 && through == 0 && old > 0, $"les {all.Length} étiquettes ne traversent plus les murs (points visibles : {front} de face, {through} à travers les murs, {old} avec l'ancienne écriture)");
        }

        static float bledAt = -1f, bledWidth;

        /// <summary>Le sang coule du corps, doucement : la flaque grandit, puis elle est photographiée.</summary>
        static bool Bleeds(string name)
        {
            var b = Find<EnemyBrain>(name).Blood;
            if (bledAt < 0f)
            {
                bledAt = Time.time; bledWidth = b ? b.Width : 0f;
                Check(b && b.Grown < 0.6f, $"{name} : du sang commence à couler ({bledWidth:0.00} m)");
                if (!b) return true;
                var e = Find<EnemyBrain>(name);
                report.AppendLine($"[info] sang : {b.transform.position:0.00} sur {b.Ground.name} ({b.Ground.transform.root.name}), corps {e.transform.position:0.00}, os {string.Join(" ", e.GetComponentsInChildren<Hitbox>().Select(h => $"{h.part}{h.transform.position:0.00}"))}, héros {Object.FindAnyObjectByType<Player>().transform.position:0.00}");
                LitPhoto("sang_debut", b.transform.position + new Vector3(1.0f, 1.7f, -1.2f), b.transform.position);
                var way = Object.FindObjectsByType<Door>().First(d => d.IsOpen && d.motion == Door.Motion.Swing);
                LitPhoto("porte_ouverte", way.FocusPosition + new Vector3(0.9f, 0.6f, -1.9f), way.FocusPosition);
                return false;
            }
            // un éclat, pris au plus fort
            var star = glinted ? null : Object.FindObjectsByType<Glint>().Select(g => g.transform.Find("Eclat")).FirstOrDefault(s => s && s.GetComponent<Renderer>().enabled && s.lossyScale.x > 0.13f);
            if (star)
            {
                glinted = true;
                report.AppendLine($"[info] éclat photographié : {star.parent.name}");
                var cam = Object.FindAnyObjectByType<Player>().Cam.Camera.transform.position;
                Photo("eclat", star.position + (cam - star.position).normalized * 1.6f, star.position);
            }
            if (Time.time - bledAt < 14f) return false;
            Check(glinted, "un objet a lancé son éclat près du héros");
            Check(b.Width > bledWidth * 1.3f, $"{name} : la flaque s'étend ({bledWidth:0.00} m, puis {b.Width:0.00} m)");
            LitPhoto("sang_fin", b.transform.position + new Vector3(1.0f, 1.7f, -1.2f), b.transform.position);
            return true;
        }

        /// <summary>Ce qui, dans un battant, est resté figé dans le décor : au jeu, il ne tournerait pas avec lui.</summary>
        public static System.Collections.Generic.List<string> GlassLeft() =>
            (from d in Object.FindObjectsByType<Door>()
             from leaf in new[] { d.leaf, d.leafB }
             where leaf
             from r in leaf.GetComponentsInChildren<MeshRenderer>(true)
             where r.gameObject.isStatic || r.isPartOfStaticBatch
             select $"{d.name}/{r.name}").ToList();

        /// <summary>Langues, journal et objectif.</summary>
        static void Options(GameManager gm)
        {
            foreach (var (lang, open, water) in new[] { (Language.English, "Open", "WATER"), (Language.Spanish, "Abrir", "AGUA"), (Language.French, "Ouvrir", "EAU") })
            {
                GameSettings.Language = lang;
                Check(Loc.T("Ouvrir") == open, $"{lang} : les textes sont traduits");
                Check(Object.FindObjectsByType<TextMesh>().Any(m => m.text == water), $"{lang} : les étiquettes des disjoncteurs suivent");
            }
            Check(Objectives.Current(gm) == "Explorer la clinique Corvane.", "premier objectif de la clinique");
            Check(gm.documents != null && gm.documents.Length > 10, "le journal connaît tous les documents");
            Check(gm.ReadDocuments().Count == 0, "journal vide au départ");
            gm.Flags.Set("lu:doc_18_6"); gm.Flags.Set("lu:clinique_bloc");
            Check(gm.ReadDocuments().Count == 2, "un document lu, même à l'autre niveau, se retrouve dans le journal");
        }

        static int doorStep;
        static float doorHp;
        static string doorSeen = "";
        static float doorUntil;

        /// <summary>Porte fermée entre un Grillé et le héros, à portée de bras : ni vu, ni entendu courir, ni touché. Un coup de feu, lui, s'entend.</summary>
        static bool BehindDoor(Door door, Player p)
        {
            if (doorStep >= 9) return true;
            var e = Find<EnemyBrain>("Grillé des consultations");
            var agent = e.GetComponent<NavMeshAgent>();
            int side = Mathf.Min(3, doorStep / 2);   // quatre essais : distances et décalages différents
            var mid = door.FocusPosition; mid.y = 0f;
            var into = e.transform.position - mid; into.y = 0f;
            if (doorStep == 0) doorIn = Mathf.Abs(into.x) > Mathf.Abs(into.z) ? new Vector3(Mathf.Sign(into.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(into.z));
            if (doorStep < 8 && doorStep % 2 == 0)
            {
                specialHp = 0f; doorSeen = "";
                var off = Vector3.Cross(Vector3.up, doorIn) * (side - 1.5f) * 0.25f;
                agent.Warp(mid + doorIn * (0.45f + 0.15f * side) + off);
                e.transform.rotation = Quaternion.LookRotation(-doorIn);
                p.Teleport(mid - doorIn * (0.5f + 0.1f * side) + off, Quaternion.LookRotation(doorIn).eulerAngles.y);
                doorUntil = Time.time + 2.2f;
                doorStep++;
                return false;
            }
            Noise.Emit(p.transform.position, 11f, p.gameObject);   // il court sur place
            if (!doorSeen.Contains(e.Current.ToString())) doorSeen += e.Current + " ";
            if (Time.time < doorUntil) return false;
            if (doorStep < 8) Check(specialHp <= 0f && !doorSeen.Contains("Chase") && !doorSeen.Contains("Attack") && !doorSeen.Contains("Investigate"),
                $"porte fermée, essai {side + 1} : le Grillé ignore le héros (états {doorSeen}, dégâts {specialHp:0}, distance {Vector3.Distance(e.transform.position, p.transform.position):0.0} m)");
            if (++doorStep < 8) return false;
            // même lancé à la poursuite du héros, il ne frappe pas à travers le battant
            if (doorStep == 8)
            {
                Noise.Emit(p.transform.position, 32f, p.gameObject);
                Check(e.Current != EnemyBrain.State.Idle, $"un coup de feu s'entend à travers la porte (état {e.Current})");
                specialHp = 0f;
                p.Teleport(mid - doorIn * 0.55f, Quaternion.LookRotation(doorIn).eulerAngles.y);
                agent.Warp(mid + doorIn * 0.55f);
                Hit(e, 0.5f);
                doorUntil = Time.time + 3f;
                return false;
            }
            Check(specialHp <= 0f, $"porte fermée : en pleine poursuite, il ne blesse pas le héros à travers (dégâts {specialHp:0}, états {doorSeen})");
            return true;
        }

        static Vector3 doorIn;

        static int gunStep, blasts;
        static float gunHp;

        /// <summary>Le fusil à pompe : trouvé avant le Brancardier, pris en main, chargé cartouche par cartouche, sauvegardé, photographié.</summary>
        static bool Shotgun(GameManager gm, Player p)
        {
            var w = p.Weapon;
            var pistol = gm.items.Get("pistol");
            switch (gunStep++)
            {
                case 0:
                    var lying = Object.FindObjectsByType<Pickup>().First(x => x.item && x.item.id == "shotgun").transform.position;
                    var bulb = new GameObject("Appoint").AddComponent<Light>();
                    bulb.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
                    bulb.type = LightType.Point; bulb.lightUnit = UnityEngine.Rendering.LightUnit.Candela; bulb.intensity = 8f; bulb.range = 5f; bulb.shadows = LightShadows.None;
                    bulb.transform.position = lying + new Vector3(-0.8f, 1.1f, -0.6f);
                    Photo("fusil_pose", lying + new Vector3(-0.95f, 1.05f, -0.35f), lying);
                    Object.DestroyImmediate(bulb.gameObject);
                    p.Inventory.Add(pistol, 1);
                    Check(!w.Shotgun && !w.HasShotgun, "pas de fusil au départ");
                    Take(p, "shotgun");
                    Check(w.Shotgun && w.Loaded == gm.tuning.startShells, $"le fusil ramassé passe en main, {w.Loaded} cartouches dedans");
                    int found = 0;
                    foreach (var k in Object.FindObjectsByType<Pickup>().Where(x => x.item && x.item.id == "shell" && x.transform.position.y is > -0.5f and < 2.5f)) { found += k.count; k.Interact(p); }
                    Check(w.Reserve >= 9, $"assez de cartouches au rez-de-chaussée ({w.Reserve} prises sur {found})");
                    w.StartReload();
                    p.Teleport(new Vector3(6.2f, 0f, 15f), 270f);
                    foreach (var e in EnemyBrain.All.Where(e => e.archetype.id == "husk").ToArray()) e.gameObject.SetActive(false);
                    wait = Time.time + 0.3f;
                    return false;
                case 1:
                    Check(w.Reloading && w.ShellT is > 0f and < 1f, "les cartouches se glissent une à une");
                    Hold("charge", p);
                    wait = Time.time + gm.tuning.shellTime * 2f + 0.4f;
                    return false;
                case 2:
                    Check(w.Loaded == gm.tuning.tube && !w.Reloading, $"tube plein ({w.Loaded})");
                    wait = Time.time + 0.4f;
                    return false;
                case 3:
                    Hold("porte", p);
                    Check(w.Equip(pistol) && !w.Shotgun && w.Loaded == w.Magazine, "retour au pistolet");
                    wait = Time.time + 0.2f;
                    return false;
                case 4:
                    Hold("dos", p);
                    w.ForceAim = true;
                    wait = Time.time + 0.9f;
                    return false;
                case 5:
                    Hold("pistolet", p);
                    File.WriteAllBytes($"{Out}/clinique_fusil_pistolet_ecran.png", PackPreview.Grab(p.Cam.Camera, 960, 540).EncodeToPNG());
                    int bullets = w.Magazine;
                    w.Fire();
                    Check(w.Magazine == bullets - 1 && w.FireT < 0.1f, "le pistolet tire");
                    w.Equip(gm.items.Get("shotgun"));
                    w.ForceAim = true;
                    wait = Time.time + 1.3f;
                    return false;
                case 6:
                    Hold("vise", p);
                    File.WriteAllBytes($"{Out}/clinique_fusil_ecran.png", PackPreview.Grab(p.Cam.Camera, 960, 540).EncodeToPNG());
                    w.Fire();
                    Check(w.Loaded == gm.tuning.tube - 1, "un tir, une cartouche");
                    int before = w.Loaded;
                    w.Fire();
                    Check(w.Loaded == before, "pas de second tir avant d'avoir pompé");
                    wait = Time.time + 0.02f;
                    return false;
                case 7:
                    Hold("tir", p);
                    wait = Time.time + 0.42f;
                    return false;
                case 8:
                    Hold("pompe", p);
                    w.ForceAim = false;
                    return true;
            }
            return true;
        }

        /// <summary>Le héros de trois quarts, éclairé pour la photo.</summary>
        static void Hold(string name, Player p)
        {
            var lamp = new GameObject("Appoint").AddComponent<Light>();
            lamp.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
            lamp.type = LightType.Point; lamp.lightUnit = UnityEngine.Rendering.LightUnit.Candela; lamp.intensity = 60f; lamp.range = 6f; lamp.shadows = LightShadows.None;
            var t = p.transform; var mid = t.position + Vector3.up * 1.2f;
            lamp.transform.position = mid + t.forward * 1.2f + t.right * 1.2f + Vector3.up * 0.8f;
            Photo("fusil_" + name + "_droite", mid + t.right * 1.5f + t.forward * 0.55f + Vector3.up * 0.15f, mid + t.forward * 0.15f);
            lamp.transform.position = mid + t.forward * 1.2f - t.right * 1.2f + Vector3.up * 0.8f;
            Photo("fusil_" + name + "_gauche", mid - t.right * 1.4f + t.forward * 0.8f + Vector3.up * 0.15f, mid + t.forward * 0.15f);
            if (name == "dos") Photo("fusil_dos_arriere", mid - t.forward * 1.7f + t.right * 0.5f + Vector3.up * 0.2f, mid);
            Object.DestroyImmediate(lamp.gameObject);
        }

        /// <summary>De vrais tirs, visés à l'écran, à 2,5 m du boss : combien de cartouches pour l'abattre ?</summary>
        static bool Blasts(string name, Player p)
        {
            var e = Find<EnemyBrain>(name);
            var w = p.Weapon;
            if (blasts >= 2) { w.ForceAim = false; return true; }
            if (!w.ForceAim) { w.ForceAim = true; w.Shells = w.Capacity; aimed = false; }
            if (!aimed)
            {
                // à 2,5 m de lui, du côté du centre de la salle ; la caméra suit à l'image d'après
                var to = new Vector3(5f, 0f, 21.6f) - e.transform.position; to.y = 0f;
                if (to.magnitude < 0.5f) to = Vector3.right;
                if (NavMesh.SamplePosition(e.transform.position + to.normalized * 2.5f, out var spot, 1f, NavMesh.AllAreas)) p.Teleport(spot.position, Quaternion.LookRotation(-to).eulerAngles.y);
                aimed = true;
                wait = Time.time + 0.12f;
                return false;
            }
            p.Cam.LookAlong(e.transform.position + Vector3.up * 1.25f - p.Cam.transform.position);
            gunHp = e.Hp;
            int had = w.Loaded;
            w.Fire();
            aimed = false;
            if (w.Loaded == had)   // il vient de frapper le héros, ou la pompe n'a pas fini
            {
                if (++missed > 60) { Check(false, $"{name} : impossible de tirer"); blasts = 2; }
                wait = Time.time + 0.1f;
                return false;
            }
            blasts++;
            float far = Vector3.Distance(p.transform.position, e.transform.position);
            Check(gunHp - e.Hp >= 28f, $"{name} : tir {blasts} de fusil à {far:0.0} m, -{gunHp - e.Hp:0} PV (reste {e.Hp:0} sur {e.MaxHp:0})");
            if (blasts == 2) Check(e.Current == EnemyBrain.State.Stagger, $"{name} chancelle au deuxième coup de près (état {e.Current})");
            wait = Time.time + 0.2f;
            return false;
        }

        static float circleAt = -1f, circleLast, circleClose, circleOpen, circleMin = 99f, circleHp;
        static int circleHits, circleFrames;
        static float circleWalked, circleStuck, circleSide = 1f;
        static Vector3 circlePos;

        /// <summary>Le héros marche en rond autour du boss, sans courir ni tirer, comme un joueur : le boss ne doit pas rester collé à lui.</summary>
        static bool Circle(string name, Player p)
        {
            const float lasts = 12f, radius = 2.7f, walk = 2.3f;
            var e = Find<EnemyBrain>(name);
            if (e.Current is EnemyBrain.State.Dormant or EnemyBrain.State.Rising) { if (circleAt < 0f) e.Wake(); circleAt = -2f; return false; }
            if (circleAt < 0f) { circleAt = circleLast = Time.time; circleHp = specialHp = 0f; circlePos = p.transform.position; return false; }
            float dt = Time.time - circleLast; circleLast = Time.time;
            if (dt <= 0f) return false;
            var off = p.transform.position - e.transform.position; off.y = 0f;
            float d = off.magnitude;
            var way = Vector3.Cross(Vector3.up, off.normalized) * circleSide + off.normalized * Mathf.Clamp((radius - d) * 1.5f, -1f, 1f);
            if (p.Motor.Stun <= 0f)
            {
                var was = p.transform.position;
                p.GetComponent<CharacterController>().Move(way.normalized * (walk * dt));
                // arrêté par un mur ou un meuble : il repart dans l'autre sens
                circleStuck = Vector3.Distance(p.transform.position, was) < walk * dt * 0.4f ? circleStuck + dt : 0f;
                if (circleStuck > 0.25f) { circleSide = -circleSide; circleStuck = 0f; }
            }
            circleMin = Mathf.Min(circleMin, d);
            if (d < 1.2f) circleClose += dt;
            if (e.Resting || Vector3.Angle(e.transform.forward, off) > 60f) circleOpen += dt;   // le moment de tirer
            if (specialHp > circleHp)
            {
                circleHits++;
                report.AppendLine($"[info] {name} : coup de {specialHp - circleHp:0} à {Time.time - circleAt:0.0} s ({e.Current}, {d:0.0} m, {Vector3.Angle(e.transform.forward, off):0}°, héros en {p.transform.position})");
                circleHp = specialHp;
            }
            circleWalked += Vector3.Distance(p.transform.position, circlePos); circlePos = p.transform.position; circleFrames++;
            if (Time.time - circleAt < lasts) return false;
            report.AppendLine($"[info] {name} : {circleWalked:0.0} m marchés, {circleFrames} images");
            Check(circleClose < 1.5f, $"{name} : ne colle pas au héros qui tourne autour ({circleClose:0.0} s à moins de 1,2 m sur {lasts:0}, au plus près {circleMin:0.0} m)");
            Check(circleOpen > 3f && circleHits <= 3, $"{name} : {circleOpen:0.0} s pour lui tirer dessus sans risque, {circleHits} coup(s) reçu(s)");
            return true;
        }

        static bool charged, aimed;
        static int missed;

        static float specialAt = -1f, specialFar, specialUp, specialHp;
        static int specialTries;
        static bool specialShot;
        static Vector3 specialFrom;

        /// <summary>L'attaque propre au boss, du début à la fin. Rend vrai quand c'est fini.</summary>
        static bool Special(string name, Player p)
        {
            var e = Find<EnemyBrain>(name);
            var a = e.GetComponent<BossAttack>();
            wait = Time.time + 0.02f;
            if (specialAt < 0f)
            {
                if (a.Busy || a.Begin(p.transform.position)) { specialAt = Time.time; specialFrom = e.transform.position; specialFar = specialUp = 0f; specialHp = 0f; specialShot = false; return false; }
                if (++specialTries < 400) return false;
                Check(false, $"{name} : attaque spéciale impossible (état {e.Current})");
                specialTries = 0;
                return true;
            }
            specialFar = Mathf.Max(specialFar, Vector3.Distance(e.transform.position, specialFrom));
            specialUp = Mathf.Max(specialUp, e.transform.position.y - specialFrom.y);
            if (!specialShot && Time.time - specialAt > 0.75f)
            {
                specialShot = true;
                Photo("attaque_" + name.Split(' ').Last(), p.transform.position + Vector3.up * 1.6f - (e.transform.position - p.transform.position).normalized * 1.5f, e.transform.position + Vector3.up);
            }
            if (a.Busy && Time.time - specialAt < 6f) return false;
            Check(!a.Busy && e.Hop == 0f, $"{name} : attaque {a.kind} menée à son terme ({specialFar:0.0} m parcourus, {specialUp:0.00} m de haut, dégâts : {specialHp:0})");
            Check(specialHp > 0f, $"{name} : un héros immobile est touché");
            if (a.kind == BossAttack.Kind.Leap) Check(specialUp is > 0.8f and < 1.5f && Mathf.Abs(e.transform.position.y - specialFrom.y) < 0.15f, $"{name} : bond à la bonne hauteur, et retour au sol");
            specialAt = -1f; specialTries = 0;
            return true;
        }

        static bool walkReady;
        static Vector3 walkFrom, walkTo;

        /// <summary>Le héros passe sur un corps : un mort devant une porte ne doit pas l'enfermer.</summary>
        static bool WalkOver(string name, Player p)
        {
            if (walked) return true;
            var body = Find<EnemyBrain>(name).GetComponentsInChildren<Hitbox>().Aggregate(Vector3.zero, (a, h) => a + h.transform.position);
            body /= Find<EnemyBrain>(name).GetComponentsInChildren<Hitbox>().Length;
            if (!walkReady)
            {
                // une ligne droite dégagée, 1,6 m de part et d'autre du corps
                for (int i = 0; i < 18; i++)
                {
                    var d = Quaternion.Euler(0f, i * 10f, 0f) * Vector3.forward * 1.6f;
                    if (!NavMesh.SamplePosition(body - d, out var a, 0.6f, NavMesh.AllAreas) || !NavMesh.SamplePosition(body + d, out var b, 0.6f, NavMesh.AllAreas)) continue;
                    if (NavMesh.Raycast(a.position, b.position, out _, NavMesh.AllAreas)) continue;
                    walkFrom = a.position; walkTo = b.position; walkReady = true;
                    p.Teleport(walkFrom, 0f);
                    wait = Time.time + 0.3f;
                    return false;
                }
                Check(false, $"{name} : pas de passage dégagé pour essayer");
                return true;
            }
            var cc = p.GetComponent<CharacterController>();
            var way = walkTo - walkFrom; way.y = 0f;
            float up = 0f, floor = p.transform.position.y;
            for (int i = 0; i < 60; i++) { cc.Move(way / 60f + Vector3.down * 0.02f); up = Mathf.Max(up, p.transform.position.y - floor); }
            var left = walkTo - p.transform.position; left.y = 0f;
            // s'il devait grimper dessus, le linteau d'une porte l'arrêterait
            Check(left.magnitude < 0.3f && up < 0.08f, $"{name} : son corps ne gêne pas le passage (reste {left.magnitude:0.00} m sur {way.magnitude:0.0}, monte de {up:0.00} m)");
            walkReady = false;
            return true;
        }

        /// <summary>Depuis le départ, portes ignorées (hors navmesh) : tout ce qui s'utilise a un sol accessible à portée de main.</summary>
        static void Reach()
        {
            var stops = Object.FindAnyObjectByType<Lift>().stops;
            var path = new NavMeshPath();
            foreach (var it in Object.FindObjectsByType<Interactable>())
            {
                var at = it.FocusPosition;
                float y = Mathf.Round((at.y - 1f) / ClinicBuilder.FloorGap) * ClinicBuilder.FloorGap;
                var from = stops[Mathf.RoundToInt(y / ClinicBuilder.FloorGap) + 1].arrival.position;
                NavMesh.SamplePosition(from, out var start, 1f, NavMesh.AllAreas);
                // un point au sol, relié au monte-charge, d'où la main atteint l'objet
                bool ok = false;
                for (int i = 0; i < 24 && !ok; i++)
                {
                    var o = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * (0.5f + 0.4f * (i / 8));
                    if (!NavMesh.SamplePosition(new Vector3(at.x, y, at.z) + o, out var hit, 0.35f, NavMesh.AllAreas)) continue;
                    if (!it.InReach(hit.position + Vector3.up * 1.1f)) continue;
                    ok = NavMesh.CalculatePath(start.position, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                }
                if (!ok) Check(false, $"inaccessible à pied : {it.name} {at}");
            }
            foreach (var o in Object.FindObjectsByType<NavMeshObstacle>()) o.enabled = true;
            report.AppendLine("[info] accès vérifié pour tous les objets utilisables");
        }

        static void Take(Player p, string id)
        {
            var k = Object.FindObjectsByType<Pickup>().FirstOrDefault(x => x.item && x.item.id == id);
            if (k) k.Interact(p);
            Check(Slot(p, id) >= 0, $"objet pris : {id}");
        }

        static int Slot(Player p, string id)
        {
            for (int i = 0; i < p.Inventory.Bag.Capacity; i++) if (p.Inventory.Bag[i].item && p.Inventory.Bag[i].item.id == id) return i;
            return -1;
        }

        static void Press(Player p, string id) => Object.FindObjectsByType<SequenceSwitch>().First(s => s.id == id).Interact(p);

        static void Enter(Player p, Vector3 at) { p.Teleport(at, 0f); wait = Time.time + 2.2f; }

        static void Hit(EnemyBrain e, float amount) =>
            e.TakeDamage(new DamageInfo { amount = amount, part = BodyPart.Body, kind = DamageKind.Bullet, point = e.transform.position, direction = Vector3.forward });

        static void Fight(string name, Player p, Door door)
        {
            var e = Find<EnemyBrain>(name);
            Check(e.Current != EnemyBrain.State.Dormant, $"{name} s'est relevé");
            Check(Boss.Active && Boss.Active.title.Length > 0, $"{name} : barre de vie affichée");
            Check(door.Sealed && !door.IsOpen, $"{name} : la porte se bloque");
            var side = e.transform.position + (p.transform.position - e.transform.position).normalized * 3f;
            Photo("boss_" + name.Split(' ').Last(), side + Vector3.up * 1.6f, e.transform.position + Vector3.up * 1.1f);
            for (int i = 0; i < 60 && e.Current != EnemyBrain.State.Dead; i++) Hit(e, 12f);
            Check(e.Current == EnemyBrain.State.Dead, $"{name} meurt");
            Check(!door.Sealed, $"{name} : la porte se libère");
            wait = Time.time + 0.9f;
        }

        static void Looted(Player p, string id) => Take(p, id);

        static void Photo(string name, Vector3 from, Vector3 to)
        {
            var cam = new GameObject("Photo").AddComponent<Camera>();
            cam.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
            cam.fieldOfView = 65f; cam.nearClipPlane = 0.05f; cam.enabled = false;
            cam.transform.position = from; cam.transform.LookAt(to);
            File.WriteAllBytes($"{Out}/clinique_{name}.png", PackPreview.Grab(cam, 960, 540).EncodeToPNG());
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>Chaque affiche de la clinique, de face et de biais avec ce qui l'entoure (clinique_affiche_*.png).</summary>
        public static void PostersBatch()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory(Out);
                EditorSceneManager.OpenScene(ClinicBuilder.ScenePath, OpenSceneMode.Single);
                foreach (var c in Object.FindObjectsByType<Camera>()) c.enabled = false;
                foreach (var r in Object.FindObjectsByType<MeshRenderer>().Where(r => r.name.StartsWith("Affiche : ")))
                {
                    string n = r.name.Substring("Affiche : ".Length) + (r.transform.position.y > 3f ? "_etage" : r.transform.position.y < 0f ? "_sous_sol" : "");
                    var at = r.transform.position; var back = -r.transform.forward;
                    LitPhoto("affiche_" + n + "_1", at + back * 1.2f, at);
                    LitPhoto("affiche_" + n + "_2", at + back * 2f + r.transform.right * 1.1f, at + Vector3.down * 0.3f);
                }
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>Chaque pièce, vue de deux coins opposés, avec un éclairage d'appoint : pour juger le mobilier, pas l'ambiance.</summary>
        public static void RoomsBatch()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory(Out);
                EditorSceneManager.OpenScene(ClinicBuilder.ScenePath, OpenSceneMode.Single);
                foreach (var c in Object.FindObjectsByType<Camera>()) c.enabled = false;
                // telles qu'en jeu, sans appoint : l'arrivée du héros, puis les socles garnis
                foreach (var s in Object.FindObjectsByType<ItemSocket>()) if (s.showWhenDone) s.showWhenDone.SetActive(true);
                Photo("vue_entree", new Vector3(16.25f, 1.65f, 3.2f), new Vector3(16.25f, 1.8f, 8f));
                Photo("vue_socles", new Vector3(16.25f, 1.7f, 12.4f), new Vector3(16.25f, 1.1f, 16f));
                Photo("vue_noyau_cendre", new Vector3(14f, 1.4f, 15.3f), new Vector3(14f, 1.05f, 16.2f));
                Photo("vue_noyau_foudre", new Vector3(16.25f, 1.4f, 13.7f), new Vector3(16.25f, 1.05f, 14.6f));
                Photo("vue_noyau_silence", new Vector3(18.5f, 1.4f, 15.3f), new Vector3(18.5f, 1.05f, 16.2f));
                var lamp = new GameObject("Appoint").AddComponent<Light>();
                lamp.type = LightType.Point; lamp.range = 14f; lamp.intensity = 200f; lamp.shadows = LightShadows.None;
                lamp.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
                foreach (var (name, x0, x1, z0, z1, y) in ClinicBuilder.Areas)
                {
                    var mid = new Vector3((x0 + x1) / 2f, y + 2.6f, (z0 + z1) / 2f);
                    lamp.transform.position = mid;
                    Photo("piece_" + name + "_a", new Vector3(x0 + 0.5f, y + 2.3f, z0 + 0.5f), mid + Vector3.down * 2f);
                    Photo("piece_" + name + "_b", new Vector3(x1 - 0.5f, y + 2.3f, z1 - 0.5f), mid + Vector3.down * 2f);
                }
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            SessionState.EraseBool(Key);
            report.AppendLine(failures == 0 ? "TOUT PASSE" : $"{failures} ÉCHEC(S)");
            File.WriteAllText($"{Out}/clinique_rapport.txt", report.ToString());
            Debug.Log(report.ToString());
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }
    }
}
