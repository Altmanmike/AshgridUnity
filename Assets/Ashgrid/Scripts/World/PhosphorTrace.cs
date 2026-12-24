using UnityEngine;

namespace Ashgrid
{
    /// <summary>Peinture phosphorescente : invisible sous la lampe, elle remonte quand le héros reste dans le noir.</summary>
    public class PhosphorTrace : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_UnlitColor");
        [ColorUsage(false, true)] public Color color = new(0.25f, 1.1f, 0.55f);
        public float distance = 9f, rise = 2.5f, fall = 0.3f;

        Renderer[] parts;
        MaterialPropertyBlock block;
        float glow = -1f;

        void Awake() { parts = GetComponentsInChildren<Renderer>(); block = new MaterialPropertyBlock(); Show(0f); }

        void Update()
        {
            var p = GameManager.Instance ? GameManager.Instance.Player : null;
            if (!p) return;
            var lamp = p.GetComponentInChildren<Flashlight>();
            bool dark = !lamp || !lamp.IsOn;
            bool near = (p.transform.position - transform.position).sqrMagnitude < distance * distance;
            float goal = dark && near ? 1f : 0f;
            if (!Mathf.Approximately(glow, goal)) Show(Mathf.MoveTowards(glow, goal, Time.deltaTime / (goal > glow ? rise : fall)));
        }

        void Show(float v)
        {
            glow = v;
            foreach (var r in parts)
            {
                r.enabled = v > 0.01f;
                block.SetColor(ColorId, color * v);
                r.SetPropertyBlock(block);
            }
        }
    }
}
