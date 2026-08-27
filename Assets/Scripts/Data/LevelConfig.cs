using UnityEngine;
using System.Collections.Generic;

namespace EmberWatch
{
    // 每关 = 一个 LevelConfig ScriptableObject，设计文档参数直接映射为字段（数据驱动）。
    [CreateAssetMenu(fileName = "LevelConfig", menuName = "EmberWatch/LevelConfig")]
    public class LevelConfig : ScriptableObject
    {
        [Header("基础")]
        public string levelName;

        [Header("阶段时长（秒）")]
        public float dayDuration = 120f;     // 白天·探索采集 [PLACEHOLDER]
        public float duskDuration = 25f;     // 黄昏·预警布防
        public float nightDuration = 300f;   // 夜晚·御敌

        [Header("核心 / 玩家")]
        public int coreHP = 1000;            // 营地营火HP [PLACEHOLDER]
        public int playerMaxHP = 100;
        public float safeAnchorRadius = 8f;  // 营地安全锚点半径（几何锁定）

        [Header("起始资源（L1 基准，见数值平衡表 B）")]
        public int startWood = 60;
        public int startStone = 30;
        public int startFiber = 36;
        public int startFood = 24;
        public int startScrap = 12;

        [Header("路径（XZ 平面路点）")]
        public List<Vector2> pathA = new List<Vector2>(); // 必有一条
        public List<Vector2> pathB = new List<Vector2>(); // L2+ 多路径

        [Header("波次")]
        public List<Wave> waves = new List<Wave>();

        [Header("夜间建造规则（D1 锁定：资源加倍 + 专注值闸门）")]
        public bool nightBuildAllowed = true;
        public float nightBuildCostMultiplier = 2f;
        public int nightBuildStamina = 3;    // 每夜建造操作上限

        [Header("环境（L5 严寒）")]
        public bool hasCold = false;
        public float coldRadius = 8f;        // 同 safeAnchorRadius
        public float coldDPS = 5f;           // [PLACEHOLDER]

        [Header("场景物件（P0 第 1 步：仅视觉占位）")]
        public List<Vector2> prebuiltTowerSlots = new List<Vector2>();              // 预置塔基 XZ 位置
        public List<ResourceNodeSpec> resourceNodes = new List<ResourceNodeSpec>(); // 采集点

        [Header("预置塔（首关保底 · 真值源 §1.6）")]
        public bool prebuiltTowersFree = false;   // true=L1：开局免费预建箭塔（不花玩家木材）；L2+ 为玩家点亮（false）

        [Header("可建造塔（P0-1；白天/夜晚规则见 BuildSystem.CanBuild · D1）")]
        public List<TowerData> buildableTowers = new List<TowerData>();             // 建造菜单数据
    }
}
