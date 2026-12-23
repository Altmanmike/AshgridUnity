using System.Collections.Generic;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Néon, plafonnier ou applique relié au courant d'une zone : stable, qui grésille, mourant ou mort.
    /// Fait varier aussi l'émission des matériaux (tube du néon, abat-jour), lue sur le matériau lui-même.
    /// </summary>
    public class GridLight : MonoBehaviour
    {
        public enum Mode { Steady, Buzz, Dying, Dead }

        public string zone = "secours";
        public Mode mode = Mode.Steady;
        public Light[] lights;
        public Renderer[] emissive;
        [Tooltip("« _EmissiveColor » (HDRP) ou « _EmissionColor » (Built-in, URP).")]
        public string emissionProperty = "_EmissiveColor";
        [Tooltip("Couleur d'émission si le matériau n'en a pas (sinon : celle du matériau).")]
        [ColorUsage(false, true)] public Color emissionColor = Color.black;
        public AudioSource hum;
        [Tooltip("Durée du fondu à l'allumage et à la coupure.")]
        public float fade = 0.4f;

        struct Slot { public Renderer r; public int index; public Color color; }

        float[] baseIntensity;
        float power, phase, dropT, humVol, humLevel;
        MaterialPropertyBlock block;
        int emissionId;
        readonly List<Slot> slots = new();

        void Awake()
        {
            if (lights == null || lights.Length == 0) lights = GetComponentsInChildren<Light>();
            baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) baseIntensity[i] = lights[i].intensity;
            block = new MaterialPropertyBlock();
            emissionId = Shader.PropertyToID(emissionProperty);
            if (emissive != null)
                foreach (var r in emissive)
                {
                    if (!r) continue;
                    var mats = r.sharedMaterials;
                    bool any = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (!mats[i] || !mats[i].HasProperty(emissionId)) continue;
                        var c = mats[i].GetColor(emissionId);
                        if (c.maxColorComponent < 0.0001f) continue;
                        slots.Add(new Slot { r = r, index = i, color = c });
                        any = true;
                    }
                    if (!any && emissionColor.maxColorComponent > 0f) slots.Add(new Slot { r = r, index = -1, color = emissionColor });
                }
            phase = Random.value * 100f;
            if (hum) humVol = hum.volume;
            power = PowerGrid.IsOn(zone) && mode != Mode.Dead ? 1f : 0f;
        }

        void Update()
        {
            bool on = mode != Mode.Dead && PowerGrid.IsOn(zone);
            power = Mathf.MoveTowards(power, on ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, fade));
            phase += Time.deltaTime;
            float f = power;
            switch (mode)
            {
                case Mode.Buzz:
                    f *= 0.9f + 0.1f * Mathf.PerlinNoise(phase * 18f, 0.3f);
                    break;
                case Mode.Dying:
                    // de longues coupures, puis il repart en clignotant
                    dropT -= Time.deltaTime;
                    if (dropT < -Random.Range(0.6f, 4f)) dropT = Random.Range(0.08f, 0.9f);
                    if (dropT > 0f) f *= Random.value < 0.5f ? 0.05f : 0.6f;
                    break;
            }
            for (int i = 0; i < lights.Length; i++)
            {
                if (!lights[i]) continue;
                lights[i].intensity = baseIntensity[i] * f;
                lights[i].enabled = f > 0.01f;
            }
            foreach (var s in slots)
            {
                if (!s.r) continue;
                block.Clear();
                block.SetColor(emissionId, s.color * f);
                if (s.index >= 0) s.r.SetPropertyBlock(block, s.index); else s.r.SetPropertyBlock(block);
            }
            // le bourdonnement suit la lumière sans à-coups (un volume qui saute à chaque image, ça crépite)
            humLevel = Mathf.MoveTowards(humLevel, f, Time.deltaTime * 6f);
            if (hum) hum.volume = humVol * humLevel;
        }
    }
}
