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
    /// Joue le sanatorium d'un bout à l'autre : appel de la veilleuse, malades, vent, conduites, les deux boss, la sortie.
    /// Rapport : Logs/Ashgrid/sanatorium_rapport.txt. Code de sortie 0 si tout passe.
    /// </summary>
    [InitializeOnLoad]
    public static class SanatoriumCheck
    {
        const string Key = "ashgrid.sanacheck", Out = "Logs/Ashgrid";
        const float Up = ClinicBuilder.SanaGap, Down = -ClinicBuilder.SanaGap;
        static readonly StringBuilder report = new();
        static float deadline, wait, until, closest;
        static int step, failures;
        static bool ended;

        static SanatoriumCheck() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }

        public static void RunBatch()
        {
            ShaderUtil.allowAsyncCompilation = false;
            Directory.CreateDirectory(Out);
            EditorSceneManager.OpenScene(ClinicBuilder.SanaPath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        static void Check(bool ok, string what) { if (!ok) failures++; report.AppendLine($"[{(ok ? "ok" : "ÉCHEC")}] {what}"); }
        static T[] All<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include);
        static Vector3 W(float x, float z) => ClinicBuilder.FromWing(x, z);
        static Door DoorNear(Vector3 at) => All<Door>().OrderBy(d => (d.FocusPosition - at).sqrMagnitude).First();
        static EnemyBrain Foe(string name) => All<EnemyBrain>().First(e => e.name.StartsWith(name));

        static void Tick()
        {
            if (deadline <= 0f) deadline = (float)EditorApplication.timeSinceStartup + 90f;
            if (EditorApplication.timeSinceStartup > deadline) { Check(false, $"délai dépassé à l'étape {step}"); Finish(); return; }
            var gm = GameManager.Instance;
            if (!EditorApplication.isPlaying || !gm || !gm.Player || Time.frameCount < 10 || Time.time < wait) return;
            try { Step(gm, gm.Player); }
            catch (System.Exception e) { Check(false, $"étape {step} : {e}"); Finish(); }
        }

        static void Go(Player p, Vector3 at, float yaw = 0f) { p.Teleport(at, yaw); Physics.SyncTransforms(); }
        static bool Has(Player p, string id) => p.Inventory.Has(GameManager.Instance.items.Get(id));
        static void Take(Player p, string id)
        {
            var k = All<Pickup>().FirstOrDefault(x => x.item && x.item.id == id && x.gameObject.activeInHierarchy);
            if (k) k.Interact(p);
            Check(Has(p, id), $"objet pris : {id}");
        }
        static void Hit(EnemyBrain e, float amount) => e.TakeDamage(new DamageInfo { amount = amount, part = BodyPart.Body, kind = DamageKind.Bullet, point = e.transform.position, direction = Vector3.forward });

        static void Step(GameManager gm, Player p)
        {
            p.Health.SetHp(p.Health.MaxHp);
            var west = DoorNear(W(52.5f, 8.1f)); var gallery = DoorNear(W(22.5f, 8.1f));
            var hall = DoorNear(new Vector3(50f, Up + 1f, 8.1f)); var refectory = DoorNear(new Vector3(53.1f, Up + 1f, 15f));
            var service = DoorNear(new Vector3(60f, Down + 1f, 15.6f)); var boiler = DoorNear(new Vector3(60.6f, Down + 1f, 40f)); var bath = DoorNear(new Vector3(60f, Down + 1f, 8.1f));
            var wind = All<StatePuzzle>().First(s => s.saveId == "vent"); var pipes = All<StatePuzzle>().First(s => s.saveId == "conduites");
            switch (step++)
            {
                case 0:
                    Check((p.transform.position - new Vector3(7.6f, Down, 8.75f)).magnitude < 1.5f, "le héros commence dans le tunnel, au pied du monte-charge");
                    Check(All<SpawnPoint>().Any(s => s.id == "tunnel"), "l'arrivée depuis la clinique existe");
                    foreach (var o in All<NavMeshObstacle>()) o.enabled = false;
                    var doors = DoorCheck.Problems(out int swung);
                    Check(doors.Count == 0 && swung > 0, $"{swung} portes poussées des deux côtés s'ouvrent vers l'avant{string.Concat(doors.Select(x => "\n  " + x))}");
                    p.Inventory.Bag.Clear();
                    gm.LevelEnded += (_, _) => ended = true;
                    wait = Time.time + 0.4f;
                    break;
                case 1:
                    Reach(p);
                    Plan(gm);
                    foreach (var o in All<NavMeshObstacle>()) o.enabled = true;
                    Climb(p);
                    foreach (var (d, n) in new[] { (west, "aile ouest"), (hall, "grande salle"), (refectory, "réfectoire"), (service, "service"), (boiler, "chaufferie"), (bath, "bains") }) { d.Interact(p); Check(!d.IsOpen, $"porte {n} fermée au départ"); }
                    Check(Objectives.Leads(gm).Count == 6, $"chaque porte essayée devient une piste ({Objectives.Leads(gm).Count} sur 6)");
                    foreach (var e in EnemyBrain.All.Where(e => e.archetype.id is "husk" or "skitter" && e.Current != EnemyBrain.State.Dormant).ToArray()) e.gameObject.SetActive(false);
                    // on sonne depuis la chambre 3, puis on se cache dans la 6
                    DoorNear(new Vector3(25.6f, 1f, 7.5f)).SetOpen(true);
                    Go(p, new Vector3(28.4f, 0f, 3.4f));
                    var cord = All<NurseCall>().OrderBy(c => (c.transform.position - p.transform.position).sqrMagnitude).First();
                    Check(cord.InReach(p.transform.position + Vector3.up * 1.1f), "le cordon est à portée, depuis le bord du lit");
                    cord.Interact(p);
                    Go(p, new Vector3(12.5f, 0f, 4.2f));
                    Time.timeScale = 5f;
                    wait = Time.time + 6f; until = Time.time + 75f; closest = 99f;
                    break;
                case 2:
                    var nurse = Foe("La Veilleuse");
                    var bed = All<NurseCall>().OrderBy(c => (c.transform.position - new Vector3(29.8f, 1f, 3.3f)).sqrMagnitude).First().bed.position;
                    closest = Mathf.Min(closest, Vector3.Distance(nurse.transform.position, bed));
                    if (closest > 2f && Time.time < until) { step = 2; break; }
                    Time.timeScale = 1f;
                    Check(west.IsOpen, "la veilleuse a ouvert l'aile ouest");
                    Check(closest <= 2f, $"elle marche jusqu'au lit qui a sonné (à {closest:0.0} m, état {nurse.Current}, en {nurse.transform.position:F1})");
                    nurse.gameObject.SetActive(false);
                    // les malades
                    gallery.Interact(p); Check(gallery.IsOpen, "la galerie s'ouvre");
                    Go(p, W(18f, 6f));
                    wait = Time.time + 0.6f;
                    break;
                case 3:
                    var sick = All<SleeperCheck>();
                    Check(sick.Length == 5 && sick.All(s => s.sleeper.Current == EnemyBrain.State.Dormant), "cinq malades dorment, et le bruit de la porte ne les a pas réveillées");
                    Check(Foe("Sœur").Current == EnemyBrain.State.Dormant, "Sœur Agnès ne bouge pas tant qu'on n'a rien pris");
                    Check(sick.All(s => s.Prompt == "Fouiller sa main"), "sans thermomètre, on ne peut que fouiller");
                    Take(p, "thermometer");
                    foreach (var s in sick) { s.Interact(p); Check(s.sleeper.Current == EnemyBrain.State.Dormant && s.Prompt == "Fouiller sa main", $"{s.name} : température prise sans la réveiller"); }
                    var wrong = sick.First(s => !s.held); wrong.Interact(p);
                    Check(wrong.sleeper.Current == EnemyBrain.State.Rising, "la mauvaise malade se réveille");
                    wrong.sleeper.gameObject.SetActive(false);
                    sick.First(s => s.held).Interact(p);
                    Take(p, "hall_key");
                    Go(p, W(12f, 6f));
                    wait = Time.time + 2.6f;
                    break;
                case 4:
                    var matron = Foe("Sœur");
                    Check(matron.Current is not (EnemyBrain.State.Dormant or EnemyBrain.State.Dead), $"Sœur Agnès se lève dès qu'on tient la clé (état {matron.Current})");
                    Check(Boss.Active && gallery.Sealed && !gallery.IsOpen, "la galerie se referme, barre de vie affichée");
                    Check(!Foe("Sœur").GetComponent<Boss>().InArena(W(24f, 8f) + Vector3.up) && Foe("Sœur").GetComponent<Boss>().InArena(W(1f, 9f) + Vector3.up), "l'arène suit l'aile tournée");
                    for (int i = 0; i < 80 && matron.Current != EnemyBrain.State.Dead; i++) Hit(matron, 12f);
                    Check(matron.Current == EnemyBrain.State.Dead && !gallery.Sealed, "Sœur Agnès meurt, la porte se libère");
                    wait = Time.time + 0.5f;
                    break;
                case 5:
                    Take(p, "stethoscope");
                    int heard = 0;
                    foreach (var l in All<ListenPoint>()) { Check(l.Prompt == "Ausculter la conduite" && !string.IsNullOrEmpty(l.heard), $"{l.transform.parent.name} auscultée"); l.Interact(p); heard++; }
                    Check(heard == 5, "cinq conduites à écouter");
                    // le vent
                    hall.Interact(p); Check(hall.IsOpen, "la clé ouvre la grande salle");
                    Go(p, new Vector3(54f, Up, 9f));
                    Toggle(p, "fenetre_ouest"); wait = Time.time + 1.6f;
                    break;
                case 6:
                    Check(!wind.Done, "le vent se perd tant que d'autres fenêtres sont ouvertes");
                    Toggle(p, "fenetre_sud2"); Toggle(p, "fenetre_est1"); wait = Time.time + 1.6f;
                    break;
                case 7:
                    Check(!wind.Done, "… et tant que la porte du palier est ouverte");
                    hall.Interact(p); wait = Time.time + 2f;
                    break;
                case 8:
                    Check(wind.Done && refectory.IsOpen, "une seule entrée, aucune sortie : le vent ouvre le réfectoire");
                    Take(p, "service_key");
                    service.Interact(p); Check(service.IsOpen, "la clé de service ouvre le couloir des tuyaux");
                    Go(p, new Vector3(61f, Down, 38f));
                    var lever = All<StateLever>().First();
                    float hp = p.Health.Hp; lever.Interact(p);
                    Check(!pipes.Done && p.Health.Hp < hp, "mauvaises conduites : la vapeur brûle");
                    foreach (var id in new[] { "aile", "hall", "cuisines", "bains" }) Toggle(p, "conduite_" + id);
                    lever.Interact(p);
                    Check(pipes.Done && boiler.IsOpen, "les bonnes conduites ouvrent la chaufferie");
                    Check(All<Light>().Count(l => l.name == "Lueur") > 0, "voyants présents");
                    // l'étuve
                    Go(p, new Vector3(52f, Down, 3.75f));
                    All<CrawlPassage>().OrderBy(c => (c.transform.position - p.transform.position).sqrMagnitude).First().Interact(p);
                    wait = Time.time + 1.6f;
                    break;
                case 9:
                    Check(p.transform.position.x > 56.5f, $"l'étuve mène au séchoir (x = {p.transform.position.x:0.0})");
                    All<Latch>().First().Interact(p);
                    Check(bath.IsOpen, "le verrou ouvre le raccourci des bains");
                    // la peinture au radium
                    var lamp = p.GetComponentInChildren<Flashlight>();
                    if (lamp.IsOn) lamp.Toggle();
                    Go(p, new Vector3(55.2f, 0f, 22.6f));
                    wait = Time.time + 3f;
                    break;
                case 10:
                    var steps = All<PhosphorTrace>();
                    int lit = steps.Count(s => s.GetComponent<Renderer>().enabled);
                    Check(lit > 5, $"lampe éteinte, les pas au radium apparaissent ({lit} sur {steps.Length})");
                    p.GetComponentInChildren<Flashlight>().Toggle();
                    wait = Time.time + 0.6f;
                    break;
                case 11:
                    Check(All<PhosphorTrace>().All(s => !s.GetComponent<Renderer>().enabled), "lampe allumée, ils disparaissent");
                    var exit = All<SceneExit>().First(x => string.IsNullOrEmpty(x.targetScene));
                    exit.Interact(p); Check(!ended, "pas de sortie tant que le Chauffeur vit");
                    Go(p, new Vector3(65.3f, Down, 42.6f));
                    wait = Time.time + 2.6f;
                    break;
                case 12:
                    var stoker = Foe("Le Chauffeur");
                    Check(stoker.Current is not (EnemyBrain.State.Dormant or EnemyBrain.State.Dead), "le Chauffeur se lève");
                    Check(boiler.Sealed, "la chaufferie se referme");
                    var bulbs = All<GridLight>().SelectMany(g => g.lights).Where(l => l && l.gameObject.name == "Ampoule").ToArray();
                    int burning = bulbs.Count(l => l.gameObject.activeInHierarchy), close = bulbs.Count(l => !l.gameObject.activeInHierarchy && Vector3.Distance(l.transform.position, p.transform.position) < 7f && Mathf.Abs(l.transform.position.y - p.transform.position.y) < 4f);
                    Check(burning > 0 && burning < bulbs.Length / 2, $"les lampes des pièces fermées sont éteintes ({burning} allumées sur {bulbs.Length}, {close} éteintes à moins de 7 m)");
                    float had = stoker.Hp; Hit(stoker, 50f);
                    Check(Mathf.Approximately(had, stoker.Hp), "ses foyers le protègent");
                    foreach (var r in All<ShieldRelay>()) r.Interact(p);
                    wait = Time.time + 0.3f;
                    break;
                case 13:
                    var dying = Foe("Le Chauffeur");
                    for (int i = 0; i < 80 && dying.Current != EnemyBrain.State.Dead; i++) Hit(dying, 12f);
                    Check(dying.Current == EnemyBrain.State.Dead, "tirages fermés, il tombe");
                    wait = Time.time + 0.5f;
                    break;
                case 14:
                    Take(p, "mira_band");
                    Check(Objectives.Leads(gm).Count == 0, $"plus aucune piste à la fin ({string.Join(" / ", Objectives.Leads(gm))})");
                    All<SceneExit>().First(x => string.IsNullOrEmpty(x.targetScene)).Interact(p);
                    Check(ended, "le monte-charbon termine le niveau");
                    Finish();
                    break;
            }
        }

        static void Toggle(Player p, string id)
        {
            var s = All<StateSwitch>().First(x => x.id == id); bool was = s.On; s.Interact(p);
            Check(s.On != was, $"{id} : {(s.On ? "ouverte" : "fermée")}");
        }

        /// <summary>Depuis le départ, portes ignorées : tout ce qui s'utilise a un sol accessible à portée de main.</summary>
        static void Reach(Player p)
        {
            NavMesh.SamplePosition(p.transform.position, out var start, 1.5f, NavMesh.AllAreas);
            var path = new NavMeshPath(); int n = 0;
            foreach (var it in Object.FindObjectsByType<Interactable>())
            {
                // les bains et le séchoir ne sont reliés à pied que par la porte au verrou : portes ignorées, ils le sont aussi
                var at = it.FocusPosition; float y = Mathf.Round((at.y - 1f) / Up) * Up; bool ok = false; string why = "aucun sol à portée";
                for (int i = 0; i < 40 && !ok; i++)
                {
                    var o = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * (0.4f + 0.35f * (i / 8));
                    if (!NavMesh.SamplePosition(new Vector3(at.x, y, at.z) + o, out var hit, 0.35f, NavMesh.AllAreas) || !it.InReach(hit.position + Vector3.up * 1.1f)) continue;
                    ok = NavMesh.CalculatePath(start.position, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                    if (!ok) { why = "pas de chemin"; continue; }
                    ok = !Interactor.Hidden(hit.position + Vector3.up * 1.1f, it, p.transform, ~0);
                    if (!ok) why = "masqué";
                }
                n++;
                if (!ok) Check(false, $"inaccessible à pied ({why}) : {it.name} {at}");
            }
            report.AppendLine($"[info] accès vérifié pour {n} objets utilisables");
        }

        /// <summary>Le héros monte vraiment l'escalier, du sous-sol à l'étage, puis redescend.</summary>
        static void Climb(Player p)
        {
            var cc = p.GetComponent<CharacterController>();
            bool Walk(params Vector3[] way)
            {
                foreach (var to in way)
                {
                    var d = to - p.transform.position; d.y = 0f; int n = Mathf.CeilToInt(d.magnitude / 0.05f);
                    for (int i = 0; i < n; i++) cc.Move(d / n + Vector3.down * 0.06f);
                    var left = to - p.transform.position;
                    if (new Vector2(left.x, left.z).magnitude > 0.35f || Mathf.Abs(left.y) > 0.35f) { Check(false, $"escalier : bloqué en {p.transform.position:F2}, attendu {to:F2}"); return false; }
                }
                return true;
            }
            var up = new System.Collections.Generic.List<Vector3>();
            foreach (float y in new[] { Down, 0f })
                up.AddRange(new[] { new Vector3(46.85f, y, 10.7f), new Vector3(46.85f, y + 2.75f, 15.1f), new Vector3(45.65f, y + 2.75f, 15.1f), new Vector3(45.65f, y + 5.5f, 10.7f) });
            Go(p, new Vector3(46.8f, Down, 8.7f));
            if (Walk(up.ToArray())) Check(true, "le héros monte du sous-sol à l'étage par l'escalier");
            up.Reverse();
            if (Walk(up.ToArray())) Check(true, "… et redescend");
        }

        static void Plan(GameManager gm)
        {
            var map = Object.FindAnyObjectByType<LevelMap>();
            foreach (var (at, name) in new[] { (new Vector3(20f, 0f, 8.7f), "Rez-de-chaussée"), (W(10f, 7f), "Aile ouest"), (new Vector3(55f, Up, 8f), "Étage"), (new Vector3(65f, Down, 45f), "Sous-sol") })
            {
                bool found = map.Locate(at, out int floor, out _, out _);
                Check(found && map.floors[floor].name == name, $"carte : {name} ({(found ? map.floors[floor].name : "nulle part")})");
            }
        }

        static void Finish()
        {
            Time.timeScale = 1f;
            EditorApplication.update -= Tick;
            SessionState.EraseBool(Key);
            report.AppendLine(failures == 0 ? "TOUT PASSE" : $"{failures} ÉCHEC(S)");
            File.WriteAllText($"{Out}/sanatorium_rapport.txt", report.ToString());
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }
    }
}
