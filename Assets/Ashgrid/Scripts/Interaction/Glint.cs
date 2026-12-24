using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Fait repérer un objet à ramasser : un petit éclat bref de temps en temps, et une lueur très douce quand le héros approche,
    /// plus nette quand la prise est proposée. Posé par <see cref="Pickup"/> ; l'éclat vient de Resources/Eclat.
    /// </summary>
    public class Glint : MonoBehaviour
    {
        const float SparkFar = 9f, GlowFar = 4.5f;       // au-delà (m), rien
        const float Every = 2.6f, Lasts = 0.55f;         // un éclat toutes les… / sa durée (s)
        const float Size = 0.15f;
        static readonly Color Tone = new(1f, 0.90f, 0.70f);

        static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor"), ColorId = Shader.PropertyToID("_UnlitColor");
        static Material star;
        static Mesh quad;
        static MaterialPropertyBlock block;

        Pickup pickup;
        Renderer[] parts;
        MeshRenderer spark;
        Vector3 center, half;
        float offset, glow;
        int turn = -1;

        /// <summary>Force de la lueur (0 à 1).</summary>
        public float Glow => glow;
        /// <summary>L'éclat peut se dessiner.</summary>
        public bool Ready => spark && spark.sharedMaterial;

        void Start()
        {
            pickup = GetComponent<Pickup>();
            parts = GetComponentsInChildren<MeshRenderer>();
            if (parts.Length == 0) { enabled = false; return; }
            var b = parts[0].bounds;
            foreach (var r in parts) b.Encapsulate(r.bounds);
            center = b.center; half = b.extents;
            offset = Random.Range(0f, Every);              // jamais tous en même temps
            block ??= new MaterialPropertyBlock();
            if (!star) star = Resources.Load<Material>("Eclat/eclat");
            if (!star) return;
            if (!quad)
                quad = new Mesh
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    vertices = new Vector3[] { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(-0.5f, 0.5f), new(0.5f, 0.5f) },
                    uv = new Vector2[] { new(0, 0), new(1, 0), new(0, 1), new(1, 1) },
                    triangles = new[] { 0, 2, 1, 2, 3, 1 },
                    bounds = new Bounds(Vector3.zero, Vector3.one)
                };
            var go = new GameObject("Eclat");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            spark = go.AddComponent<MeshRenderer>();
            spark.sharedMaterial = star;
            spark.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spark.enabled = false;
        }

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            var p = gm ? gm.Player : null;
            if (!p) return;
            float d = Vector3.Distance(p.transform.position + Vector3.up * 1.1f, center);
            if (d > SparkFar && glow <= 0f) { if (spark) spark.enabled = false; return; }

            bool offered = p.Interactor && p.Interactor.Current == pickup;
            float pulse = 0.5f + 0.5f * Mathf.Sin((Time.time + offset) * 2.6f);
            float want = offered ? 0.75f + 0.25f * pulse : Mathf.InverseLerp(GlowFar, 2f, d) * (0.18f + 0.22f * pulse);
            float was = glow;
            glow = Mathf.MoveTowards(glow, want, Time.deltaTime * 2.5f);
            if (glow != was) Light();
            if (spark) Twinkle(p, d);
        }

        /// <summary>La lueur s'ajoute à celle que l'objet a déjà (écran, braise, sérum).</summary>
        void Light()
        {
            foreach (var r in parts)
            {
                if (!r) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i] || !mats[i].HasProperty(EmissiveId)) continue;
                    if (glow <= 0f) { r.SetPropertyBlock(null, i); continue; }
                    r.GetPropertyBlock(block, i);
                    block.SetColor(EmissiveId, mats[i].GetColor(EmissiveId) + Tone * (0.22f * glow));
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        void Twinkle(Player p, float d)
        {
            var cam = p.Cam ? p.Cam.Camera : Camera.main;
            float time = (Time.time + offset) / Every, t = (time - Mathf.Floor(time)) * Every / Lasts;
            float far = Mathf.InverseLerp(SparkFar, SparkFar - 2.5f, d);
            spark.enabled = cam && t < 1f && far > 0f;
            if (!spark.enabled) return;
            var tr = spark.transform;
            if (turn != (int)time)
            {
                // chaque éclat part d'un autre endroit, sur le dessus de l'objet
                turn = (int)time;
                spot = center + new Vector3(Random.Range(-0.6f, 0.6f) * half.x, half.y * 0.9f, Random.Range(-0.6f, 0.6f) * half.z);
            }
            var toCam = (cam.transform.position - spot).normalized;
            float s = Mathf.Sin(t * Mathf.PI);
            tr.SetPositionAndRotation(spot + toCam * 0.04f, Quaternion.LookRotation(-toCam, cam.transform.up) * Quaternion.Euler(0f, 0f, t * 40f));
            float k = Size * s / Mathf.Max(0.001f, transform.lossyScale.x);
            tr.localScale = new Vector3(k, k, k);
            block.Clear();
            block.SetColor(ColorId, new Color(Tone.r, Tone.g, Tone.b, 0.85f * s * far));
            spark.SetPropertyBlock(block);
        }

        Vector3 spot;
    }
}
