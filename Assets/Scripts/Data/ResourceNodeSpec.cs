using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// 采集点规格（数据驱动）。
    /// 第 1 步只做视觉占位；第 3 步接入"走近 + 按 E → 资源+"逻辑。
    /// amount 是 [PLACEHOLDER]，待 P1 数值首轮 playtest 回填《数值平衡表》。
    /// </summary>
    [System.Serializable]
    public class ResourceNodeSpec
    {
        public ResourceType type;
        public Vector2 position;          // XZ 平面（与 LevelConfig.pathA 坐标体系一致）
        public int amount = 10;           // 一次性产出 [PLACEHOLDER · 待 P1 调参]
        public float gatherRadius = 1.5f; // 玩家距离 ≤ 此值才可采集
    }
}