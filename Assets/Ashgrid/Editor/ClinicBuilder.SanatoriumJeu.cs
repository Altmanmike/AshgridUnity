using System.Collections.Generic;
using System.Linq;
using UnityEditor.Events;
using UnityEngine;
using DoorDef = Ashgrid.EditorTools.HospitalBuilder.DoorDef;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Le jeu du sanatorium : énigmes, ennemis, objets. Les énigmes évitent ce que le genre a usé (codes, statues, horloges, produits,
    /// suites d'interrupteurs) ; elles se servent du lieu : une veilleuse qu'un lit appelle, des malades qu'on ne doit pas réveiller,
    /// le vent, le souffle des conduites, une peinture qu'on ne voit que lampe éteinte.
    /// </summary>
    public static partial class ClinicBuilder
    {
        const string CallFlag = "appel:aile";
        static readonly List<NurseCall> calls = new();
        static StatePuzzle sanaWind;

        static Door SD(DoorDef d) => SanaDoor(cur.name, d);
        static ItemDefinition Item(DataImporter.Result data, string id) => data.items.Get(id);

        /// <summary>Un appareil accroché au mur, à « y » mètres du sol (il ne compte pas comme un meuble).</summary>
        static GameObject Hang(Side side, float wall, float along, float y, string model, string label = null)
        {
            var go = Against(side, wall, along, model, label);
            cur.placed.Remove(go);
            go.transform.position += Vector3.up * y;
            foreach (var t in go.GetComponentsInChildren<Transform>()) UnityEditor.GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            return go;
        }

        /// <summary>La zone qu'on vise pour se servir d'un appareil, et le point où s'affiche l'invite.</summary>
        static T Use<T>(GameObject go, Vector3 focus, float size = 0.4f) where T : Interactable
        {
            var f = new GameObject("Prise").transform; f.SetParent(go.transform); f.position = focus;
            var box = f.gameObject.AddComponent<SphereCollider>(); box.isTrigger = true; box.radius = size;
            var it = f.gameObject.AddComponent<T>();
            return it;
        }

        static void Plate(string text, Vector3 at, float yaw, float size = 0.014f)
        {
            Label(cur.fixedRoot, text, at);
            var t = cur.fixedRoot.Find("Étiquette " + text);
            t.rotation = Quaternion.Euler(0f, yaw, 0f);   // 0 : se lit en regardant vers le nord
            t.GetComponent<TextMesh>().characterSize = size;
        }

        static void Pipe(DataImporter.Result data, Side side, float wall, float along, string heard, string clip)
        {
            var go = Hang(side, wall, along, 0f, "s_conduite", "Conduite de vapeur");
            var b = BoundsOf(go);
            var into = Quaternion.Euler(0f, (float)side, 0f) * Vector3.back;
            var p = Use<ListenPoint>(go, new Vector3(b.center.x, 1.35f, b.center.z) + into * 0.16f, 0.3f);
            p.stethoscope = Item(data, "stethoscope"); p.heard = heard;
            p.audioSource = SoundWiring.Source3D(p.gameObject, 1f, 6f);
            p.clip = clip != null ? SoundForge.Clip(clip) : null;
        }

        /// <summary>Le dessus du meuble qui se trouve là (plateau, matelas), ou le sol.</summary>
        static Vector3 Rest(float x, float z)
        {
            float top = 0f;
            foreach (var f in cur.placed)
            {
                var b = BoundsOf(f);
                if (x < b.min.x || x > b.max.x || z < b.min.z || z > b.max.z) continue;
                foreach (var mf in f.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mf.sharedMesh) continue;
                    var tmp = mf.gameObject.AddComponent<MeshCollider>(); tmp.sharedMesh = mf.sharedMesh;
                    if (tmp.Raycast(new Ray(new Vector3(x, 1.7f, z), Vector3.down), out var hit, 1.7f)) top = Mathf.Max(top, hit.point.y);
                    Object.DestroyImmediate(tmp);
                }
            }
            return new Vector3(x, top, z);
        }

        /// <summary>Une bouteille, une boîte ou des cartouches posées avec un nom de sauvegarde propre au sanatorium.</summary>
        static void SanaShells(DataImporter.Result data, int n, Vector3 at, string where)
        {
            var pk = HospitalBuilder.Item(cur.liveRoot, data.items.Get("shell"), n, at, null, prefab: WeaponFactory.ShellsGround());
            pk.saveId = "sana-shell-" + where;
        }

        // === rez-de-chaussée =======================================================================================

        static void PlayGround(DataImporter.Result data)
        {
            Doc(data, "sana_accueil", Rest(52.5f, 12.9f));
            // les cordons d'appel, au-dessus de chaque lit des chambres 2 à 8
            for (int i = 0; i < 7; i++)
            {
                float x = 5f * i;
                var cord = Hang(Side.East, x + 5f, 3.3f, 1.85f, "s_cordon", "Cordon d'appel");
                var call = Use<NurseCall>(cord, new Vector3(x + 4.8f, 1.2f, 3.3f), 0.35f);
                call.range = 1.9f;
                call.flag = CallFlag;
                call.audioSource = SoundWiring.Source3D(call.gameObject, 1f, 14f); call.ringClip = SoundForge.Clip("sonnette");
                call.bed = new GameObject("Devant le lit").transform; call.bed.SetParent(cur.liveRoot); call.bed.position = new Vector3(x + 2.9f, 0f, 4.8f);
                calls.Add(call);
            }
            Doc(data, "sana_veilleuse", Rest(12.05f, 13.6f));
            Key(data, "thermometer", Rest(12.05f, 13.05f));

            Doc(data, "sana_auscultation", Rest(67f, 3.9f));
            Doc(data, "sana_radium", Rest(60.5f, 2.1f));
            Steps();
            Pipe(data, Side.East, 60f, 1.4f, "Un souffle clair, régulier, comme un dormeur. La conduite du HALL va bien.", "souffle");
            Pipe(data, Side.North, 30f, 58.6f, "Rien. Pas même le vôtre. La conduite des CUISINES est morte depuis longtemps.", null);

            Supply(data, "ammo", 8, Rest(52.3f, 11.6f), "medicine_box_C");
            Supply(data, "bandage", 1, Rest(26.9f, 3f)); Supply(data, "alcohol", 1, Rest(68.9f, 9.6f), "medicine_small_B");
            Supply(data, "heal", 1, Rest(69.45f, 12.6f), "medicine_small_A");
            Supply(data, "ammo", 8, Rest(64.5f, 12.5f), "medicine_box_C");
            Supply(data, "heal", 1, Rest(57.6f, 26f), "medicine_small_A");
            SanaShells(data, 4, Rest(52.4f, 26.05f), "cuisine");
            SanaShells(data, 8, Rest(61.3f, 31.6f), "secret"); Supply(data, "battery", 1, Rest(62f, 31.2f)); Supply(data, "dressing", 1, Rest(61.7f, 32f), "medicine_box_B");
            Supply(data, "battery", 1, Rest(39.45f, 3.7f));

            Spawn(data, "Grillé du long couloir", "husk", 22f, 8.7f, false, "Grille");
            Spawn(data, "Grillé des cuisines", "husk", 55.4f, 28.2f, false, "Grille");
            Spawn(data, "Grillé du four", "husk", 56f, 36.6f, true, "Grille").GetComponent<EnemyBrain>();
            Spawn(data, "Rampeur de la buanderie", "skitter", 62.4f, 37.6f, false, "Rampeur", 0.85f);
            Spawn(data, "Grillé du laboratoire", "husk", 67.4f, 11.8f, false, "Grille");
        }

        /// <summary>Les pas au radium : de la chambre noire à la buanderie, visibles lampe éteinte.</summary>
        static void Steps()
        {
            var way = new[] { new Vector3(61.3f, 0f, 3.4f), new Vector3(61.4f, 0f, 1.6f) };
            var path = new[]
            {
                new Vector3(63.6f, 0f, 1.2f), new Vector3(64f, 0f, 5.5f), new Vector3(63.4f, 0f, 8.7f), new Vector3(58f, 0f, 9f), new Vector3(53.8f, 0f, 14f), new Vector3(53.6f, 0f, 21.4f),
                new Vector3(55.4f, 0f, 24f), new Vector3(55.6f, 0f, 29f), new Vector3(53f, 0f, 31f), new Vector3(56f, 0f, 34f), new Vector3(58.4f, 0f, 38.9f), new Vector3(61.4f, 0f, 38.8f), new Vector3(61.6f, 0f, 32.6f),
            };
            _ = way;
            var m = SanatoriumFactory.Glowing("trace_pas");
            var root = new GameObject("Pas au radium").transform; root.SetParent(cur.liveRoot);
            float left = 0f; int n = 0;
            for (int i = 0; i + 1 < path.Length; i++)
            {
                var d = path[i + 1] - path[i]; float len = d.magnitude; d /= len;
                for (float s = left; s < len; s += 0.72f)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(q.GetComponent<Collider>());
                    q.name = "Pas"; q.transform.SetParent(root);
                    bool right = n++ % 2 == 0;
                    q.transform.position = path[i] + d * s + Vector3.Cross(Vector3.up, d) * (right ? 0.11f : -0.11f) + Vector3.up * 0.02f;
                    q.transform.rotation = Quaternion.LookRotation(Vector3.down, d);
                    q.transform.localScale = new Vector3(right ? 0.17f : -0.17f, 0.31f, 1f);
                    q.GetComponent<Renderer>().sharedMaterial = m;
                    q.AddComponent<PhosphorTrace>();
                    left = s + 0.72f - len;
                }
            }
        }

        // === aile ouest =============================================================================================

        static void PlayWing(DataImporter.Result data)
        {
            var door = SD(WingDoor);
            door.requiredFlags = new[] { CallFlag }; door.openWhenUnlocked = true;
            door.flagMessage = "« Aile ouest. La veilleuse garde la clé. » Derrière, quelqu'un marche.";
            var nurse = Spawn(data, "La Veilleuse", "night_nurse", 46f, 8.7f, false, "Grille", 1.06f);
            nurse.saveId = "veilleuse"; nurse.wanderRadius = 2f;
            Cap(nurse);
            foreach (var c in calls) c.nurse = nurse;

            // les endormies : plaque du lit, température ; une seule tient la clé
            var beds = new (int bed, string plate, string reading, bool holds)[]
            {
                (1, "BERTHE", "41,8. Elle brûle. Ses yeux bougent sous les paupières.", false), (3, "AGATHE", "12,0. La température de la nuit.", false),
                (4, "ODILE", "36,9. Une température de vivante.", true), (6, "JEANNE", "12,0. Le mercure n'a pas bougé.", false), (7, "MARTHE", "43,1. Le verre se fend.", false),
            };
            foreach (var (bed, plate, reading, holds) in beds)
            {
                float x = 1.1f + bed * 2.4f;
                var e = Spawn(data, "Malade : " + plate, "husk", x, 7.35f, true, "Grille", 0.96f);
                e.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                e.saveId = "malade-" + plate;
                Plate(plate, new Vector3(x, 1.02f, 7.86f), 0f, 0.016f);
                var hand = new GameObject("Malade de " + plate); hand.transform.SetParent(cur.liveRoot); hand.transform.position = new Vector3(x, 0.4f, 7.35f);
                var trig = hand.AddComponent<SphereCollider>(); trig.isTrigger = true; trig.radius = 0.6f;
                var s = hand.AddComponent<SleeperCheck>();
                s.sleeper = e; s.thermometer = Item(data, "thermometer"); s.reading = reading;
                if (!holds) continue;
                s.held = KeyItem(cur.liveRoot, data, "hall_key", new Vector3(x + 0.1f, 0.02f, 6.75f));
                s.held.SetActive(false);
            }
            // Sœur Agnès, au fond de la galerie : elle ne se lève que si l'on a pris la clé
            var boss = Spawn(data, "Sœur Agnès", "boss_matron", 1.2f, 6.2f, true, "Grille", 1.12f);
            Cap(boss);
            var b = MakeBoss(data, boss, "boss_matron", "Sœur Agnès", 0f, 21.2f, 5f, 10f, GalleryDoor, "stethoscope", "Elle n'a plus de voix. Elle n'a plus que ses mains.");
            b.wakeFlag = "fouille:Malade de ODILE";

            Doc(data, "sana_plaques", Rest(28.45f, 3f));                // chambre 14, le chevet
            Doc(data, "sana_fievre", Rest(30.55f, 4.2f));              // chambre 13
            Pipe(data, Side.North, 10f, 47f, "Un râle. Des bulles qui éclatent, un sifflement à l'expiration. La conduite de l'AILE OUEST est prise.", "rale");
            Supply(data, "ammo", 10, Rest(36.4f, 13.9f), "medicine_box_C"); SanaShells(data, 5, Rest(35.6f, 13.6f), "aile");
            Supply(data, "heal", 1, Rest(38.45f, 3f), "medicine_small_A"); Supply(data, "bandage", 1, Rest(23.6f, 9.4f)); Supply(data, "alcohol", 1, Rest(24.2f, 9.5f), "medicine_small_B");
            Spawn(data, "Grillé de la chambre 11", "husk", 42f, 5.4f, true, "Grille"); Spawn(data, "Grillé du couloir ouest", "husk", 31f, 8.8f, false, "Grille");
        }

        /// <summary>La coiffe blanche des infirmières, posée sur la tête du modèle.</summary>
        static void Cap(EnemyBrain e)
        {
            var anim = e.GetComponentInChildren<Animator>();
            var head = anim && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : e.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.ToLower().EndsWith("head"));
            if (!head) { Debug.LogWarning("[Clinique] tête introuvable pour la coiffe : " + e.name); return; }
            var cap = HospitalBuilder.Put("s_coiffe", head, Vector3.zero, 0f, "Coiffe");
            foreach (var t in cap.GetComponentsInChildren<Transform>()) UnityEditor.GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            float k = e.transform.lossyScale.y;
            cap.transform.SetPositionAndRotation(head.position + e.transform.up * 0.1f * k, e.transform.rotation);
        }

        // === étage ====================================================================================================

        static StateSwitch Window(StatePuzzle puzzle, string id, Side side, float wall, float along, bool open, string wrong, List<StatePuzzle.Need> needs, bool wanted)
        {
            // les battants, dans le repère du mur : charnières aux montants, ils s'ouvrent vers la pièce
            var into = Quaternion.Euler(0f, (float)side, 0f) * Vector3.back;
            var right = Vector3.Cross(Vector3.up, into);
            Vector3 centre = side is Side.North or Side.South ? new Vector3(along, 0f, wall) : new Vector3(wall, 0f, along);
            centre += into * HospitalBuilder.WallOffset - into * 0.13f;
            var root = new GameObject("Fenêtre " + id); root.transform.SetParent(cur.liveRoot); root.transform.position = centre + Vector3.up * 1.5f;
            var sw = root.AddComponent<StateSwitch>();
            var parts = new List<Transform>(); var turn = new List<Vector3>();
            foreach (int s in new[] { -1, 1 })
            {
                var hinge = new GameObject("Battant").transform; hinge.SetParent(root.transform);
                hinge.position = centre + right * (0.72f * s);
                hinge.rotation = Quaternion.LookRotation(-into);
                var leaf = HospitalBuilder.Put("s_fenetre_battant", hinge, hinge.position, hinge.eulerAngles.y, "Vantail");
                foreach (var t in leaf.GetComponentsInChildren<Transform>()) UnityEditor.GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                // le vantail doit partir vers le milieu de la baie
                if (Vector3.Dot(BoundsOf(leaf).center - hinge.position, right * -s) < 0f) leaf.transform.localScale = new Vector3(-1f, 1f, 1f);
                bool mirrored = leaf.transform.localScale.x < 0f;
                parts.Add(hinge); turn.Add(new Vector3(0f, mirrored ? -78f : 78f, 0f));
            }
            var probe = parts[0]; var rest = probe.rotation;   // de quel côté tourner ? vers la pièce
            probe.rotation = rest * Quaternion.Euler(turn[0]);
            bool inside = Vector3.Dot(BoundsOf(probe.gameObject).center - probe.position, into) > 0f;
            probe.rotation = rest;
            if (!inside) for (int i = 0; i < turn.Count; i++) turn[i] = -turn[i];
            var col = root.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = 0.5f; col.center = Vector3.zero;
            var focus = new GameObject("Crémone").transform; focus.SetParent(root.transform); focus.position = centre + Vector3.up * 1.6f + into * 0.12f;
            sw.focusPoint = focus; sw.range = 1.9f;
            sw.id = "fenetre_" + id; sw.startsOn = open; sw.promptOn = "Fermer la fenêtre"; sw.promptOff = "Ouvrir la fenêtre"; sw.puzzle = puzzle;
            sw.parts = parts.ToArray(); sw.turn = turn.ToArray();
            sw.audioSource = SoundWiring.Source3D(root, 1f, 12f); sw.clip = SoundForge.Clip("door");
            sw.whileOn = SoundWiring.Source3D(focus.gameObject, 1f, 9f, wanted ? 0.7f : 0.25f, true);
            sw.whileOn.clip = SoundForge.Clip("wind"); sw.whileOn.loop = true; sw.whileOn.playOnAwake = true;
            needs.Add(new StatePuzzle.Need { part = sw, wanted = wanted, wrongMessage = wrong });
            return sw;
        }

        static void PlayUpper(DataImporter.Result data)
        {
            // le courant d'air : le vent d'ouest, et aucune autre sortie que la porte du réfectoire
            var root = new GameObject("Courant d'air"); root.transform.SetParent(cur.fixedRoot); root.transform.position = new Vector3(53.8f, 1.5f, 14.6f);
            var wind = root.AddComponent<StatePuzzle>(); sanaWind = wind;
            wind.saveId = "vent"; wind.auto = true;
            wind.audioSource = SoundWiring.Source3D(root, 2f, 30f, 1f); wind.doneClip = SoundForge.Clip("bourrasque");
            wind.doneMessage = "Le vent traverse la salle d'un bloc. La porte du réfectoire claque, grande ouverte.";
            var needs = new List<StatePuzzle.Need>();
            Window(wind, "ouest", Side.West, 50f, 3.75f, false, "", needs, true);
            Window(wind, "sud1", Side.South, 0f, 53.75f, false, "Le vent entre à l'ouest et file aussitôt par le sud.", needs, false);
            Window(wind, "sud2", Side.South, 0f, 56.25f, true, "Le vent entre à l'ouest et file aussitôt par le sud.", needs, false);
            Window(wind, "est1", Side.East, 60f, 3.75f, true, "Le vent traverse la salle et ressort à l'est.", needs, false);
            Window(wind, "est2", Side.East, 60f, 11.25f, false, "Le vent traverse la salle et ressort à l'est.", needs, false);
            needs.Add(new StatePuzzle.Need { door = SD(HallDoor), wanted = false, wrongMessage = "Le vent s'engouffre par la porte du palier et se perd dans l'escalier." });
            wind.needs = needs.ToArray();
            var stuck = SD(RefectoryDoor);
            stuck.requiredFlags = new[] { "etat:vent" }; stuck.openWhenUnlocked = true;
            stuck.flagMessage = "Le bois a gonflé. L'épaule n'y suffit pas : il faudrait une force qui pousse partout à la fois.";

            Doc(data, "sana_vent", Rest(42f, 5.35f));
            Pipe(data, Side.West, 50f, 1.1f, "Un souffle ample et calme. La conduite de la GRANDE SALLE est saine.", "souffle");
            Key(data, "service_key", Rest(57.7f, 29f));
            Supply(data, "heal", 1, Rest(52.4f, 24f), "medicine_small_A"); Supply(data, "ammo", 10, Rest(57.5f, 19f), "medicine_box_C"); SanaShells(data, 5, Rest(52.2f, 29.1f), "refectoire");
            Spawn(data, "Grillé de la grande salle", "husk", 57.4f, 5.4f, true, "Grille");
            Spawn(data, "Convive 1", "husk", 55f, 26.4f, false, "Grille"); Spawn(data, "Convive 2", "husk", 55f, 32.4f, false, "Grille"); Spawn(data, "Convive 3", "husk", 52f, 21.4f, true, "Grille");
        }

        // === sous-sol =================================================================================================

        static void PlayBasement(DataImporter.Result data)
        {
            var t = cur.fixedRoot;
            var spawn = new GameObject("Arrivée : tunnel"); spawn.transform.SetParent(t); spawn.transform.SetPositionAndRotation(new Vector3(7f, 0f, 8.75f), Quaternion.Euler(0f, 90f, 0f));
            spawn.AddComponent<SpawnPoint>().id = "tunnel";
            HospitalBuilder.Put("elevator_jamb", t, new Vector3(4.93f, 0f, 8.75f), 180f, "Portes du monte-charge");

            // l'étuve traverse le mur entre la salle des étuves et le séchoir
            const float z = 3.75f;
            cur.placed.Remove(At("s_etuve", 55f, z, 90f, "Étuve à désinfecter"));   // elle traverse le mur, exprès
            CrawlPassage End(float x, float yaw, float hingeZ, Vector3 exit, float exitYaw, string message)
            {
                var leaf = HospitalBuilder.Put("s_etuve_porte", t, new Vector3(x, 0f, hingeZ), yaw, "Battant de l'étuve");
                foreach (var q in leaf.GetComponentsInChildren<Transform>()) UnityEditor.GameObjectUtility.SetStaticEditorFlags(q.gameObject, 0);
                var pivot = new GameObject("Charnière").transform; pivot.SetParent(t); pivot.SetPositionAndRotation(leaf.transform.position, leaf.transform.rotation);
                var turn = new GameObject("Battant").transform; turn.SetParent(pivot, false); leaf.transform.SetParent(turn, true);
                var hold = new GameObject("Volant de l'étuve"); hold.transform.SetParent(t);
                float side = Mathf.Sign(x - 55f);
                hold.transform.position = new Vector3(x + side * 0.4f, 1.12f, z);
                var ball = hold.AddComponent<SphereCollider>(); ball.isTrigger = true; ball.radius = 0.6f;
                var c = hold.AddComponent<CrawlPassage>();
                c.range = 1.9f; c.leaf = turn; c.message = message;
                c.exit = new GameObject("Sortie de l'étuve").transform; c.exit.SetParent(t); c.exit.SetPositionAndRotation(exit, Quaternion.Euler(0f, exitYaw, 0f));
                c.audioSource = SoundWiring.Source3D(hold, 1.5f, 18f); c.clip = SoundForge.Clip("slide");
                return c;
            }
            var west = End(53.22f, 90f, z + 1.1f, new Vector3(57.9f, 0f, z), 90f, "Ça sent le linge bouilli et autre chose. Vous ressortez côté propre.");
            var east = End(56.78f, 270f, z - 1.1f, new Vector3(51.9f, 0f, z), 270f, "Le battant se referme derrière vous.");
            west.exitLeaf = east.leaf; east.exitLeaf = west.leaf;

            // raccourci : le verrou des bains, côté bains
            var bath = SD(BathDoor);
            bath.requiredFlags = new[] { "verrou:bains" }; bath.openWhenUnlocked = true; bath.flagMessage = "Verrouillée de l'autre côté.";
            var bolt = Hang(Side.West, 60f, 9.55f, 1.35f, "s_levier", "Verrou des bains"); bolt.transform.localScale = Vector3.one * 0.55f;
            var la = Use<Latch>(bolt, bolt.transform.position + Vector3.right * 0.1f, 0.3f);
            la.flag = "verrou:bains"; la.audioSource = SoundWiring.Source3D(la.gameObject, 1f, 12f); la.clip = SoundForge.Clip("unlock");

            SD(AutopsyPipeDoor).requiredItem = Item(data, "service_key"); SD(AutopsyPipeDoor).lockedMessage = "Une porte de service, peinte en vert. Fermée à clé.";

            // le tableau de distribution : cinq conduites à ouvrir ou à fermer d'après leur souffle
            var board = new GameObject("Tableau de distribution"); board.transform.SetParent(t); board.transform.position = new Vector3(62.2f, 1.4f, 36f);
            var puzzle = board.AddComponent<StatePuzzle>();
            puzzle.saveId = "conduites"; puzzle.failNoise = 14f; puzzle.failDamage = 6f;
            puzzle.audioSource = SoundWiring.Source3D(board, 2f, 30f, 1f); puzzle.failClip = SoundForge.Clip("vapeur"); puzzle.doneClip = SoundForge.Clip("breaker");
            puzzle.doneMessage = "Le bâtiment inspire. Au bout du couloir, la porte de la chaufferie se décolle.";
            const string sick = "Une conduite malade se met à râler. La vapeur vous revient au visage.", healthy = "Une conduite saine étouffe derrière le mur. La pression retombe.", dead = "La pression ne trouve pas d'issue. Tout tremble.";
            var pipes = new (string id, string plate, bool start, bool wanted, string wrong)[]
            {
                ("aile", "AILE OUEST", true, false, sick), ("hall", "HALL", false, true, healthy), ("cuisines", "CUISINES", false, true, dead),
                ("salle", "GRANDE SALLE", true, true, healthy), ("bains", "BAINS", true, false, sick),
            };
            var needs = new List<StatePuzzle.Need>();
            for (int i = 0; i < pipes.Length; i++)
            {
                var (id, plate, start, wanted, wrong) = pipes[i];
                float at = 36.9f - i * 0.95f;
                var body = Fixture(t, "vanne_murale", "Conduite " + plate, new Vector3(62.321f, 1.1f, at), new Vector3(0f, 0f, -0.11f), new Vector3(0.3f, 0.58f, 0.46f));
                body.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var axle = new GameObject("Axe").transform; axle.SetParent(t); axle.SetPositionAndRotation(new Vector3(61.911f, 1.1f, at), Quaternion.Euler(0f, 90f, 0f));
                var spin = new GameObject("Volant").transform; spin.SetParent(axle, false);
                var wheel = ItemModel(t, "valve", axle.position, axle.rotation * Quaternion.Euler(-90f, 0f, 0f), 1.1f); wheel.transform.SetParent(spin, true);
                var sw = body.AddComponent<StateSwitch>();
                var focus = new GameObject("Prise").transform; focus.SetParent(t); focus.position = new Vector3(61.85f, 1.1f, at); sw.focusPoint = focus; sw.range = 1.5f;
                sw.id = "conduite_" + id; sw.startsOn = start; sw.promptOn = "Fermer la conduite"; sw.promptOff = "Ouvrir la conduite"; sw.puzzle = puzzle;
                sw.parts = new[] { spin }; sw.turn = new[] { new Vector3(0f, 0f, 170f) }; sw.duration = 0.9f;
                sw.audioSource = SoundWiring.Source3D(body, 1f, 12f); sw.clip = SoundForge.Clip("slide");
                var lamp = Glow(t, new Vector3(61.95f, 1.62f, at), new Color(1f, 0.55f, 0.2f), 1.2f, 0.9f); sw.lamp = lamp;
                Plate(plate, new Vector3(62.36f, 1.78f, at), 90f, 0.012f);
                needs.Add(new StatePuzzle.Need { part = sw, wanted = wanted, wrongMessage = wrong });
            }
            puzzle.needs = needs.ToArray();
            var lever = Hang(Side.East, 62.5f, 38.6f, 1.25f, "s_levier", "Levier de vapeur");
            var sl = Use<StateLever>(lever, new Vector3(62.1f, 1.35f, 38.6f), 0.35f); sl.puzzle = puzzle; sl.doneMessage = "La vapeur circule. Le bâtiment respire.";
            var boiler = SD(BoilerDoor);
            boiler.requiredFlags = new[] { "etat:conduites" }; boiler.openWhenUnlocked = true;
            boiler.flagMessage = "La pression colle la porte à son cadre. Le tableau de distribution commande les conduites.";

            Pipe(data, Side.North, 7.5f, 66.4f, "Un râle épais. La conduite des BAINS est pleine de quelque chose qui n'est pas de l'eau.", "rale");
            Doc(data, "sana_autopsie", Rest(59.5f, 22.9f));
            Doc(data, "sana_chauffeur", Rest(61.6f, 20.4f));

            // la chaufferie : deux foyers qui le nourrissent
            var relays = new List<ShieldRelay>();
            foreach (var (x, n) in new[] { (62.75f, "ouest"), (67.9f, "est") })
            {
                var c = At("s_chaudiere", x, 47.4f, 0f, "Chaudière " + n); var b = BoundsOf(c);
                var front = new Vector3(x, 1.2f, b.min.z);
                var r = Use<ShieldRelay>(c, front + Vector3.back * 0.1f, 0.6f);
                r.prompt = "Fermer le tirage"; r.range = 1.8f;
                r.audioSource = SoundWiring.Source3D(r.gameObject, 1.5f, 24f); r.cutClip = SoundForge.Clip("clang"); r.rearmClip = SoundForge.Clip("vapeur");
                r.glow = Glow(t, front + new Vector3(0f, 0.1f, -0.7f), new Color(1f, 0.36f, 0.08f), 60f, 9f);
                Glow(t, front + new Vector3(0f, 2.6f, -1.6f), new Color(1f, 0.5f, 0.2f), 25f, 9f);
                SoundWiring.Loop3D(t, "Foyer " + n, front, "crackle", 0.5f, 14f);
                relays.Add(r);
            }
            var boss = MakeBoss(data, Spawn(data, "Le Chauffeur", "boss_stoker", 65.3f, 50.4f, true, "Monteur", 1.12f), "boss_stoker", "Le Chauffeur", 60f, 70f, 41.45f, 52.5f, BoilerDoor, "mira_band",
                "Les feux grondent. Il n'a plus rien d'un homme.");
            boss.relays = relays.ToArray(); foreach (var r in relays) r.boss = boss;
            boss.blockClip = SoundForge.Clip("clang");
            HospitalBuilder.Put("elevator_jamb", t, new Vector3(66.25f, 0f, 52.57f), 270f, "Portes du monte-charbon");
            var end = HospitalBuilder.Put("elevator_switch", t, new Vector3(65.42f, 1.08f, 52.425f), 270f, "Bouton du monte-charbon");
            var eb = end.AddComponent<BoxCollider>(); eb.isTrigger = true; eb.size = new Vector3(0.3f, 0.5f, 0.4f);
            var exit = end.AddComponent<SceneExit>();
            exit.prompt = "Descendre par le monte-charbon"; exit.range = 1.8f; exit.requiredFlags = new[] { "mort:boss_stoker" }; exit.flagMessage = "Il est derrière vous.";
            exit.endTitle = "Le bâtiment respire";
            exit.endText = "Le monte-charbon descend plus bas que les plans. Dans votre poche, le bracelet est de plus en plus chaud.\n\nEn dessous, une enfant compte les étages avec vous.\n\nÀ suivre.";
            Doc(data, "sana_mira", Rest(65.2f, 51.6f));

            Supply(data, "ammo", 10, Rest(50.6f, 12.4f), "medicine_box_C"); Supply(data, "heal", 1, Rest(57.2f, 20.2f), "medicine_small_A");
            SanaShells(data, 6, Rest(69.3f, 6.4f), "bains"); Supply(data, "heal", 1, Rest(61.2f, 13f), "medicine_small_A");
            Supply(data, "ammo", 12, Rest(61.9f, 30.5f), "medicine_box_C"); SanaShells(data, 6, Rest(61.95f, 29.6f), "tuyaux"); Supply(data, "dressing", 1, Rest(61.8f, 31.4f), "medicine_box_B");

            Spawn(data, "Grillé du hall bas", "husk", 57.6f, 9.6f, true, "Grille"); Spawn(data, "Grillé de l'autopsie", "husk", 57.6f, 18f, false, "Grille");
            Spawn(data, "Rampeur des bains", "skitter", 66.6f, 3.4f, false, "Rampeur"); Spawn(data, "Rampeur des tuyaux", "skitter", 61.2f, 26f, false, "Rampeur", 0.9f);
        }

        /// <summary>Petit salon : le poste de radio garde la partie, la malle garde le reste.</summary>
        static void SanaSafeRoom(GameObject desk)
        {
            var t = cur.fixedRoot;
            var radio = Small("s_vintage_radio_transceiver", Top(desk, 0.5f, 0.55f), 90f);
            var save = Use<SaveTerminal>(radio, Top(desk, 0.4f, 0.55f) + Vector3.up * 0.2f, 0.35f);
            save.audioSource = SoundWiring.Source3D(save.gameObject, 1f, 15f); save.saveClip = SoundForge.Clip("save");
            Glow(t, Top(desk, 0.2f, 0.55f) + Vector3.up * 0.3f, new Color(0.4f, 1f, 0.55f), 2f, 2.2f);
            var chest = Against(Side.North, 7.5f, 38.6f, "s_treasure_chest", "Malle");
            var box = Use<StorageBox>(chest, Top(chest), 0.5f);
            box.storageId = "malle"; box.audioSource = SoundWiring.Source3D(box.gameObject, 1f, 15f); box.openClip = SoundForge.Clip("lid");
            SoundWiring.Loop3D(t, "Radio du salon", radio.transform.position, "radio", 0.22f, 8f);
        }
    }
}
