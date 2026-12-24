using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// L'écran d'un moniteur d'hôpital : le tracé du cœur se dessine de gauche à droite, un point lumineux en tête,
    /// l'ancien passage s'efface devant lui. Dessous, la courbe du pouls (saturation). Ce qui est tracé reste tracé :
    /// un soin ou une blessure ne change que la suite.
    /// </summary>
    public class HeartMonitor
    {
        const int W = 400, H = 220;             // points de l'image
        const float Sweep = 3.6f;               // secondes pour traverser l'écran
        const float Gap = 0.07f;                // zone effacée devant le point
        const float HeartY = 0.62f, HeartH = 0.30f, PulseY = 0.10f, PulseH = 0.15f;

        public static readonly Color Green = new(0.20f, 1f, 0.38f);
        static readonly Color PulseColor = new(0.25f, 0.85f, 1f);

        readonly float[] heart = new float[W], pulse = new float[W];
        readonly Color[] tint = new Color[W];
        readonly Color[] pixels = new Color[W * H];
        Texture2D tex;
        float clock = -1f, phase;
        int column;

        /// <summary>Battements par minute.</summary>
        public int Bpm { get; private set; } = 72;
        /// <summary>Oxygène dans le sang (%).</summary>
        public int Oxygen { get; private set; } = 98;
        /// <summary>1 à chaque battement, puis retombe : le cœur et le chiffre clignotent avec.</summary>
        public float Beat => Mathf.Exp(-phase * 5f);
        public Texture2D Image => tex;

        /// <summary>Avance le tracé. <paramref name="life"/> : part de vie restante (0 à 1).</summary>
        public void Tick(float now, float life, Color color)
        {
            float bpm = Mathf.Lerp(148f, 68f, Mathf.Pow(Mathf.Clamp01(life), 0.8f));
            Bpm = Mathf.RoundToInt(bpm + Mathf.Sin(now * 0.7f) * 1.6f);
            Oxygen = Mathf.RoundToInt(Mathf.Lerp(81f, 98f, Mathf.Clamp01(life * 1.4f)));
            float step = Sweep / W;
            if (!tex)
            {
                tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                clock = -1f;
            }
            // à l'ouverture, l'écran est déjà plein : le moniteur tournait
            if (clock < 0f || now - clock > Sweep) clock = now - Sweep;
            bool moved = false;
            while (clock + step <= now)
            {
                clock += step;
                phase += step * bpm / 60f;
                if (phase >= 1f) phase -= 1f;
                column = (column + 1) % W;
                float shake = life > 0.25f ? 0f : (Mathf.PerlinNoise(clock * 9f, 0.3f) - 0.5f) * 0.16f;   // mal en point : le tracé tremble
                heart[column] = Wave(phase, life, bpm / 68f) + shake;
                pulse[column] = Pulse(phase) * Mathf.Lerp(0.45f, 1f, life);
                tint[column] = color;
                moved = true;
            }
            if (moved) Paint();
        }

        static float Bell(float x, float at, float width) { float d = (x - at) / width; return Mathf.Exp(-d * d); }

        /// <summary>Un battement : onde P, pointe QRS, onde T.</summary>
        static float Wave(float p, float life, float quick)
        {
            float t = Mathf.Lerp(0.42f, 0.24f, life);   // plus il souffre, plus l'onde T est haute
            float q = (p - 0.215f) / quick;             // la pointe dure toujours le même temps, même quand le cœur s'emballe
            return 0.13f * Bell(p, 0.10f, 0.030f) - 0.13f * Bell(q, -0.030f, 0.010f) + 1.0f * Bell(q, 0f, 0.013f)
                 - 0.32f * Bell(q, 0.035f, 0.013f) + t * Bell(p, 0.48f, 0.055f);
        }

        /// <summary>La courbe du pouls : une montée vive, une petite encoche, une longue descente.</summary>
        static float Pulse(float p)
        {
            p = Mathf.Repeat(p - 0.28f, 1f);
            return p < 0.16f ? Mathf.SmoothStep(0f, 1f, p / 0.16f) : Mathf.Exp(-(p - 0.16f) * 3.4f) * (1f - 0.18f * Bell(p, 0.36f, 0.04f)) * Mathf.InverseLerp(1f, 0.8f, p);
        }

        void Paint()
        {
            var back = new Color(0.005f, 0.030f, 0.018f, 0.94f);
            for (int x = 0; x < W; x++)
            {
                float age = ((column - x + W) % W) / (float)W;             // 0 : à l'instant ; 1 : un tour
                float light = age > 1f - Gap ? 0f : Mathf.Lerp(1f, 0.38f, age);
                float head = Mathf.Exp(-age * 45f);
                int prev = x == 0 || x == column + 1 ? x : x - 1;
                Span(heart, x, prev, HeartY, HeartH, out float a0, out float a1);
                Span(pulse, x, prev, PulseY, PulseH, out float b0, out float b1);
                bool gx = x % 20 == 0, gxx = x % 100 == 0;
                var c = tint[x];
                for (int y = 0; y < H; y++)
                {
                    float grid = (gxx || y % 100 == 0 ? 0.085f : gx || y % 20 == 0 ? 0.04f : 0f);
                    var o = back;
                    o.r += c.r * grid * 0.5f; o.g += c.g * grid; o.b += c.b * grid * 0.6f;
                    if (light > 0f)
                    {
                        Glow(ref o, c, y < a0 ? a0 - y : y > a1 ? y - a1 : 0f, light, head);
                        Glow(ref o, PulseColor, y < b0 ? b0 - y : y > b1 ? y - b1 : 0f, light * 0.75f, head * 0.6f);
                    }
                    pixels[y * W + x] = o;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false);
        }

        static void Span(float[] v, int x, int prev, float at, float height, out float lo, out float hi)
        {
            float a = (at + v[prev] * height) * H, b = (at + v[x] * height) * H;
            lo = Mathf.Min(a, b); hi = Mathf.Max(a, b);
        }

        /// <summary>Un trait net, un halo autour, presque blanc près du point de tête.</summary>
        static void Glow(ref Color o, Color c, float d, float light, float head)
        {
            if (d > 16f) return;
            float core = Mathf.Clamp01(2.3f - d) * light;
            float halo = Mathf.Exp(-d * (0.42f - 0.2f * head)) * (0.34f + 0.6f * head) * light;
            float white = core * (0.18f + 0.75f * head);
            o.r = Mathf.Min(1f, o.r + c.r * (core + halo) + white);
            o.g = Mathf.Min(1f, o.g + c.g * (core + halo) + white);
            o.b = Mathf.Min(1f, o.b + c.b * (core + halo) + white);
        }
    }
}
