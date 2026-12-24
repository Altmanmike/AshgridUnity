using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// La carte du niveau : le plan de chaque étage (rempli par les constructeurs de scènes), les pièces déjà vues,
    /// ce qu'il y reste à prendre ou à résoudre. Tout se déduit des drapeaux de la partie :
    /// « piece:scène:étage:lettre » (pièce vue), « carte:scène » (carte murale prise). Dessinée par HudGui.
    /// </summary>
    public class LevelMap : MonoBehaviour
    {
        [Serializable] public class Room { public string key; public string name; }
        [Serializable] public class Way { public int c, r; public bool wide; [Tooltip("Sur le bord est de la case, plutôt que sur son bord sud.")] public bool side; public Door door; }
        [Serializable]
        public class Floor
        {
            public string name;
            public float y;
            [Tooltip("Une aile de travers : le coin sud-ouest de son plan, et son angle (degrés).")]
            public Vector3 origin; public float angle;
            public Vector3 Local(Vector3 p) => Quaternion.Euler(0f, -angle, 0f) * (p - origin);
            [Tooltip("Une lettre par case ; le nord en haut ; « . » : rien.")]
            public string[] rows;
            public Room[] rooms;
            public Way[] ways;
            [Tooltip("Les passages sans porte : non dessinés, mais la lumière y passe.")]
            public Way[] gaps = new Way[0];
            public int Cols => rows[0].Length;
            public char At(int c, int r) => r < 0 || r >= rows.Length || c < 0 || c >= Cols ? '.' : rows[r][c];
        }

        /// <summary>Hidden : jamais vue. Open : il y reste quelque chose. Done : plus rien à y faire.</summary>
        public enum State { Hidden, Open, Done }
        public enum Kind { Item, Paper, Puzzle, Boss, Save, Chest, Lift }

        public class Mark
        {
            public Kind kind; public int floor; public char room; public Vector2 at;   // position en cases (colonne, rangée)
            public Sprite icon;
            public Func<bool> done, shown;
            /// <summary>Un repère fixe (malle, sauvegarde) : ne compte pas dans l'avancement.</summary>
            public bool Fixed => kind is Kind.Save or Kind.Chest or Kind.Lift;
        }

        public float cell = 2.5f;
        public Floor[] floors;

        public static LevelMap Instance { get; private set; }
        public readonly List<Mark> marks = new();

        string scene;
        float checkT;

        static GameManager GM => GameManager.Instance;
        public string PlanFlag => "carte:" + scene;
        public bool HasPlan => GM && GM.Flags.Has(PlanFlag);

        void Awake() { Instance = this; scene = gameObject.scene.name; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            const FindObjectsInactive all = FindObjectsInactive.Include;
            foreach (var p in FindObjectsByType<Pickup>(all)) Add(Kind.Item, p, () => p.Taken, () => p && p.gameObject.activeInHierarchy, p.item ? p.item.icon : null);
            foreach (var d in FindObjectsByType<DocumentNote>(all)) if (d.document) Add(Kind.Paper, d, () => GM.Flags.Has("lu:" + d.document.id));
            foreach (var s in FindObjectsByType<ItemSocket>(all)) Add(Kind.Puzzle, s, () => s.Done);
            foreach (var k in FindObjectsByType<KeypadLock>(all)) Add(Kind.Puzzle, k, () => k.Done);
            foreach (var q in FindObjectsByType<SwitchSequence>(all)) Add(Kind.Puzzle, q, () => q.Done);
            foreach (var b in FindObjectsByType<Boss>(all)) { var e = b.GetComponent<EnemyBrain>(); Add(Kind.Boss, b, () => GM.Flags.Has(e.DeadFlag)); }
            foreach (var t in FindObjectsByType<SaveTerminal>(all)) Add(Kind.Save, t, null);
            foreach (var t in FindObjectsByType<StorageBox>(all)) Add(Kind.Chest, t, null);
            foreach (var t in FindObjectsByType<Lift>(all)) Add(Kind.Lift, t, null);
        }

        void Add(Kind kind, Component c, Func<bool> done, Func<bool> shown = null, Sprite icon = null)
        {
            if (!Locate(c.transform.position, out int f, out var at, out char room)) return;
            marks.Add(new Mark { kind = kind, floor = f, at = at, room = room, icon = icon, done = done ?? (() => true), shown = shown ?? (() => true) });
        }

        /// <summary>L'étage, la position en cases et la pièce d'un point du décor. Au ras d'un mur : la pièce la plus proche.</summary>
        public bool Locate(Vector3 p, out int floor, out Vector2 at, out char room)
        {
            floor = 0; at = default; room = '.';
            if (floors == null || floors.Length == 0) return false;
            for (int i = 1; i < floors.Length; i++)
                if (Mathf.Abs(p.y - 1f - floors[i].y) < Mathf.Abs(p.y - 1f - floors[floor].y)) floor = i;
            // au même étage, une autre aile : celle dont le plan contient ce point
            for (int i = 0; i < floors.Length; i++)
            {
                if (Mathf.Abs(floors[i].y - floors[floor].y) > 0.5f) continue;
                if (On(floors[i], p, out at, out room)) { floor = i; return true; }
            }
            return false;
        }

        bool On(Floor f, Vector3 p, out Vector2 at, out char room)
        {
            room = '.';
            p = f.Local(p);
            at = new Vector2(p.x / cell, f.rows.Length - p.z / cell);
            for (int i = 0; i < 9 && room == '.'; i++)
            {
                var o = i == 0 ? Vector2.zero : (Vector2)(Quaternion.Euler(0f, 0f, i * 45f) * Vector3.right) * 0.2f;
                room = f.At(Mathf.FloorToInt(at.x + o.x), Mathf.FloorToInt(at.y + o.y));
            }
            return room != '.';
        }

        string SeenFlag(int floor, char room) => $"piece:{scene}:{floor}:{room}";
        public bool Seen(int floor, char room) => GM && GM.Flags.Has(SeenFlag(floor, room));

        public State StateOf(int floor, char room)
        {
            if (!Seen(floor, room)) return State.Hidden;
            return Left(floor, room) > 0 ? State.Open : State.Done;
        }

        /// <summary>Ce qu'il reste à prendre, lire ou résoudre dans la pièce.</summary>
        public int Left(int floor, char room)
        {
            int n = 0;
            foreach (var m in marks) if (m.floor == floor && m.room == room && !m.Fixed && !m.done()) n++;
            return n;
        }

        public string NameOf(int floor, char room)
        {
            foreach (var r in floors[floor].rooms) if (r.key[0] == room) return r.name;
            return "";
        }

        void Update()
        {
            if ((checkT -= Time.deltaTime) > 0f) return;
            checkT = 0.25f;
            var p = GM ? GM.Player : null;
            if (p && Locate(p.transform.position + Vector3.up, out int f, out _, out char room)) GM.Flags.Set(SeenFlag(f, room));
        }
    }
}
