using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Ashgrid
{
    /// <summary>
    /// Le sang qui coule d'un monstre à terre : une flaque qui s'étend lentement sous le buste, puis deux filets qui s'en échappent.
    /// Matières dans Resources/Sang, fabriquées par BloodFactory. N'arrête rien, ne se touche pas.
    /// </summary>
    public class BloodPool : MonoBehaviour
    {
        /// <summary>Durée de l'écoulement (s) : vif au début, puis de plus en plus lent.</summary>
        public const float Duration = 24f;
        const float Depth = 0.30f;     // moitié au-dessus du sol : les gravats et le dos du corps sont tachés aussi

        /// <summary>0 : rien encore ; 1 : la flaque est complète.</summary>
        public float Grown { get; private set; }
        /// <summary>Diamètre actuel (m).</summary>
        public float Width => pool ? pool.size.x : 0f;

        DecalProjector pool;
        readonly DecalProjector[] runs = new DecalProjector[2];
        readonly Vector3[] dirs = new Vector3[2];
        readonly float[] lengths = new float[2];
        float age, diameter;
        /// <summary>Ce sur quoi le sang est tombé.</summary>
        public Collider Ground { get; private set; }

        static readonly RaycastHit[] hits = new RaycastHit[24];

        /// <summary>Fait couler le sang sous ce corps. <paramref name="full"/> : mort depuis longtemps, la flaque est déjà là.</summary>
        public static BloodPool Under(Transform body, Vector3 wound, float diameter, bool full)
        {
            var mats = Resources.LoadAll<Material>("Sang");
            if (mats.Length == 0 || !Hit(body, wound + Vector3.up * 0.5f, Vector3.down, 2.5f, out var floor)) return null;
            var go = new GameObject("Sang");
            go.transform.position = floor.point;
            go.transform.SetParent(body.parent, true);
            var b = go.AddComponent<BloodPool>();
            b.Ground = floor.collider;
            b.Pour(body, mats, diameter);
            if (full) { b.age = Duration; b.Apply(); }
            return b;
        }

        static bool Hit(Transform body, Vector3 from, Vector3 dir, float len, out RaycastHit best)
        {
            best = default; float d = float.MaxValue;
            int n = Physics.RaycastNonAlloc(from, dir, hits, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = hits[i].transform;
                if (hits[i].distance >= d || t.IsChildOf(body) || t.GetComponentInParent<Player>() || t.GetComponentInParent<EnemyBrain>()) continue;
                d = hits[i].distance; best = hits[i];
            }
            return d < float.MaxValue;
        }

        void Pour(Transform body, Material[] mats, float wanted)
        {
            // le sang ne traverse pas les murs : la flaque s'arrête au plus proche
            float room = wanted * 0.5f;
            var up = transform.position + Vector3.up * 0.12f;
            for (int i = 0; i < 12; i++)
                if (Hit(body, up, Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward, wanted * 0.5f, out var wall)) room = Mathf.Min(room, wall.distance);
            diameter = Mathf.Max(0.45f, room * 2f);

            pool = Projector("Flaque", Pick(mats, "flaque", Random.Range(0, 2)));
            pool.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            float first = Random.Range(0f, 360f);
            for (int i = 0; i < runs.Length; i++)
            {
                dirs[i] = Quaternion.Euler(0f, first + i * Random.Range(110f, 200f), 0f) * Vector3.forward;
                lengths[i] = diameter * Random.Range(0.62f, 0.85f);
                if (Hit(body, up, dirs[i], lengths[i], out var wall)) lengths[i] = wall.distance;
                runs[i] = Projector("Filet", Pick(mats, "coulure", 0));
                runs[i].transform.rotation = Quaternion.LookRotation(Vector3.down, -dirs[i]);   // le haut de l'image est à la source
            }
            Apply();
        }

        static Material Pick(Material[] mats, string name, int which)
        {
            Material last = null;
            foreach (var m in mats) if (m.name.StartsWith(name)) { last = m; if (which-- == 0) break; }
            return last ? last : mats[0];
        }

        DecalProjector Projector(string name, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var p = go.AddComponent<DecalProjector>();
            p.material = m; p.pivot = Vector3.zero;
            p.drawDistance = 30f; p.fadeScale = 0.9f;
            return p;
        }

        void Update()
        {
            if (age >= Duration) return;
            age += Time.deltaTime;
            Apply();
        }

        void Apply()
        {
            float t = Mathf.Clamp01(age / Duration);
            Grown = 1f - (1f - t) * (1f - t);
            float d = diameter * Mathf.Lerp(0.12f, 1f, Grown);
            pool.size = new Vector3(d, d, Depth);
            pool.fadeFactor = Mathf.Clamp01(age / 1.2f);
            for (int i = 0; i < runs.Length; i++)
            {
                // les filets partent quand la flaque est déjà formée
                float r = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f + i * 0.2f, 1f, Grown));
                float len = Mathf.Max(0.02f, lengths[i] * r);
                runs[i].size = new Vector3(0.30f, len, Depth);
                runs[i].transform.position = transform.position + dirs[i] * (len * 0.5f);
                runs[i].fadeFactor = Mathf.Clamp01(r * 5f);
            }
        }
    }
}
