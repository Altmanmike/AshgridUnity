using UnityEngine;

namespace Ashgrid
{
    /// <summary>Éteint les lumières des étages où le héros n'est pas : elles ne se voient pas et coûtent cher.</summary>
    public class FloorCulling : MonoBehaviour
    {
        public GameObject[] floors;
        public float[] heights;

        void Update()
        {
            var p = GameManager.Instance ? GameManager.Instance.Player : null;
            if (!p) return;
            for (int i = 0; i < floors.Length; i++)
            {
                bool on = Mathf.Abs(p.transform.position.y - heights[i]) < 5f;
                if (floors[i] && floors[i].activeSelf != on) floors[i].SetActive(on);
            }
        }
    }
}
