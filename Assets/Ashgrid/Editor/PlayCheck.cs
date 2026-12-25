using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.HighDefinition;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Contrôle en jeu, en mode batch : lance l'hôpital, met le héros face au Grillé dans l'accueil,
    /// et photographie la poursuite (vue du héros et vue de côté) en notant l'état, la vitesse et la distance.
    /// Vérifie aussi que les sons sont branchés. Images et rapport dans Logs/Ashgrid/jeu_*.
    /// Lancement : Unity -batchmode -projectPath … -executeMethod Ashgrid.EditorTools.PlayCheck.RunBatch
    /// (sans -quit : le contrôle quitte Unity lui-même).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayCheck
    {
        const string Key = "ashgrid.playcheck";
        const string Out = "Logs/Ashgrid";
        static readonly float[] Shots = { 0.35f, 0.7f, 1.2f, 1.7f, 2.2f, 2.7f, 3.2f, 3.7f, 4.3f };

        static float start = -1f, deadline, nightT = -1f, meleeT = -1f, lastSwing = -1f;
        static int shot, night, swings, pose;
        static float endT = -1f;
        static bool carryShot;
        static float huskHp;
        static bool meleeDone;
        static EnemyBrain husk;
        static Camera side, close;
        static readonly float[] SwingAt = { 0.4f, 1.5f, 2.6f, 3.7f };
        static readonly float[] PoseAt = { 0.2f, 0.31f, 0.42f };   // armé, impact, fin du geste
        static readonly StringBuilder report = new();

        static PlayCheck()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void RunBatch()
        {
            ShaderUtil.allowAsyncCompilation = false;
            Directory.CreateDirectory(Out);
            EditorSceneManager.OpenScene("Assets/Ashgrid/Scenes/Hopital_RDC.unity", OpenSceneMode.Single);
            foreach (var hud in Object.FindObjectsByType<HudGui>()) hud.showTitle = false;   // pas d'écran titre
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (deadline <= 0f) deadline = (float)EditorApplication.timeSinceStartup + 120f;
            if (EditorApplication.timeSinceStartup > deadline) Finish(3, "délai dépassé");
            if (!EditorApplication.isPlaying) return;
            var gm = GameManager.Instance;
            if (!gm || !gm.Player) return;
            if (start < 0f)
            {
                if (Time.frameCount < 10) return;   // le temps que tout démarre
                Setup(gm);
                start = Time.time;
                return;
            }
            float t = Time.time - start;
            if (shot < Shots.Length && t >= Shots[shot])
            {
                Capture(gm, t);
                shot++;
            }
            if (shot < Shots.Length) return;
            if (!meleeDone) Melee(gm);
            else Night(gm);
        }

        /// <summary>Le pied-de-biche : le Grillé à 1,8 m, quatre coups ; PV, état et recul notés, gestes photographiés.</summary>
        static void Melee(GameManager gm)
        {
            var p = gm.Player;
            if (meleeT < 0f)
            {
                var crow = gm.items ? gm.items.Get("crowbar") : null;
                if (crow && !p.Inventory.Has(crow)) p.Inventory.Add(crow, 1);
                if (p.Health) p.Health.SetHp(p.Health.MaxHp);
                p.Teleport(new Vector3(17.6f, 0f, 13.4f), 90f);
                if (husk)
                {
                    var a = husk.GetComponent<NavMeshAgent>();
                    var at = new Vector3(19.4f, 0f, 13.3f);
                    if (a && a.isOnNavMesh) a.Warp(at); else husk.transform.position = at;
                    husk.transform.rotation = Quaternion.LookRotation(p.transform.position - at);
                    huskHp = husk.Hp;
                }
                close = new GameObject("Camera rapprochee").AddComponent<Camera>();
                close.gameObject.AddComponent<HDAdditionalCameraData>();
                close.fieldOfView = 50f; close.nearClipPlane = 0.05f; close.enabled = false;
                close.transform.position = new Vector3(18.3f, 1.35f, 11.1f);
                close.transform.LookAt(new Vector3(18.3f, 1.15f, 13.4f));
                report.AppendLine($"[Pied-de-biche] en main : {(p.Weapon.HasMelee ? "oui" : "NON")}, Grillé {huskHp:0} PV");
                // celui qui attend dans le sas, posé au sol (une lampe d'appoint, le temps de la photo)
                var lying = Object.FindObjectsByType<Pickup>().FirstOrDefault(k => k.item == crow);
                if (lying)
                {
                    var at = lying.transform.position;
                    close.transform.position = at + new Vector3(0.55f, 0.75f, -0.55f);
                    close.transform.LookAt(at + Vector3.up * 0.03f);
                    var lamp = new GameObject("Lampe photo").AddComponent<Light>();
                    lamp.type = LightType.Point; lamp.lightUnit = UnityEngine.Rendering.LightUnit.Candela;
                    lamp.intensity = 25f; lamp.range = 3f; lamp.transform.position = at + new Vector3(0.3f, 1.2f, -0.4f);
                    File.WriteAllBytes($"{Out}/coup_sol.png", PackPreview.Grab(close, 800, 450).EncodeToPNG());
                    Object.DestroyImmediate(lamp.gameObject);
                    report.AppendLine($"[Pied-de-biche] au sol dans le sas : {at}");
                }
                else report.AppendLine("[Pied-de-biche] au sol : INTROUVABLE");
                close.transform.position = new Vector3(18.3f, 1.35f, 11.1f);
                close.transform.LookAt(new Vector3(18.3f, 1.15f, 13.4f));
                meleeT = Time.time;
                return;
            }
            float t = Time.time - meleeT;
            var w = p.Weapon;
            if (!carryShot && t > 0.15f)
            {
                File.WriteAllBytes($"{Out}/coup_0_porte.png", PackPreview.Grab(close, 800, 450).EncodeToPNG());
                carryShot = true;
            }
            bool alive = husk && husk.Current != EnemyBrain.State.Dead;
            if (lastSwing < 0f && swings < SwingAt.Length && t >= SwingAt[swings] && w.SwingT < 0f && alive)
            {
                if (p.Health) p.Health.SetHp(p.Health.MaxHp);   // on teste le coup, pas la survie du héros
                w.Swing();
                lastSwing = Time.time; swings++; pose = 0;
                return;
            }
            if (lastSwing > 0f)
            {
                // les trois poses (élan, impact, fin du geste) des deux premiers coups
                if (swings <= 2 && pose < PoseAt.Length && w.SwingT >= PoseAt[pose])
                {
                    File.WriteAllBytes($"{Out}/coup_{swings}_{pose + 1}_proche.png", PackPreview.Grab(close, 800, 450).EncodeToPNG());
                    File.WriteAllBytes($"{Out}/coup_{swings}_{pose + 1}_cote.png", PackPreview.Grab(side, 640, 360).EncodeToPNG());
                    pose++;
                }
                if (Time.time - lastSwing > 0.5f)
                {
                    float d = husk ? Vector3.Distance(husk.transform.position, p.transform.position) : -1f;
                    report.AppendLine($"[Pied-de-biche] coup {swings} : Grillé {(husk ? husk.Hp : -1f):0} PV (-{huskHp - (husk ? husk.Hp : 0f):0}), état={(husk ? husk.Current.ToString() : "?")}, distance={d:0.00} m");
                    if (husk) huskHp = husk.Hp;
                    lastSwing = -1f;
                }
                return;
            }
            if (alive && swings < SwingAt.Length) return;
            if (endT < 0f) { endT = Time.time; return; }
            if (Time.time - endT < 1.2f) return;
            File.WriteAllBytes($"{Out}/coup_fin_cote.png", PackPreview.Grab(side, 640, 360).EncodeToPNG());
            report.AppendLine($"[Pied-de-biche] fin : {swings} coups, Grillé {(alive ? "debout" : "à terre")}");
            if (husk && !alive) report.AppendLine($"[Sang] il {(husk.Feigning ? "va se relever" : "est mort")}, sang : {(husk.Blood ? "oui" : "non")} {(husk.Feigning == !husk.Blood ? "(ok)" : "ÉCHEC")}");
            meleeDone = true;
        }

        /// <summary>Puis la nuit, en vrai jeu : toilettes (néons morts), pile vide, lampe allumée puis éteinte.</summary>
        static void Night(GameManager gm)
        {
            var p = gm.Player;
            if (nightT < 0f)
            {
                if (husk) husk.gameObject.SetActive(false);
                p.Teleport(new Vector3(22.2f, 0f, 6.6f), 180f);
                if (p.Lamp) p.Lamp.Restore(0f, true);
                nightT = Time.time;
                return;
            }
            float t = Time.time - nightT;
            var cam = p.Cam ? p.Cam.Camera : Camera.main;
            if (night == 0 && t > 1.0f)
            {
                File.WriteAllBytes($"{Out}/jeu_nuit_fond_de_pile.png", PackPreview.Grab(cam, 960, 540).EncodeToPNG());
                if (p.Lamp) p.Lamp.Restore(0f, false);
                night = 1;
            }
            else if (night == 1 && t > 1.4f)
            {
                File.WriteAllBytes($"{Out}/jeu_nuit_sans_lampe.png", PackPreview.Grab(cam, 960, 540).EncodeToPNG());
                if (p.Lamp) p.Lamp.Restore(p.Lamp.Capacity, true);
                night = 2;
            }
            else if (night == 2 && t > 1.8f)
            {
                File.WriteAllBytes($"{Out}/jeu_nuit_lampe.png", PackPreview.Grab(cam, 960, 540).EncodeToPNG());
                night = 3; nightT = Time.time;
            }
            else if (night >= 3 && Stance(p, t))
            {
                bool ok = FusePanel(gm, p) & stanceOk;
                var stuck = ClinicCheck.GlassLeft();
                report.AppendLine($"[Portes] vitres figées : {(stuck.Count == 0 ? "aucune" : string.Join(", ", stuck))}");
                var doors = DoorCheck.Problems(out int swung);
                report.AppendLine($"[Portes] {swung} battantes poussées des deux côtés : {(doors.Count == 0 ? "toutes s'ouvrent vers l'avant (ok)" : "\n  " + string.Join("\n  ", doors))}");
                if (stuck.Count > 0 || doors.Count > 0 || husk && husk.Feigning == husk.Blood && husk.Current == EnemyBrain.State.Dead) ok = false;
                Finish(ok ? 0 : 4, ok ? "terminé" : "ÉCHEC : voir [Repos], [Visée], [Tableau], [Portes] ou [Sang]");
            }
        }

        static bool stanceOk = true;
        static Vector3 footL, footR, hand;
        static float facing;

        /// <summary>À l'arrêt, les pieds ne bougent pas ; en visant, la vue vient se placer dans le dos du héros.</summary>
        static bool Stance(Player p, float t)
        {
            Transform B(string n) => p.GetComponentsInChildren<Transform>().First(x => x.name == n);
            if (night == 3)
            {
                p.Teleport(new Vector3(17.6f, 0f, 13.4f), 90f);
                night = 4;
            }
            else if (night == 4 && t > 1.2f) { footL = B("LeftFoot").position; footR = B("RightFoot").position; hand = B("LeftHand").position; night = 5; }
            else if (night == 5 && t > 2.4f)
            {
                float feet = Mathf.Max(Vector3.Distance(footL, B("LeftFoot").position), Vector3.Distance(footR, B("RightFoot").position));
                bool ok = feet < 0.002f && B("LeftToeBase").position.y < 0.12f;
                report.AppendLine($"[Repos] pieds : {feet * 1000f:0.0} mm de mouvement en 1,2 s, main : {Vector3.Distance(hand, B("LeftHand").position) * 1000f:0.0} mm, orteils à {B("LeftToeBase").position.y:0.00} m {(ok ? "(ok)" : "ÉCHEC")}");
                stanceOk &= ok;
                var lamp = new GameObject("Lampe photo").AddComponent<Light>();
                lamp.gameObject.AddComponent<HDAdditionalLightData>();
                lamp.type = LightType.Point; lamp.lightUnit = UnityEngine.Rendering.LightUnit.Candela; lamp.intensity = 40f; lamp.range = 6f;
                lamp.transform.position = p.transform.position + new Vector3(1.6f, 2f, -1.4f);
                int i = 0;
                foreach (var from in new[] { new Vector3(2.2f, 1.2f, -0.7f), new Vector3(0.1f, 1.2f, -2.3f) })
                {
                    close.transform.position = p.transform.position + from; close.transform.LookAt(p.transform.position + Vector3.up * 0.9f);
                    File.WriteAllBytes($"{Out}/repos_{i++}.png", PackPreview.Grab(close, 500, 700).EncodeToPNG());
                }
                Object.DestroyImmediate(lamp.gameObject);
                facing = p.transform.eulerAngles.y;
                p.Cam.SnapBehind(facing + 130f);
                p.Weapon.ForceAim = true;
                night = 6; nightT = Time.time;
            }
            else if (night == 6 && t > 1f)
            {
                float cam = Mathf.Abs(Mathf.DeltaAngle(p.Cam.Yaw, facing)), body = Mathf.Abs(Mathf.DeltaAngle(p.transform.eulerAngles.y, facing));
                bool ok = p.Weapon.Aiming && cam < 2f && body < 2f;
                report.AppendLine($"[Visée] vue tournée de 130° puis visée : écart de la vue {cam:0.0}°, du héros {body:0.0}° {(ok ? "(ok)" : "ÉCHEC")}");
                stanceOk &= ok;
                p.Weapon.ForceAim = false;
                // le plus loin devant le héros, le plus proche dans son dos
                duo = EnemyBrain.All.Where(e => e.Current != EnemyBrain.State.Dead).OrderByDescending(e => e.Current == EnemyBrain.State.Dormant).Take(2).ToArray();
                foreach (var e in duo) e.Wake();
                if (duo.Length < 2) { report.AppendLine("[Visée] ÉCHEC : pas deux monstres debout pour l'essai"); stanceOk = false; return true; }
                Put(duo[0], p.transform.position + Vector3.right * 5f); Put(duo[1], p.transform.position + Vector3.left * 3f);
                p.Cam.SnapBehind(90f);
                night = 7; nightT = Time.time;
            }
            else if (night == 7 && t > 0.1f) { p.Weapon.ForceAim = true; night = 8; nightT = Time.time; }
            else if (night == 8 && t > 0.7f)
            {
                var hits = Physics.RaycastAll(p.Cam.AimRay, 20f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.transform.IsChildOf(p.transform)).OrderBy(h => h.distance).ToArray();
                var on = hits.Length > 0 ? hits[0].transform.GetComponentInParent<EnemyBrain>() : null;
                bool ok = p.Weapon.Aiming && on == duo[1];
                report.AppendLine($"[Visée] un monstre à {Vector3.Distance(p.transform.position, duo[0].transform.position):0.0} m devant, un à {Vector3.Distance(p.transform.position, duo[1].transform.position):0.0} m derrière : le viseur est sur {(on == duo[1] ? "le plus proche" : on == duo[0] ? "le plus loin" : hits.Length > 0 ? hits[0].transform.name : "rien")} {(ok ? "(ok)" : "ÉCHEC")}");
                File.WriteAllBytes($"{Out}/visee_auto.png", PackPreview.Grab(p.Cam.Camera, 960, 540).EncodeToPNG());
                stanceOk &= ok;
                p.Weapon.ForceAim = false;
                // le plus proche passe derrière un mur : c'est l'autre qui doit être visé
                bool hidden = false;
                foreach (var side in new[] { Vector3.forward, Vector3.back })
                    for (float d = 1.5f; d < 4.5f && !hidden; d += 0.5f)
                    {
                        var at = p.transform.position + side * d;
                        if (!Physics.Linecast(p.ChestPosition, at + Vector3.up * 1.2f, out var wall, ~0, QueryTriggerInteraction.Ignore) || wall.transform.IsChildOf(p.transform) || wall.transform.GetComponentInParent<EnemyBrain>()) continue;
                        if (!UnityEngine.AI.NavMesh.SamplePosition(at, out var spot, 0.3f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                        Put(duo[1], spot.position); hidden = true;
                    }
                if (!hidden) { report.AppendLine("[Visée] ÉCHEC : pas d'endroit derrière un mur pour l'essai"); stanceOk = false; return true; }
                Put(duo[0], p.transform.position + Vector3.right * 5f);
                night = 9; nightT = Time.time;
            }
            else if (night == 9 && t > 0.2f) { p.Weapon.ForceAim = true; night = 10; nightT = Time.time; }
            else if (night == 10 && t > 0.1f)
            {
                bool ok = p.Cam.Aimed == duo[0];
                report.AppendLine($"[Visée] un monstre à {Vector3.Distance(p.transform.position, duo[1].transform.position):0.0} m derrière un mur, un autre à {Vector3.Distance(p.transform.position, duo[0].transform.position):0.0} m en vue : {(p.Cam.Aimed == duo[0] ? "celui en vue" : p.Cam.Aimed ? "celui derrière le mur" : "aucun")} est visé {(ok ? "(ok)" : "ÉCHEC")}");
                stanceOk &= ok;
                p.Weapon.ForceAim = false;
                foreach (var e in duo) e.gameObject.SetActive(false);
                return true;
            }
            return false;
        }

        static EnemyBrain[] duo;

        static void Put(EnemyBrain e, Vector3 at) { e.SpeedFactor = 0f; e.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(at); }

        /// <summary>Le tableau de la radiologie : contre le mur, proposé au héros, et le fusible apparaît dans son logement.</summary>
        static bool FusePanel(GameManager gm, Player p)
        {
            var s = Object.FindObjectsByType<ItemSocket>().First(x => x.powerZone == "radiologie");
            var at = s.transform.position;
            float back = Physics.Raycast(at + new Vector3(0f, 0.55f, 0.6f), Vector3.back, out var wall, 2f, ~0, QueryTriggerInteraction.Ignore) ? s.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.z) - wall.point.z : 9f;
            bool seen = !Interactor.Hidden(new Vector3(at.x, 1.1f, at.z + 1.1f), s, null, ~0);
            var lamp = new GameObject("Lampe photo").AddComponent<Light>();
            lamp.gameObject.AddComponent<HDAdditionalLightData>();
            lamp.type = LightType.Point; lamp.lightUnit = UnityEngine.Rendering.LightUnit.Candela; lamp.intensity = 12f; lamp.range = 4f;
            lamp.transform.position = at + new Vector3(-0.5f, 0.6f, 1.3f);
            close.transform.position = at + new Vector3(-0.25f, 0.15f, 1.25f); close.transform.LookAt(at + Vector3.right * 0.15f);
            p.Teleport(at + new Vector3(-2.5f, -at.y, 1.2f), 90f);
            File.WriteAllBytes($"{Out}/tableau_vide.png", PackPreview.Grab(close, 960, 640).EncodeToPNG());
            bool empty = s.showWhenDone && !s.showWhenDone.activeSelf;
            var fuse = gm.items.Get("fuse");
            p.Inventory.Bag.Clear(); p.Inventory.Add(fuse, 1);
            s.Interact(p);
            bool full = s.Done && s.showWhenDone && s.showWhenDone.activeSelf && PowerGrid.IsOn("radiologie");
            File.WriteAllBytes($"{Out}/tableau_plein.png", PackPreview.Grab(close, 960, 640).EncodeToPNG());
            report.AppendLine($"[Tableau] écart au mur {back:0.000} m, proposé : {(seen ? "oui" : "NON")}, logement vide au départ : {(empty ? "oui" : "NON")}, fusible en place et courant rétabli : {(full ? "oui" : "NON")}");
            return seen && empty && full && Mathf.Abs(back) < 0.03f;
        }

        static void Setup(GameManager gm)
        {
            var p = gm.Player;
            // le héros dans l'accueil, le Grillé du couloir posé en face, à 6,5 m, tourné vers lui
            p.Teleport(new Vector3(16.6f, 0f, 13.6f), 100f);
            husk = Object.FindObjectsByType<EnemyBrain>().FirstOrDefault(e => e.name.StartsWith("Grillé du couloir"));
            if (husk)
            {
                var a = husk.GetComponent<NavMeshAgent>();
                var at = new Vector3(23.0f, 0f, 12.6f);
                if (a && a.isOnNavMesh) a.Warp(at); else husk.transform.position = at;
                husk.transform.rotation = Quaternion.LookRotation(p.transform.position - at);
            }
            // vue de côté, depuis le sud de l'accueil
            side = new GameObject("Camera de cote").AddComponent<Camera>();
            side.gameObject.AddComponent<HDAdditionalCameraData>();
            side.fieldOfView = 58f; side.nearClipPlane = 0.05f; side.enabled = false;
            side.transform.position = new Vector3(19.8f, 1.5f, 10.35f);
            side.transform.LookAt(new Vector3(19.8f, 0.9f, 13.4f));

            // sons : sont-ils branchés ?
            var sources = Object.FindObjectsByType<AudioSource>();
            int withClip = sources.Count(s => s.clip), playing = sources.Count(s => s.isPlaying);
            report.AppendLine($"[Jeu] sources sonores : {sources.Length}, avec un son : {withClip}, en lecture : {playing}");
            foreach (var e in Object.FindObjectsByType<EnemyBrain>())
                report.AppendLine($"[Jeu] {e.name} : voix {(e.voice ? "oui" : "NON")}, cris {Len(e.idleClips)}/{Len(e.chaseClips)}/{Len(e.hurtClips)}, alerte {(e.alertClip ? "oui" : "NON")}, attaque {(e.attackClip ? "oui" : "NON")}");
            var amb = Object.FindAnyObjectByType<AmbientAudio>();
            report.AppendLine($"[Jeu] ambiance : {(amb ? "oui" : "NON")}");
            var steps = Object.FindAnyObjectByType<Footsteps>();
            report.AppendLine($"[Jeu] pas du héros : {(steps ? "oui" : "NON")}");
            report.AppendLine($"[Jeu] lampe : {(p.Lamp && p.Lamp.Light.enabled ? "allumée" : "éteinte")}, Grillé : {(husk ? husk.archetype.chase + " m/s en chasse" : "INTROUVABLE")}");
        }

        static int Len(AudioClip[] a) => a == null ? 0 : a.Count(c => c);

        static void Capture(GameManager gm, float t)
        {
            var p = gm.Player;
            if (husk)
            {
                var a = husk.GetComponent<NavMeshAgent>();
                float d = Vector3.Distance(husk.transform.position, p.transform.position);
                report.AppendLine($"[Jeu] t={t:0.00}s état={husk.Current} vitesse={(a && a.enabled ? a.velocity.magnitude : 0f):0.00} m/s distance={d:0.00} m hurle={husk.Screeching} ruée={husk.Lunging} PV héros={(p.Health ? p.Health.Hp : -1f):0}");
            }
            var main = p.Cam ? p.Cam.Camera : Camera.main;
            if (main) File.WriteAllBytes($"{Out}/jeu_{shot:00}_heros.png", PackPreview.Grab(main, 640, 360).EncodeToPNG());
            if (side) File.WriteAllBytes($"{Out}/jeu_{shot:00}_cote.png", PackPreview.Grab(side, 640, 360).EncodeToPNG());
        }

        static void Finish(int code, string why)
        {
            EditorApplication.update -= Tick;
            SessionState.EraseBool(Key);
            report.AppendLine($"[Jeu] fin : {why}");
            File.WriteAllText($"{Out}/jeu_rapport.txt", report.ToString());
            Debug.Log(report.ToString());
            EditorApplication.Exit(code);
        }
    }
}
