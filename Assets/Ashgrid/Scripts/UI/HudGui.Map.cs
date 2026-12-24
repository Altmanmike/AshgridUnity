using System.Collections.Generic;
using UnityEngine;

namespace Ashgrid
{
    // L'écran de la carte (touche M, inventaire, pause) : un étage à la fois, les pièces colorées selon ce qu'il y reste à faire.
    public partial class HudGui
    {
        static readonly Color MapOpen = new(1f, 0.62f, 0.15f), MapDone = new(0.22f, 0.85f, 0.42f), MapUnseen = new(0.55f, 0.56f, 0.58f);
        static readonly Color MapWall = new(0.86f, 0.88f, 0.86f, 0.9f), MapLocked = new(0.95f, 0.2f, 0.18f);

        int mapFloor;
        static Texture2D arrow, disc;

        void OpenMap()
        {
            var map = LevelMap.Instance;
            if (!map) return;
            if (map.Locate(player.transform.position + Vector3.up, out int f, out _, out _)) mapFloor = f;
            Open(Screen.Map);
        }

        static Color Of(LevelMap.State s) => s == LevelMap.State.Open ? MapOpen : s == LevelMap.State.Done ? MapDone : MapUnseen;

        void MapScreen(float w, float h)
        {
            var map = LevelMap.Instance;
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.02f, 0.028f, 0.032f, 0.95f), 0, 0);
            if (!map) { Close(); return; }
            Shapes();
            float margin = Mathf.Max(24f, w * 0.03f), side = 250f, top = h * 0.07f;
            Write(new Rect(margin, top - 8f, 400f, 40f), "CARTE", new GUIStyle(title) { fontSize = 24 });

            // les étages, du plus haut au plus bas
            float bx = margin + 150f;
            if (map.floors.Length > 1)
                for (int i = map.floors.Length - 1; i >= 0; i--, bx += 178f)
                    if (Button(new Rect(bx, top - 8f, 170f, 38f), map.floors[i].name, true, i == mapFloor)) mapFloor = i;
            mapFloor = Mathf.Clamp(mapFloor, 0, map.floors.Length - 1);
            var fl = map.floors[mapFloor];

