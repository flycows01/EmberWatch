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
    }
}
