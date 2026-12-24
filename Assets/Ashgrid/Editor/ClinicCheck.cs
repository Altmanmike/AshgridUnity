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
            if (deadline <= 0f) deadline = (float)EditorApplication.timeSinceStartup + 100f;
            if (EditorApplication.timeSinceStartup > deadline) { Check(false, $"délai dépassé à l'étape {step}"); Finish(); return; }
            var gm = GameManager.Instance;
            if (!EditorApplication.isPlaying || !gm || !gm.Player || Time.frameCount < 10 || Time.time < wait) return;
            try { Step(gm, gm.Player); }
            catch (System.Exception e) { Check(false, $"étape {step} : {e}"); Finish(); }
        }

        const float Up = ClinicBuilder.FloorGap, Down = -ClinicBuilder.FloorGap;

        static void Step(GameManager gm, Player p)
        {
            var core = DoorOf("Salle du corps complet / Hall");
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
                    gm.LevelEnded += (_, _) => ended = true;
                    p.Inventory.Bag.Clear();
                    Reach();
                    var lift = Object.FindObjectsByType<Lift>().First(l => l.here == 1);
                    lift.Go(2); Check(Mathf.Abs(p.transform.position.y - Up) < 1f, "le monte-charge monte à l'étage");
                    lift.Go(0); Check(Mathf.Abs(p.transform.position.y - Down) < 1f, "le monte-charge descend au sous-sol");
                    foreach (var (d, n) in new[] { (core, "noyaux"), (consult, "consultations"), (morgue, "morgue"), (locker, "vestiaire"), (theatre, "bloc"), (tech, "local technique") })
                    {
                        d.Interact(p);
                        Check(!d.IsOpen, $"porte {n} fermée au départ");
                    }
                    break;
                case 1:
                    Take(p, "cons_key"); consult.Interact(p);
                    Check(consult.IsOpen, "la clé ouvre les consultations");
                    Take(p, "valve_wheel");
                    Enter(p, new Vector3(3.2f, 0f, 19.6f));
                    break;
                case 2: Fight("Le Brancardier", p, exam); break;
                case 3:
                    Looted(p, "core_heart");
                    Take(p, "valve_stem");
                    int a = Slot(p, "valve_wheel"), b = Slot(p, "valve_stem");
                    p.Inventory.Combine(a, b, gm.recipes);
                    Check(Slot(p, "valve") >= 0, "volant + axe = volant monté");
                    Find<ItemSocket>("Vanne").Interact(p);
                    morgue.Interact(p);
                    Check(morgue.IsOpen, "la vanne libère la morgue");
                    Enter(p, new Vector3(18.2f, Down, 19.6f));
                    break;
                case 4: Fight("La Couveuse", p, morgue); break;
                case 5:
                    Looted(p, "core_breath");
                    Take(p, "tech_key"); tech.Interact(p);
                    Check(tech.IsOpen, "la clé ouvre le local technique");
                    var pad = Find<KeypadLock>("Digicode");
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
                    var vane = Find<EnemyBrain>("Le Chirurgien");
                    float hp = vane.Hp;
                    Hit(vane, 50f);
                    Check(Mathf.Approximately(vane.Hp, hp), "le Chirurgien est protégé par ses relais");
                    foreach (var r in Object.FindObjectsByType<ShieldRelay>()) r.Interact(p);
                    wait = Time.time + 0.3f;
                    break;
                case 7: Fight("Le Chirurgien", p, theatre); break;
                case 8:
                    Looted(p, "core_nerve");
                    foreach (var s in Object.FindObjectsByType<ItemSocket>().Where(s => s.name.StartsWith("Socle"))) s.Interact(p);
                    Check(core.IsOpen, "les trois noyaux ouvrent la porte");
                    wait = Time.time + 1.5f;
                    break;
                case 9:
                    Object.FindObjectsByType<SceneExit>().First(x => string.IsNullOrEmpty(x.targetScene)).Interact(p);
                    Check(ended, "le monte-charge termine le niveau");
                    Finish();
                    break;
            }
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
                    if (Vector3.Distance(hit.position + Vector3.up * 1.1f, at) > it.range + 0.3f) continue;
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
            wait = Time.time + 0.5f;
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

        /// <summary>Chaque pièce, vue de deux coins opposés, avec un éclairage d'appoint : pour juger le mobilier, pas l'ambiance.</summary>
        public static void RoomsBatch()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory(Out);
                EditorSceneManager.OpenScene(ClinicBuilder.ScenePath, OpenSceneMode.Single);
                foreach (var c in Object.FindObjectsByType<Camera>()) c.enabled = false;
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
