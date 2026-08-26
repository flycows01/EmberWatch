using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// 采集点（场景物件）。第 1 步只做视觉占位 + 类型颜色编码；
    /// 第 3 步接入"走近 + 按 E → resources.Add → 自身标记 depleted"。
    /// 颜色编码参考《美术需求规格书》§5"功能用颜色编码"灰盒简化版——
    /// 现在就把习惯定下来，避免美术阶段返工。
    /// </summary>
    public class ResourceNode : MonoBehaviour
    {
        public ResourceType type;
        public int amount = 10;             // [PLACEHOLDER]
        public float gatherRadius = 1.5f;
        public bool depleted;

        /// <summary>资源类型 → 灰盒占位色（功能用颜色编码，规格书 §5）。</summary>
        public static Color ColorOf(ResourceType t)
        {
            switch (t)
            {
                case ResourceType.Wood:  return new Color(0.30f, 0.55f, 0.25f); // 绿 = 主建材
                case ResourceType.Stone: return new Color(0.55f, 0.55f, 0.60f); // 灰蓝 = 高级/修复
                case ResourceType.Fiber: return new Color(0.80f, 0.75f, 0.40f); // 浅黄 = 消耗品
                case ResourceType.Food:  return new Color(0.95f, 0.65f, 0.25f); // 橙 = 回血
                case ResourceType.Scrap: return new Color(0.60f, 0.30f, 0.30f); // 暗红 = 稀缺
                default: return Color.white;
            }
        }

        void Start()
        {
            if (GetComponent<MeshRenderer>() == null)
            {
                var mesh = new GameObject("NodeMesh");
                mesh.transform.SetParent(transform, false);
                // 略微抬高避免与地面共面 z-fighting（与 GreyboxSprite 既有场景物件一致）
                mesh.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                GreyboxSprite.Attach(mesh, ColorOf(type), new Vector2(1.4f, 1.4f), 5);
            }
        }

        // G2：玩家走到范围内按采集键/点按 → 资源+（ResourceSystem.Add 已就绪），并标记枯竭、隐藏占位体。
        public void Gather()
        {
            if (depleted) return;
            depleted = true;
            GameManager.Instance?.resources?.Add(type, amount);
            var mesh = transform.Find("NodeMesh");
            if (mesh != null) mesh.gameObject.SetActive(false);
        }
    }
}