using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Les sons du jeu, calculés comme dans Ashgrid (src/audio.js, aucun enregistrement) : tir, pas par surface,
    /// portes, râles des Grillés, déclics des Rampeurs, cœur, tonnerre, bourdon, pluie, radio…
    /// Écrits en WAV dans Assets/Ashgrid/Audio/&lt;nom&gt;_&lt;variante&gt;.wav. Même graine : mêmes sons à chaque fois.
    /// </summary>
    public static class SoundForge
    {
        public const string Dir = "Assets/Ashgrid/Audio";
        const int SR = 44100;
        const float TAU = Mathf.PI * 2f;
        static System.Random rng = new(4207);
        static float Rnd(float a = -1f, float b = 1f) => a + (float)rng.NextDouble() * (b - a);
        static float Rand() => (float)rng.NextDouble();

        // sons longs (boucles d'ambiance) : compressés en mémoire
        static readonly HashSet<string> Long = new() { "wind", "drone", "rain", "radio", "crackle", "hum", "fire", "thunder", "clinic" };

        delegate void Fill(float[] d, int n, int c);

        [MenuItem("Ashgrid/Sons/Générer les sons")]
        public static void GenerateMenu()
        {
            int n = Generate();
            EditorUtility.DisplayDialog("Ashgrid", $"{n} sons écrits dans {Dir}.", "OK");
        }

        public static void GenerateBatch()
        {
            try { Generate(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static bool Present => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/shot_0.wav");

        /// <summary>Les variantes d'un son (« groan » → groan_0, groan_1…).</summary>
        public static AudioClip[] Clips(string name)
        {
            var list = new List<AudioClip>();
            for (int i = 0; i < 16; i++)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/{name}_{i}.wav");
                if (!c) break;
                list.Add(c);
            }
            if (list.Count == 0) Debug.LogWarning($"[Sons] son absent : {name}");
            return list.ToArray();
        }

        public static AudioClip Clip(string name) => Clips(name).FirstOrDefault();

        // --- outils de synthèse (mêmes formules que la version web) --------------------------

        /// <param name="loop">Boucle : durée du fondu (s). On synthétise ce surplus après la fin, puis on le fond dans le début :
        /// le dernier échantillon enchaîne alors sur le premier sans saut (sinon un clic à chaque tour).</param>
        /// <param name="tonal">Fondu linéaire (sons périodiques en phase) plutôt qu'à puissance constante (bruits).</param>
        static float[][] Buf(float sec, Fill fill, int chans = 1, float loop = 0f, bool tonal = false)
        {
            int n = Math.Max(1, (int)(sec * SR)), f = (int)(loop * SR);
            var o = new float[chans][];
            for (int c = 0; c < chans; c++)
            {
                var d = new float[n + f];
                fill(d, n + f, c);
                if (f > 0)
                {
                    var l = new float[n];
                    Array.Copy(d, l, n);
                    for (int i = 0; i < f; i++)
                    {
                        float a = i / (float)f;
                        float wIn = tonal ? a : Mathf.Sqrt(a), wOut = tonal ? 1f - a : Mathf.Sqrt(1f - a);
                        l[i] = d[i] * wIn + d[n + i] * wOut;
                    }
                    d = l;
                }
                float peak = 0.0001f;
                for (int i = 0; i < n; i++) peak = Math.Max(peak, Math.Abs(d[i]));
                float g = 0.9f / peak;
                for (int i = 0; i < n; i++) d[i] *= g;
                o[c] = d;
            }
            return o;
        }

        /// <summary>Résonateur passe-bande (biquad RBJ).</summary>
        static float[] BP(float[] d, float f, float q, float gain = 1f)
        {
            double w = TAU * f / SR, al = Math.Sin(w) / (2 * q), cw = Math.Cos(w);
            double b0 = al, b2 = -al, a0 = 1 + al, a1 = -2 * cw, a2 = 1 - al;
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            var o = new float[d.Length];
            for (int i = 0; i < d.Length; i++)
            {
                double x = d[i];
                double y = (b0 * x + b2 * x2 - a1 * y1 - a2 * y2) / a0;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                o[i] = (float)(y * gain);
            }
            return o;
        }

        static void LP(float[] d, float a) { float y = 0; for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] = y; } }
        static void HP(float[] d, float a) { float y = 0; for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] -= y; } }

        /// <summary>Voix de créature : train d'impulsions glottales filtré par des formants.</summary>
        static float[][] Voice(float sec, float f0a, float f0b, float[,] formants, float rough, float breath) => Buf(sec, (d, n, _) =>
        {
            var src = new float[n];
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                double f0 = (f0a + (f0b - f0a) * t) * (1 + 0.06 * Math.Sin(i / (double)SR * 31) + rough * Rnd(-0.25f, 0.25f));
                ph += f0 / SR;
                if (ph >= 1) ph -= 1;
                float env = Math.Min(1f, t * 8) * Mathf.Pow(1 - t, 1.4f);
                src[i] = ((ph < 0.12 ? (float)(1 - ph / 0.12) : 0f) * 1.6f - 0.2f + Rnd() * breath) * env;
            }
            for (int k = 0; k < formants.GetLength(0); k++)
            {
                var y = BP(src, formants[k, 0], formants[k, 1], formants[k, 2]);
                for (int i = 0; i < n; i++) d[i] += y[i];
            }
        });

        static float[][] Metal(float sec, float[] freqs, float noise, float tau) => Buf(sec, (d, n, _) =>
        {
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float s = Rnd() * Mathf.Exp(-t / 0.003f) * noise;
                foreach (var f in freqs) s += Mathf.Sin(TAU * f * t) * Mathf.Exp(-t / tau) * 0.3f;
                d[i] = s;
            }
        });

        static float[][] Creak(float sec, int v) => Buf(sec, (d, n, _) =>
        {
            double ph = 0;
            var src = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                double f = 95 + 60 * Math.Sin(t * 7 + v) + 40 * Math.Sin(t * 23) + Rnd(-15, 15);
                ph += f / SR;
                if (ph >= 1) ph -= 1;
                src[i] = (ph < 0.05 ? 1f : 0f) * Mathf.Sin(Mathf.PI * Math.Min(1f, t * 1.6f)) * (0.5f + 0.5f * Mathf.Sin(t * 40));
            }
            foreach (var (f, q) in new[] { (420f, 8f), (1150f, 10f), (2400f, 12f) })
            {
                var y = BP(src, f, q);
                for (int i = 0; i < n; i++) d[i] += y[i];
            }
            int tail = (int)(0.12f * SR);
            for (int i = n - tail; i < n; i++) d[i] += Rnd() * 0.3f * Mathf.Exp(-(i - n + tail) / 900f);
        });

        /// <summary>Mélange de plusieurs sons décalés dans le temps (rechargement).</summary>
        static float[][] Mix(params (float[][] snd, float at, float gain)[] parts)
        {
            int n = parts.Max(p => (int)(p.at * SR) + p.snd[0].Length);
            return Buf(n / (float)SR, (d, len, _) =>
            {
                foreach (var (snd, at, gain) in parts)
                {
                    int k = (int)(at * SR);
                    for (int i = 0; i < snd[0].Length && k + i < len; i++) d[k + i] += snd[0][i] * gain;
                }
            });
        }

        // --- les sons ------------------------------------------------------------------------

        static Dictionary<string, List<float[][]>> Build()
        {
            rng = new System.Random(4207);
            var B = new Dictionary<string, List<float[][]>>();
            void Add(string k, float[][] b) { if (!B.TryGetValue(k, out var l)) B[k] = l = new List<float[][]>(); l.Add(b); }

            // Coup de pistolet : déclic, claquement, souffle, grave
            for (int v = 0; v < 3; v++)
            {
                int vv = v;
                Add("shot", Buf(0.5f, (d, n, _) =>
                {
                    float lp = 0, lp2 = 0;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SR, w = Rnd();
                        lp += 0.3f * (w - lp); lp2 += 0.04f * (w - lp2);
                        float crack = w * Mathf.Exp(-t / 0.0025f) * 1.4f;
                        float blast = lp * Mathf.Exp(-t / 0.035f) * 1.3f;
                        float body = lp2 * Mathf.Exp(-t / 0.11f) * 4f;
                        float sub = Mathf.Sin(TAU * (70 - 120 * t) * t) * Mathf.Exp(-t / 0.07f) * (0.9f + vv * 0.1f);
                        d[i] = crack + blast + body + sub;
                    }
                }));
            }
            Add("dry", Metal(0.08f, new[] { 3100f, 4700f }, 0.8f, 0.01f));
            var magOut = Metal(0.15f, new[] { 900f, 1700f, 2600f }, 0.7f, 0.02f);
            var magIn = Metal(0.18f, new[] { 700f, 1300f, 2300f }, 1f, 0.025f);
            var slide = Buf(0.25f, (d, n, _) =>
            {
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR;
                    float s = Rnd() * 0.15f * (t < 0.1f ? 1 : 0);
                    foreach (var (t0, f) in new[] { (0f, 2100f), (0.12f, 1500f) })
                    {
                        float dt = t - t0;
                        if (dt > 0) s += Rnd() * Mathf.Exp(-dt / 0.002f) + Mathf.Sin(TAU * f * dt) * 0.4f * Mathf.Exp(-dt / 0.02f);
                    }
                    d[i] = s;
                }
            });
            Add("mag_out", magOut); Add("mag_in", magIn); Add("slide", slide);
            Add("reload", Mix((magOut, 0f, 0.8f), (magIn, 0.75f, 1f), (slide, 1.3f, 0.9f)));
            Add("shell", Metal(0.3f, new[] { 4200f, 6300f, 8100f }, 0.3f, 0.05f));
            Add("shell", Metal(0.3f, new[] { 3900f, 5800f, 7700f }, 0.3f, 0.06f));
            Add("switch", Metal(0.07f, new[] { 2600f, 4100f }, 1f, 0.006f));   // interrupteur de la lampe

            // Pas : graviers, carrelage, sol mouillé, flaque, tôle
            for (int v = 0; v < 5; v++)
            {
                int vv = v;
                Add("step_out", Buf(0.16f, (d, n, _) =>
                {
                    int grains = 14 + (int)(Rand() * 10);
                    for (int g = 0; g < grains; g++)
                    {
                        int at = (int)(Rnd(0, 0.07f) * SR); float a = Rnd(0.2f, 1f);
                        for (int j = 0; j < 90 && at + j < n; j++) d[at + j] += Rnd() * a * Mathf.Exp(-j / 18f);
                    }
                    float lp = 0;
                    for (int i = 0; i < n; i++) { float t = i / (float)SR; lp += 0.03f * (Rnd() - lp); d[i] = d[i] * 0.5f + lp * 6 * Mathf.Exp(-t / 0.03f); }
                }));
                Add("step_in", Buf(0.14f, (d, n, _) =>
                {
                    float lp = 0;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SR;
                        lp += 0.08f * (Rnd() - lp);
                        d[i] = Rnd() * Mathf.Exp(-t / 0.004f) * 0.8f + lp * 3 * Mathf.Exp(-t / 0.025f) + Mathf.Sin(TAU * (180 + vv * 13) * t) * Mathf.Exp(-t / 0.02f) * 0.4f;
                    }
                }));
                // linoléum : talon sourd, puis la semelle qui frotte (un souffle étouffé : la note pure à 2,6 kHz
                // de la première version tintait comme de la vaisselle)
                Add("step_lino", Buf(0.18f, (d, n, _) =>
                {
                    float lp = 0;
                    var scuff = new float[n];
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SR;
                        lp += 0.04f * (Rnd() - lp);
                        d[i] = lp * 4 * Mathf.Exp(-t / 0.03f) + Mathf.Sin(TAU * (110 + vv * 8) * t) * Mathf.Exp(-t / 0.022f) * 0.45f;
                        float e = t < 0.035f ? 0f : Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.035f) / 0.1f));
                        scuff[i] = Rnd() * e;
                    }
                    scuff = BP(scuff, 1300 + vv * 110, 0.9f);
                    for (int i = 0; i < n; i++) d[i] += scuff[i] * 0.3f;
                }));
                Add("step_wet", Buf(0.2f, (d, n, _) =>
                {
                    float lp = 0;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SR, w = Rnd();
                        lp += 0.05f * (w - lp);
                        d[i] = lp * 5 * Mathf.Exp(-t / 0.016f) + w * 0.3f * Mathf.Exp(-t / 0.05f) * (1 - Mathf.Exp(-t / 0.006f));
                    }
                    HP(d, 0.015f);
                    for (int k = 0; k < 3; k++)
                    {
                        int at = (int)(Rnd(0.03f, 0.14f) * SR); float f = Rnd(1600, 3200);
                        for (int j = 0; j < 0.02f * SR && at + j < n; j++) { float t = j / (float)SR; d[at + j] += Mathf.Sin(TAU * f * (1 + t * 25) * t) * Mathf.Exp(-t / 0.004f) * 0.2f; }
                    }
                }));
                Add("step_splash", Buf(0.4f, (d, n, _) =>
                {
                    float lp = 0;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SR, w = Rnd();
                        lp += 0.12f * (w - lp);
                        d[i] = lp * 2.2f * Mathf.Exp(-t / 0.03f) + w * 0.6f * Mathf.Exp(-t / 0.09f) * (1 - Mathf.Exp(-t / 0.01f));
                    }
                    HP(d, 0.03f);
                    for (int k = 0; k < 7; k++)
                    {
                        int at = (int)(Rnd(0.02f, 0.3f) * SR); float f = Rnd(700, 1900);
                        for (int j = 0; j < 0.03f * SR && at + j < n; j++) { float t = j / (float)SR; d[at + j] += Mathf.Sin(TAU * f * (1 + t * 40) * t) * Mathf.Exp(-t / 0.006f) * 0.3f; }
                    }
                }));
                Add("step_metal", Buf(0.3f, (d, n, _) =>
                {
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SR;
                        float s = Rnd() * Mathf.Exp(-t / 0.004f) * 0.7f;
                        foreach (var f in new[] { 210f + vv * 11, 560f + vv * 19, 1240f + vv * 31 }) s += Mathf.Sin(TAU * f * t) * Mathf.Exp(-t / 0.045f) * 0.3f;
                        d[i] = s;
                    }
                }));
            }

            // Relais sous tension (boucle de 3 s)
            Add("crackle", Buf(3f, (d, n, _) =>
            {
                float burst = 0;
                for (int i = 0; i < n; i++)
                {
                    if (Rand() < 0.00004f) burst = Rnd(0.01f, 0.06f) * SR;
                    bool on = burst > 0;
                    if (on) burst--;
                    d[i] = (on ? Rnd() * (Rand() < 0.3f ? 1 : 0.35f) : 0) + (Rand() < 0.0004f ? Rnd() * 0.9f : 0) + Rnd() * 0.015f;
                }
                HP(d, 0.2f);
            }, 1, 0.2f));

            // Portes, serrures, objets
            for (int v = 0; v < 2; v++) Add("door", Creak(1.3f, v));
            Add("lid", Creak(0.6f, 2));
            Add("locked", Buf(0.5f, (d, n, _) =>
            {
                foreach (var t0 in new[] { 0f, 0.08f, 0.15f, 0.27f, 0.33f })
                {
                    int k = (int)(t0 * SR);
                    for (int j = 0; k + j < n && j < 4000; j++) { float t = j / (float)SR; d[k + j] += Rnd() * Mathf.Exp(-t / 0.003f) + Mathf.Sin(TAU * 1300 * t) * 0.3f * Mathf.Exp(-t / 0.03f); }
                }
            }));
            Add("unlock", Metal(0.4f, new[] { 520f, 1100f, 1900f }, 1.2f, 0.08f));
            Add("door_shut", Buf(0.5f, (d, n, _) =>
            {
                float lp = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR;
                    lp += 0.05f * (Rnd() - lp);
                    d[i] = lp * 5 * Mathf.Exp(-t / 0.06f) + Mathf.Sin(TAU * 85 * t) * Mathf.Exp(-t / 0.08f) * 0.7f + Rnd() * Mathf.Exp(-t / 0.003f) * 0.5f;
                }
            }));
            Add("pickup", Buf(0.3f, (d, n, _) =>
            {
                for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Rnd() * Mathf.Exp(-t / 0.006f) * 0.6f + Mathf.Sin(TAU * 160 * t) * Mathf.Exp(-t / 0.05f); }
            }));
            Add("paper", Buf(0.45f, (d, n, _) =>
            {
                float lp = 0;
                for (int i = 0; i < n; i++) { float t = i / (float)n; lp += 0.5f * (Rnd() - lp); d[i] = lp * (0.3f + 0.7f * Mathf.Abs(Mathf.Sin(t * 19))) * Mathf.Sin(Mathf.PI * t); }
            }));
            Add("heal", Buf(0.9f, (d, n, _) =>
            {
                float lp = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR;
                    lp += 0.6f * (Rnd() - lp);
                    d[i] = (t > 0.15f ? lp * Mathf.Exp(-(t - 0.15f) / 0.25f) : 0) + (t < 0.03f ? Rnd() * Mathf.Exp(-t / 0.004f) : 0);
                }
            }));
            Add("swish", Buf(0.25f, (d, n, _) =>
            {
                float lp = 0;
                for (int i = 0; i < n; i++) { float t = i / (float)n; lp += (0.05f + 0.4f * Mathf.Sin(Mathf.PI * t)) * (Rnd() - lp); d[i] = lp * Mathf.Sin(Mathf.PI * t); }
            }));
            for (int v = 0; v < 3; v++)
            {
                int vv = v;
                Add("flesh", Buf(0.25f, (d, n, _) =>
                {
                    float lp = 0;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SR;
                        lp += 0.05f * (Rnd() - lp);
                        d[i] = lp * 5 * Mathf.Exp(-t / 0.04f) + Rnd() * 0.4f * Mathf.Exp(-t / 0.01f) + Mathf.Sin(TAU * (90 + vv * 20) * t) * Mathf.Exp(-t / 0.05f);
                    }
                }));
                Add("impact", Buf(0.3f, (d, n, _) =>
                {
                    for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Rnd() * Mathf.Exp(-t / 0.004f) + Rnd() * 0.25f * Mathf.Exp(-t / 0.06f) * (Rand() < 0.3f ? 1 : 0); }
                }));
            }
            // Terminal de sauvegarde : deux bips de vieux moniteur, puis le ronflement du tube
            Add("save", Buf(1.2f, (d, n, _) =>
            {
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR;
                    float beep = (t < 0.12f || (t > 0.2f && t < 0.32f)) ? Mathf.Sin(TAU * 880 * t) * 0.5f : 0f;
                    d[i] = beep + Mathf.Sin(TAU * 15734f / 64f * t) * 0.05f * Mathf.Exp(-t / 0.8f) + Rnd() * 0.02f;
                }
            }));

            // Grillés : râles graves et rauques
            for (int v = 0; v < 4; v++)
                Add("groan", Voice(Rnd(1.3f, 2.2f), Rnd(70, 95), Rnd(50, 65), new[,] { { Rnd(400, 600), 6, 1 }, { Rnd(900, 1200), 8, 0.6f }, { 2500, 10, 0.25f } }, 0.8f, 0.35f));
            Add("alert", Voice(1.1f, 210, 120, new[,] { { 700f, 5, 1 }, { 1200, 6, 0.8f }, { 2800, 8, 0.4f } }, 1f, 0.6f));
            Add("husk_attack", Voice(0.6f, 160, 140, new[,] { { 650f, 5, 1 }, { 1100, 6, 0.7f } }, 1.2f, 0.7f));
            Add("husk_die", Voice(1.6f, 90, 40, new[,] { { 350f, 5, 1 }, { 800, 6, 0.6f } }, 1.4f, 0.5f));
            // Rampeurs : déclics rapides et cri strident
            for (int v = 0; v < 3; v++)
                Add("click", Buf(0.5f, (d, n, _) =>
                {
                    int count = 4 + (int)(Rand() * 5);
                    float at = 0;
                    for (int k = 0; k < count; k++)
                    {
                        at += Rnd(0.03f, 0.08f);
                        int s = (int)(at * SR); float f = Rnd(2500, 3800);
                        for (int j = 0; j < 900 && s + j < n; j++) d[s + j] += Mathf.Sin(TAU * f * j / SR) * Mathf.Exp(-j / 90f);
                    }
                }));
            Add("screech", Voice(0.8f, 480, 650, new[,] { { 1800f, 4, 1 }, { 3200, 5, 0.8f }, { 5200, 6, 0.4f } }, 1.6f, 0.9f));
            Add("skitter_die", Voice(0.7f, 600, 200, new[,] { { 1500f, 4, 1 }, { 3000, 5, 0.6f } }, 1.8f, 0.8f));
            Add("hurt", Voice(0.35f, 230, 190, new[,] { { 750f, 6, 1 }, { 1250, 7, 0.7f }, { 2900, 8, 0.3f } }, 0.6f, 0.4f));
            Add("heart", Buf(0.9f, (d, n, _) =>
            {
                foreach (var (t0, a) in new[] { (0f, 1f), (0.22f, 0.7f) })
                {
                    int k = (int)(t0 * SR);
                    for (int j = 0; k + j < n; j++) { float t = j / (float)SR; d[k + j] += Mathf.Sin(TAU * (55 - 30 * t) * t) * Mathf.Exp(-t / 0.06f) * a; }
                }
            }));
            // Coup de cordes dissonant quand un monstre vous remarque
            Add("stinger", Buf(2.4f, (d, n, _) =>
            {
                var fs = new[] { 523f, 554f, 740f, 784f, 1046f };
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR, s = 0;
                    foreach (var f in fs) s += (t * f * (1 + 0.003f * Mathf.Sin(t * 6))) % 1f - 0.5f;
                    d[i] = s * Math.Min(1f, t * 60) * Mathf.Exp(-t / 0.7f) + Rnd() * 0.3f * Mathf.Exp(-t / 0.05f);
                }
                LP(d, 0.3f);
            }));
            Add("clang", Buf(3.5f, (d, n, _) =>
            {
                var fs = new[] { 220f, 341f, 517f, 763f, 1130f };
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR, s = Rnd() * Mathf.Exp(-t / 0.01f) * 0.5f;
                    for (int k = 0; k < fs.Length; k++) s += Mathf.Sin(TAU * fs[k] * t) * Mathf.Exp(-t / (1.4f / (k + 1))) * 0.3f;
                    d[i] = s;
                }
            }));
            Add("thud", Buf(0.6f, (d, n, _) =>
            {
                float lp = 0;
                for (int i = 0; i < n; i++) { float t = i / (float)SR; lp += 0.02f * (Rnd() - lp); d[i] = lp * 8 * Mathf.Exp(-t / 0.12f) + Mathf.Sin(TAU * 45 * t) * Mathf.Exp(-t / 0.15f); }
            }));
            Add("spark", Buf(0.4f, (d, n, _) =>
            {
                for (int i = 0; i < n; i++) d[i] = (Rand() < 0.02f ? Rnd() : 0) * Mathf.Exp(-i / (float)n * 4) + Rnd() * 0.1f * Mathf.Exp(-i / (float)n * 8);
            }));
            Add("blackout", Buf(1.5f, (d, n, _) =>
            {
                for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Mathf.Sin(TAU * (100 - 60 * t) * t) * Mathf.Exp(-t / 0.5f) * 0.8f + (Rand() < 0.01f ? Rnd() : 0) * Mathf.Exp(-t / 0.2f); }
            }));
            Add("breaker", Buf(2.2f, (d, n, _) =>
            {
                float lp = 0;
                var fs = new[] { 180f, 410f, 870f, 1430f };
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR;
                    lp += 0.03f * (Rnd() - lp);
                    float s = lp * 6 * Mathf.Exp(-t / 0.08f) + Mathf.Sin(TAU * 55 * t) * Mathf.Exp(-t / 0.25f) * 0.8f;
                    for (int k = 0; k < fs.Length; k++) s += Mathf.Sin(TAU * fs[k] * t) * Mathf.Exp(-t / (0.9f / (k + 1))) * 0.18f;
                    d[i] = s;
                }
            }));

            // The Lineman : arc électrique, charge, voix énorme
            for (int v = 0; v < 2; v++)
                Add("arc", Buf(0.9f, (d, n, _) =>
                {
                    double ph = 0;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SR;
                        ph += (100 + 20 * Math.Sin(t * 40)) / SR;
                        float buzz = ((ph % 1) < 0.5 ? 1 : -1) * 0.35f * Mathf.Exp(-t / 0.35f);
                        float crackle = (Rand() < 0.08f ? Rnd() : 0) * Mathf.Exp(-t / 0.25f) * 1.4f;
                        float snap = Rnd() * Mathf.Exp(-t / 0.012f) * 1.6f;
                        d[i] = buzz + crackle + snap;
                    }
                    HP(d, 0.25f);
                }));
            Add("charge", Buf(1.3f, (d, n, _) =>
            {
                double ph = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR, k = i / (float)n;
                    ph += (60 + 380 * k * k) / SR;
                    float saw = (float)(ph % 1) * 2 - 1;
                    d[i] = saw * 0.45f * k + (Rand() < 0.02f + 0.1f * k ? Rnd() : 0) * 0.7f * k + Mathf.Sin(TAU * 50 * t) * 0.2f;
                }
            }));
            Add("zap", Buf(0.22f, (d, n, _) =>
            {
                for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = (Rand() < 0.25f ? Rnd() : 0) * Mathf.Exp(-t / 0.05f) + Mathf.Sin(TAU * 1800 * t * (1 - t)) * 0.3f * Mathf.Exp(-t / 0.04f); }
            }));
            Add("lm_roar", Voice(2.2f, 62, 44, new[,] { { 300f, 4, 1 }, { 620, 5, 0.8f }, { 1500, 7, 0.35f }, { 2600, 9, 0.15f } }, 1.3f, 0.5f));
            Add("lm_roar", Voice(1.8f, 75, 50, new[,] { { 280f, 4, 1 }, { 700, 5, 0.7f }, { 1700, 7, 0.3f } }, 1.5f, 0.6f));
            Add("lm_die", Voice(3.4f, 70, 22, new[,] { { 260f, 4, 1 }, { 560, 5, 0.7f }, { 1300, 7, 0.3f } }, 1.6f, 0.6f));

            // Tonnerre : craquement, puis grondement qui roule et s'éteint
            for (int v = 0; v < 3; v++)
                Add("thunder", Buf(7f, (d, n, _) =>
                {
                    float b = 0, l2 = 0;
                    var rolls = new[] { 0f, Rnd(0.6f, 1.2f), Rnd(1.6f, 2.6f), Rnd(2.8f, 4f) };
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SR;
                        b += 0.02f * (Rnd() - b);
                        l2 += 0.004f * (b - l2);
                        float env = 0;
                        foreach (var r0 in rolls) if (t >= r0) env += Mathf.Exp(-(t - r0) / 1f) * (r0 > 0 ? 0.7f : 1f);
                        env *= Math.Min(1f, t / 0.05f);
                        d[i] = (b * 0.6f + l2 * 9) * env + Rnd() * 1.6f * Mathf.Exp(-t / 0.05f) * (t < 0.25f ? 1 : 0);
                    }
                }));

            // Boucles d'ambiance
            Add("wind", Buf(12f, (d, n, c) =>
            {
                float lp = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)n;
                    lp += 0.012f * (Rnd() - lp);
                    float gust = 0.5f + 0.5f * Mathf.Sin(TAU * (t * 3 + c * 0.2f)) * Mathf.Sin(TAU * t * 7);
                    d[i] = lp * (0.6f + gust);
                }
                var whistle = BP(d, 700 + c * 90, 18);
                for (int i = 0; i < n; i++) d[i] += whistle[i] * 0.4f * (0.5f + 0.5f * Mathf.Sin(TAU * i / n * 2));
            }, 2, 0.5f));
            Add("drone", Buf(10f, (d, n, c) =>
            {
                var parts = new[] { (41.2f, 1f), (41.9f, 0.8f), (61.7f, 0.5f), (87.3f, 0.35f), (92.5f, 0.25f) };
                for (int i = 0; i < n; i++)
                {
                    double t = i / (double)SR, s = 0;
                    foreach (var (f, a) in parts) { double ff = f * (1 + c * 0.004); s += ((t * ff) % 1 - 0.5) * a; }
                    d[i] = (float)s;
                }
                LP(d, 0.02f);
            }, 2, 1f));
            Add("hum", Buf(1f, (d, n, _) =>
            {
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR;
                    // ballast de néon : 100 Hz et ses harmoniques, doux (ni impulsion carrée ni souffle : ça grésillait)
                    d[i] = (Mathf.Sin(TAU * 100 * t) * 0.55f + Mathf.Sin(TAU * 200 * t) * 0.28f + Mathf.Sin(TAU * 300 * t) * 0.12f + Mathf.Sin(TAU * 400 * t) * 0.05f)
                         * (1f + 0.08f * Mathf.Sin(TAU * t));
                }
            }, 1, 0.05f, true));
            Add("fire", Buf(4f, (d, n, _) =>
            {
                float lp = 0;
                for (int i = 0; i < n; i++)
                {
                    lp += 0.04f * (Rnd() - lp);
                    d[i] += lp * 2;
                    if (Rand() < 0.0006f) for (int j = 0; j < 300 && i + j < n; j++) d[i + j] += Rnd() * Mathf.Exp(-j / 40f);
                }
            }, 1, 0.3f));
            Add("rain", Buf(8f, (d, n, _) =>
            {
                float lp = 0;
                for (int i = 0; i < n; i++)
                {
                    lp += 0.3f * (Rnd() - lp);
                    d[i] += lp * 0.5f;
                    if (Rand() < 0.006f) { float a = Rnd(0.15f, 0.7f), w = Rnd(6, 30); for (int j = 0; j < 160 && i + j < n; j++) d[i + j] += Rnd() * a * Mathf.Exp(-j / w); }
                }
                HP(d, 0.06f);
            }, 2, 0.4f));
            Add("radio", Buf(16f, (d, n, _) =>
            {
                var chords = new[] { new[] { 220f, 261.6f, 329.6f }, new[] { 196f, 246.9f, 293.7f }, new[] { 174.6f, 220f, 261.6f }, new[] { 164.8f, 207.7f, 246.9f } };
                for (int i = 0; i < n; i++)
                {
                    double t = i / (double)SR; int k = (int)(t / 4) % 4; double lt = t % 4;
                    double s = 0;
                    foreach (var f in chords[k]) s += Math.Sin(TAU * f * t + Math.Sin(TAU * 0.3 * t) * 0.5) * 0.3 + Math.Sin(TAU * f * 2.003 * t) * 0.06;
                    s *= Math.Min(1, lt * 2) * Math.Min(1, (4 - lt) * 2);
                    d[i] = (float)(s * (0.8 + 0.2 * Math.Sin(TAU * 5 * t))) + (Rand() < 0.003f ? Rnd() * 0.6f : 0) + Rnd() * 0.04f;
                }
                HP(d, 0.05f);
            }, 1, 0.3f));

            // --- niveau 2. Toujours ajouter à la fin : les sons d'avant gardent ainsi leur tirage ---

            // La clinique : une ventilation qui respire, et des gouttes, loin
            Add("clinic", Buf(14f, (d, n, c) =>
            {
                float lp = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR;
                    lp += 0.02f * (Rnd() - lp);
                    d[i] = lp * (2.2f + 0.7f * Mathf.Sin(TAU * t * 2f / 14f)) + Mathf.Sin(TAU * 50f * t) * 0.05f + Mathf.Sin(TAU * (100f + c) * t) * 0.02f;
                }
                foreach (var (at, f, a) in new[] { (1.7f, 1150f, 0.16f), (5.1f, 980f, 0.12f), (5.9f, 1240f, 0.08f), (9.4f, 1060f, 0.15f), (12.2f, 1310f, 0.07f) })
                    foreach (var (echo, g) in new[] { (0f, 1f), (0.19f, 0.45f), (0.41f, 0.2f) })
                    {
                        int k = (int)((at + echo) * SR);
                        for (int j = 0; j < 0.12f * SR && k + j < n; j++) { float t = j / (float)SR; d[k + j] += Mathf.Sin(TAU * f * (1 + t * 4) * t) * Mathf.Exp(-t / 0.022f) * a * g; }
                    }
            }, 2, 0.6f));
            // Noyau de Cendre : un souffle de braises qui prend, puis crépite
            Add("core_ash", Buf(2.6f, (d, n, _) =>
            {
                float lp = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR, env = Mathf.Min(1f, t / 0.25f) * Mathf.Exp(-t / 0.9f);
                    lp += (0.03f + 0.12f * env) * (Rnd() - lp);
                    d[i] += lp * 3.2f * env + Mathf.Sin(TAU * 48 * t) * 0.5f * env;
                    if (Rand() < 0.0011f) for (int j = 0; j < 260 && i + j < n; j++) d[i + j] += Rnd() * 0.8f * Mathf.Exp(-j / 35f) * Mathf.Exp(-t / 1.2f);
                }
            }));
            // Noyau de Foudre : la charge monte, claque, et se propage
            Add("core_storm", Buf(2.4f, (d, n, _) =>
            {
                double ph = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR;
                    if (t < 0.7f)
                    {
                        float k = t / 0.7f;
                        ph += (90 + 900 * k * k) / SR;
                        d[i] = ((float)(ph % 1) - 0.5f) * 0.5f * k + (Rand() < 0.12f * k ? Rnd() : 0) * 0.6f;
                    }
                    else
                    {
                        float u = t - 0.7f;
                        d[i] = Rnd() * 1.8f * Mathf.Exp(-u / 0.018f) + (Rand() < 0.1f ? Rnd() : 0) * Mathf.Exp(-u / 0.35f)
                             + Mathf.Sin(TAU * 100 * u) * 0.35f * Mathf.Exp(-u / 0.7f) + Mathf.Sin(TAU * 41 * u) * Mathf.Exp(-u / 0.3f);
                    }
                }
            }));
            // Noyau du Silence : un son qui se retire, aspiré, puis un seul battement sourd
            Add("core_silence", Buf(3f, (d, n, _) =>
            {
                float lp = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR, k = Mathf.Clamp01(t / 1.5f);
                    float suck = t < 1.5f ? k * k * k : 0f;
                    lp += (0.25f - 0.22f * k) * (Rnd() - lp);
                    d[i] = lp * 1.6f * suck + Mathf.Sin(TAU * (190 - 70 * k) * t) * 0.35f * suck;
                    if (t > 1.75f) { float u = t - 1.75f; d[i] = Mathf.Sin(TAU * (46 - 14 * u) * u) * Mathf.Exp(-u / 0.28f); }
                }
            }));
            // Brancardier : il racle le sol et gronde avant de charger
            Add("boss_charge", Mix((Voice(1f, 85, 150, new[,] { { 420f, 5, 1 }, { 950, 6, 0.8f }, { 2300, 8, 0.4f } }, 1.3f, 0.8f), 0f, 1f), (Creak(0.6f, 5), 0.15f, 0.5f)));
            // Couveuse : des claquements qui s'accélèrent
            Add("boss_leap", Buf(0.65f, (d, n, _) =>
            {
                float at = 0f, gap = 0.11f;
                while (at < 0.6f)
                {
                    int s = (int)(at * SR); float f = Rnd(1700, 2600);
                    for (int j = 0; j < 1100 && s + j < n; j++) d[s + j] += (Mathf.Sin(TAU * f * j / SR) + Rnd() * 0.4f) * Mathf.Exp(-j / 130f) * (0.4f + at);
                    at += gap; gap = Mathf.Max(0.022f, gap * 0.8f);
                }
            }));
            // Chirurgien : ses câbles se chargent (1,5 s, comme l'annonce de l'attaque)
            Add("boss_arc", Buf(1.5f, (d, n, _) =>
            {
                double ph = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR, k = i / (float)n;
                    ph += (120 + 1500 * k * k * k) / SR;
                    d[i] = Mathf.Sin((float)(ph % 1) * TAU) * 0.4f * k + (Rand() < 0.01f + 0.16f * k * k ? Rnd() : 0) * (0.3f + 0.7f * k) + Mathf.Sin(TAU * 100 * t) * 0.18f;
                }
            }));
            return B;
        }

        // --- écriture -------------------------------------------------------------------------

        // sons ajoutés après la première génération : on les écrit sans toucher aux autres
        static readonly string[] Added = { "clinic", "core_ash", "core_storm", "core_silence", "boss_charge", "boss_leap", "boss_arc" };

        /// <summary>Écrit seulement les sons absents. Ne fait rien s'ils sont tous là.</summary>
        public static void GenerateMissing()
        {
            if (Added.Any(n => !File.Exists($"{Dir}/{n}_0.wav"))) Generate(true);
        }

        public static int Generate(bool onlyMissing = false)
        {
            Directory.CreateDirectory(Dir);
            var all = Build();
            int count = 0;
            var paths = new List<(string path, bool longClip)>();
            foreach (var (name, list) in all)
                for (int v = 0; v < list.Count; v++)
                {
                    string path = $"{Dir}/{name}_{v}.wav";
                    if (onlyMissing && File.Exists(path)) continue;
                    WriteWav(path, list[v]);
                    paths.Add((path, Long.Contains(name)));
                    count++;
                }
            AssetDatabase.Refresh();
            foreach (var (path, longClip) in paths)
            {
                if (AssetImporter.GetAtPath(path) is not AudioImporter ai) continue;
                var s = ai.defaultSampleSettings;
                var load = longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                if (s.loadType == load && s.compressionFormat == AudioCompressionFormat.Vorbis) continue;
                s.loadType = load; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.7f;
                ai.defaultSampleSettings = s;
                ai.SaveAndReimport();
            }
            Debug.Log($"[Sons] {count} sons écrits dans {Dir}");
            return count;
        }

        static void WriteWav(string path, float[][] ch)
        {
            int n = ch[0].Length, c = ch.Length;
            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var w = new BinaryWriter(fs);
            int data = n * c * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)c);
            w.Write(SR); w.Write(SR * c * 2); w.Write((short)(c * 2)); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data);
            for (int i = 0; i < n; i++)
                for (int k = 0; k < c; k++)
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(ch[k][i] * 32767f), -32768, 32767));
        }
    }
}
