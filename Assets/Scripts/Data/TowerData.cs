using UnityEngine;
using System.Collections.Generic;

namespace EmberWatch
{
    // 建筑层级：夜间仅允许 Basic（修复/补最廉价阻挡·陷阱），Advanced（高级塔/对空）夜间禁建 —— 对应 D1 锁定规则
    public enum BuildTier { Basic, Advanced }

    [CreateAssetMenu(fileName = "TowerData", menuName = "EmberWatch/TowerData")]
    public class TowerData : ScriptableObject
    {
        public string towerName;
        public GameObject prefab;          // 灰盒阶段用方块占位
        public BuildTier tier = BuildTier.Basic;
        public List<ResourceAmount> cost = new List<ResourceAmount>();
        public int damage = 15;            // [PLACEHOLDER]
        public float range = 6f;           // m
        public float fireRate = 1f;        // 次/秒
        public bool targetsFlying = false; // 对空塔 = true（L4）

        [Header("占位机制（Phase 3 收尾 · 待 design 规格精修）")]
        public bool isBlocker;             // 是否阻挡（木桩墙）。G4 占位：注册到 BlockerRegistry 供 Enemy 绕行
        public float blockRadius = 0.9f;   // 阻挡半径（G4 占位）
        public bool isTrap;                // 是否陷阱（Spike Trap）。S2-4 占位：范围内 AoE 伤害
    }
}
