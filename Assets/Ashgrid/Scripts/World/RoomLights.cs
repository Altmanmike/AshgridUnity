using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Éteint les lampes des pièces qu'on ne peut pas voir : on part de la pièce du héros et on suit les passages et les portes ouvertes.
    /// Derrière une porte fermée, une lampe n'éclaire rien de visible, mais ses ombres coûtent autant que les autres.
    /// </summary>
    public class RoomLights : MonoBehaviour
    {
        public LevelMap map;
        [Tooltip("Une pièce reste éclairée ce temps-là après la fermeture de sa porte (le battant bouge encore).")]
        public float linger = 1.5f;

        [Tooltip("Distance à laquelle la vitre d'une porte fermée laisse voir la lumière de derrière.")]
        public float glass = 8f;

        struct Lamp { public GameObject go; public (int, char) room; }
        readonly List<Lamp> lamps = new();
        readonly Dictionary<(int, char), List<((int, char) to, Door door)>> links = new();
        readonly Dictionary<(int, char), float> seen = new();
        readonly Queue<(int, char)> queue = new();
        readonly HashSet<(int, char)> reach = new();
        bool ready;
        float next;

        /// <summary>« . » : le dehors d'un plan. Deux ailes d'un même étage s'y rejoignent.</summary>
        (int, char) Node(int floor, int c, int r)
        {
            char k = map.floors[floor].At(c, r);
            if (k != '.') return (floor, k);
            for (int i = 0; i < floor; i++) if (Mathf.Abs(map.floors[i].y - map.floors[floor].y) < 0.5f) return (i, '.');
            return (floor, '.');
        }

        void Prepare()
        {
            ready = true;
            lamps.Clear(); links.Clear(); seen.Clear();
            for (int f = 0; f < map.floors.Length; f++)
                foreach (var w in map.floors[f].ways.Concat(map.floors[f].gaps))
                {
                    var a = Node(f, w.c, w.r); var b = w.side ? Node(f, w.c + 1, w.r) : Node(f, w.c, w.r + 1);
                    Link(a, b, w.door); Link(b, a, w.door);
                }
            foreach (var g in FindObjectsByType<GridLight>(FindObjectsInactive.Include))
                foreach (var l in g.lights)
                    if (l && l.gameObject != g.gameObject && map.Locate(l.transform.position, out int f, out _, out char k)) lamps.Add(new Lamp { go = l.gameObject, room = (f, k) });
        }

        void Link((int, char) a, (int, char) b, Door d)
        {
            if (!links.TryGetValue(a, out var l)) links[a] = l = new();
            l.Add((b, d));
        }

        /// <summary>Les pièces reliées à ce point sans porte fermée. Renvoie faux hors du plan (tout reste allumé).</summary>
        public bool Apply(Vector3 eye, float now)
        {
            if (!ready) Prepare();
            bool known = map.Locate(eye, out int f, out _, out char k);
            reach.Clear(); queue.Clear();
            if (known) { reach.Add((f, k)); queue.Enqueue((f, k)); }
            while (queue.Count > 0)
                if (links.TryGetValue(queue.Dequeue(), out var ways))
                    foreach (var (to, door) in ways)
                        if ((!door || (Application.isPlaying ? door.IsOpen : door.startsOpen)) && reach.Add(to)) queue.Enqueue(to);
            // les portes sont vitrées : de près, on voit la lumière de la pièce fermée
            foreach (var n in reach)
            {
                seen[n] = now;
                if (links.TryGetValue(n, out var ways))
                    foreach (var (to, door) in ways) if (door && (door.transform.position - eye).sqrMagnitude < glass * glass) seen[to] = now;
            }
            foreach (var l in lamps)
            {
                // les autres étages sont déjà éteints par FloorCulling
                bool on = !known || Mathf.Abs(map.floors[l.room.Item1].y - map.floors[f].y) > 0.5f || seen.TryGetValue(l.room, out float t) && now - t <= linger;
                if (l.go && l.go.activeSelf != on) l.go.SetActive(on);
            }
            return known;
        }

        void Update()
        {
            if (Time.time < next || !GameManager.Instance || !GameManager.Instance.Player) return;
            next = Time.time + 0.05f;
            Apply(GameManager.Instance.Player.transform.position + Vector3.up, Time.time);
        }
    }
}