            var area = new Rect(margin, top + 50f, w - margin * 2f - side - 24f, h - top - 50f - 76f);
            GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.05f, 0.08f, 0.09f, 0.9f), 0, 6f);
            // seulement les cases occupées : le dessin remplit la place
            int c0 = 99, c1 = -1, r0 = 99, r1 = -1;
            for (int r = 0; r < fl.rows.Length; r++)
                for (int c = 0; c < fl.Cols; c++)
                    if (fl.At(c, r) != '.') { c0 = Mathf.Min(c0, c); c1 = Mathf.Max(c1, c); r0 = Mathf.Min(r0, r); r1 = Mathf.Max(r1, r); }
            float k = Mathf.Floor(Mathf.Min((area.width - 40f) / (c1 - c0 + 1), (area.height - 40f) / (r1 - r0 + 1)));
            var o = new Vector2(Mathf.Round(area.center.x - (c0 + c1 + 1) * k / 2f), Mathf.Round(area.center.y - (r0 + r1 + 1) * k / 2f));
            for (float g = area.x + 20f; g < area.xMax; g += 40f) Tint(new Rect(g, area.y, 1f, area.height), Texture2D.whiteTexture, new Color(0.4f, 0.7f, 0.75f, 0.05f));
            for (float g = area.y + 20f; g < area.yMax; g += 40f) Tint(new Rect(area.x, g, area.width, 1f), Texture2D.whiteTexture, new Color(0.4f, 0.7f, 0.75f, 0.05f));

            bool plan = map.HasPlan;
            var known = new Dictionary<char, LevelMap.State>();
            foreach (var room in fl.rooms)
            {
                var s = map.StateOf(mapFloor, room.key[0]);
                if (plan || s != LevelMap.State.Hidden) known[room.key[0]] = s;
            }

            // les sols, puis les murs
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                    if (known.TryGetValue(fl.At(c, r), out var s))
                    {
                        var col = Of(s); col.a = s == LevelMap.State.Hidden ? 0.13f : 0.30f;
                        Tint(new Rect(o.x + c * k, o.y + r * k, k, k), Texture2D.whiteTexture, col);
                    }
            const float t = 3f;
            for (int r = r0; r <= r1 + 1; r++)
                for (int c = c0; c <= c1 + 1; c++)
                {
                    char me = fl.At(c, r), north = fl.At(c, r - 1), west = fl.At(c - 1, r);
                    if (me != north && (known.ContainsKey(me) || known.ContainsKey(north))) Tint(new Rect(o.x + c * k - t / 2f, o.y + r * k - t / 2f, k + t, t), Texture2D.whiteTexture, MapWall);
                    if (me != west && (known.ContainsKey(me) || known.ContainsKey(west))) Tint(new Rect(o.x + c * k - t / 2f, o.y + r * k - t / 2f, t, k + t), Texture2D.whiteTexture, MapWall);
                }
            // les portes : claires si elles s'ouvrent, rouges si quelque chose les retient (dès qu'on a vu l'un des deux côtés)
            foreach (var way in fl.ways)
            {
                char a = fl.At(way.c, way.r), b = way.side ? fl.At(way.c + 1, way.r) : fl.At(way.c, way.r + 1);
                if (!known.ContainsKey(a) && !known.ContainsKey(b)) continue;
                bool seen = map.Seen(mapFloor, a) || map.Seen(mapFloor, b);
                float dw = k * (way.wide ? 0.8f : 0.42f), dx = o.x + way.c * k + k * (way.wide ? 0.1f : 0.05f);
                var at = way.side ? new Rect(o.x + (way.c + 1) * k - 4f, o.y + (way.r + 1) * k - (dx - o.x - way.c * k) - dw, 8f, dw)
                                  : new Rect(dx, o.y + (way.r + 1) * k - 4f, dw, 8f);
                Tint(at, Texture2D.whiteTexture, new Color(0.05f, 0.08f, 0.09f, 1f));
                Tint(way.side ? new Rect(at.x + 2f, at.y, 4f, at.height) : new Rect(at.x, at.y + 2f, at.width, 4f), Texture2D.whiteTexture, seen && way.door && way.door.Held ? MapLocked : new Color(0.45f, 0.95f, 1f, seen ? 0.9f : 0.35f));
            }

            // les noms, au milieu de chaque pièce
            foreach (var room in fl.rooms)
            {
                char key = room.key[0];
                if (!known.TryGetValue(key, out var s)) continue;
                var spot = Middle(fl, key, out int run);
                var c = Color.Lerp(Of(s), Color.white, 0.55f); if (s == LevelMap.State.Hidden) c.a = 0.6f;
                var st = new GUIStyle(small) { fontSize = Mathf.Clamp((int)(k * 0.2f), 10, 15), alignment = TextAnchor.UpperCenter, normal = { textColor = c } };
                Write(new Rect(o.x + (spot.x - run / 2f) * k + 4f, o.y + spot.y * k + 5f, run * k - 8f, k), room.name, st);
            }

            // ce qui reste dans les pièces déjà vues
            foreach (var m in map.marks)
            {
                if (m.floor != mapFloor || !map.Seen(mapFloor, m.room) || !m.Fixed && m.done() || !m.shown()) continue;
                Marker(new Vector2(o.x + m.at.x * k, o.y + m.at.y * k), m.kind, m.icon, Mathf.Clamp(k * 0.34f, 18f, 30f));
            }

            // le héros
            if (map.Locate(player.transform.position + Vector3.up, out int here, out var me2, out _) && here == mapFloor)
            {
                var p = new Vector2(o.x + me2.x * k, o.y + me2.y * k);
                float size = Mathf.Clamp(k * 0.42f, 20f, 34f), pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
                Tint(new Rect(p.x - size, p.y - size, size * 2f, size * 2f), disc, new Color(1f, 1f, 1f, 0.10f + 0.10f * pulse));
                var old = GUI.matrix;
                GUIUtility.RotateAroundPivot(player.transform.eulerAngles.y - fl.angle, p);
                Tint(new Rect(p.x - size / 2f, p.y - size / 2f, size, size), arrow, Color.white);
                GUI.matrix = old;
            }
            if (known.Count == 0) Write(area, "Rien de connu à cet étage.", new GUIStyle(label) { alignment = TextAnchor.MiddleCenter });

            // à droite : la légende, puis les pièces
            float lx = w - margin - side, ly = top + 50f;
            void Swatch(Color c, string text)
            {
                Tint(new Rect(lx, ly + 4f, 16f, 14f), Texture2D.whiteTexture, new Color(c.r, c.g, c.b, 0.75f));
                Write(new Rect(lx + 26f, ly, side - 26f, 22f), text, small); ly += 22f;
            }
            Swatch(MapDone, "pièce terminée");
            Swatch(MapOpen, "il reste quelque chose");
            if (plan) Swatch(MapUnseen, "pas encore visitée");
            Swatch(MapLocked, "porte bloquée");
            void Sign(LevelMap.Kind kind, string text) { Marker(new Vector2(lx + 8f, ly + 11f), kind, null, 18f); Write(new Rect(lx + 26f, ly, side - 26f, 22f), text, small); ly += 22f; }
            Sign(LevelMap.Kind.Item, "objet"); Sign(LevelMap.Kind.Paper, "document"); Sign(LevelMap.Kind.Puzzle, "énigme");
            Sign(LevelMap.Kind.Boss, "danger"); Sign(LevelMap.Kind.Save, "sauvegarde"); Sign(LevelMap.Kind.Chest, "rangement");
            if (map.floors.Length > 1) Sign(LevelMap.Kind.Lift, "monte-charge");
            ly += 12f;
            float step = Mathf.Min(24f, (h - 84f - ly) / Mathf.Max(1, known.Count));
            foreach (var room in fl.rooms)
            {
                if (!known.TryGetValue(room.key[0], out var s)) continue;
                var st = new GUIStyle(small) { wordWrap = false, normal = { textColor = Color.Lerp(Of(s), Color.white, 0.35f) } };
                Write(new Rect(lx, ly, side - 34f, 22f), room.name, st);
                Write(new Rect(lx, ly, side, 22f), s == LevelMap.State.Hidden ? "?" : s == LevelMap.State.Done ? "✓" : map.Left(mapFloor, room.key[0]).ToString(), new GUIStyle(st) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold });
                ly += step;
            }
            if (!plan) Write(new Rect(margin, h - 62f, w * 0.55f, 40f), "Seules les pièces visitées apparaissent. Une carte est accrochée quelque part dans ce bâtiment.", small);
            if (Button(new Rect(w - margin - 200f, h - 62f, 200f, 42f), "Fermer (M)")) Close();
        }

        /// <summary>La plus longue rangée de cases de la pièce, la plus centrale : le nom y tient le mieux.</summary>
        static Vector2 Middle(LevelMap.Floor f, char key, out int run)
        {
            float sum = 0f; int n = 0; run = 0;
            for (int r = 0; r < f.rows.Length; r++) for (int c = 0; c < f.Cols; c++) if (f.At(c, r) == key) { sum += r; n++; }
            float mid = n > 0 ? sum / n : 0f, bestOff = 99f; var best = Vector2.zero;
            for (int r = 0; r < f.rows.Length; r++)
                for (int c = 0; c < f.Cols; c++)
                {
                    if (f.At(c, r) != key || f.At(c - 1, r) == key) continue;
                    int len = 1; while (f.At(c + len, r) == key) len++;
                    float off = Mathf.Abs(r - mid);
                    if (len < run || len == run && off >= bestOff) continue;
                    run = len; bestOff = off; best = new Vector2(c + len / 2f, r);
                }
            return best;
        }

        void Marker(Vector2 at, LevelMap.Kind kind, Sprite icon, float size)
        {
            var (c, sign) = kind switch
            {
                LevelMap.Kind.Item => (new Color(0.35f, 0.9f, 1f), ""),
                LevelMap.Kind.Paper => (new Color(0.93f, 0.88f, 0.72f), "≡"),
                LevelMap.Kind.Puzzle => (new Color(1f, 0.8f, 0.2f), "?"),
                LevelMap.Kind.Boss => (new Color(1f, 0.25f, 0.2f), "!"),
                LevelMap.Kind.Save => (new Color(0.4f, 1f, 0.6f), "S"),
                LevelMap.Kind.Chest => (new Color(0.8f, 0.6f, 0.4f), "R"),
                _ => (new Color(0.75f, 0.75f, 0.9f), "↕"),
            };
            var r = new Rect(at.x - size / 2f, at.y - size / 2f, size, size);
            Tint(r, disc, c);
            var inner = new Rect(r.x + 1.5f, r.y + 1.5f, size - 3f, size - 3f);
            Tint(inner, disc, new Color(0.04f, 0.06f, 0.07f, 1f));
            if (icon) GUI.DrawTexture(new Rect(at.x - size * 0.38f, at.y - size * 0.38f, size * 0.76f, size * 0.76f), icon.texture);
            else if (sign == "") Tint(new Rect(at.x - size * 0.2f, at.y - size * 0.2f, size * 0.4f, size * 0.4f), disc, c);
            else Write(r, sign, new GUIStyle(small) { fontSize = (int)(size * 0.62f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset(), normal = { textColor = c } });
        }

        static void Shapes()
        {
            if (disc) return;
            const int n = 64;
            Texture2D Make(System.Func<float, float, float> inside)
            {
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f + inside((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f) * n / 2f)));
                t.Apply();
                return t;
            }
            disc = Make((x, y) => 0.96f - Mathf.Sqrt(x * x + y * y));
            // une flèche vers le haut, échancrée à la base
            arrow = Make((x, y) => Mathf.Min((0.9f - y) * 0.42f - Mathf.Abs(x), y + 0.85f - (0.65f - Mathf.Abs(x)) * 0.6f));
        }
    }
}
