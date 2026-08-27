using UnityEngine;
using System.Collections.Generic;

namespace EmberWatch
{
    /// <summary>
    /// L1 河畔营地 示例配置工厂。
    /// 当 GameManager.level 为空时自动调用，使工程「开箱即跑」（灰盒占位）。
    /// 正式开发请改为在编辑器创建 LevelConfig 资产并填入《数值平衡表》实测值。
    /// 路径/波次数值对应《系统设计补充GDD》与《数值平衡表》L1 基准。
    /// </summary>
    public static class LevelConfigFactory
    {
        public static LevelConfig BuildL1()
        {
            var cfg = ScriptableObject.CreateInstance<LevelConfig>();
            cfg.levelName = "L1 河畔营地（示例）";
            cfg.dayDuration = 12f;      // 灰盒快进：正式 180s（见《数值平衡表》）
            cfg.duskDuration = 10f;     // 灰盒快进：正式 25s
            cfg.nightDuration = 60f;    // 灰盒快进：正式 240s；此处缩短以便快速验证夜晚波次
            cfg.coreHP = 1000;
            cfg.playerMaxHP = 100;
            cfg.safeAnchorRadius = 8f;
            cfg.startWood = 60; cfg.startStone = 30; cfg.startFiber = 36; cfg.startFood = 24; cfg.startScrap = 12;
            cfg.nightBuildAllowed = true; cfg.nightBuildCostMultiplier = 2f; cfg.nightBuildStamina = 3;
            cfg.hasCold = false;

            // P0 第 1 步：场景物件（仅视觉占位，不接交互；第 2/3 步接入建造/采集）
            // 3 个预置塔基（核心 8m 半径外）：主路拦截 + 双侧侧翼 → 交叉火力覆盖兽道入口
            cfg.prebuiltTowerSlots = new List<Vector2>
            {
                new Vector2( 0, 18),  // 主路拦截（距核心 18m）
                new Vector2(-7, 22),  // 西侧侧翼
                new Vector2( 7, 22),  // 东侧侧翼
            };
            // 6 个采集点：白天探索目标；废铁稀缺放在路径北侧难达点 → 逼出"废铁强制取舍"（D2）
            cfg.resourceNodes = new List<ResourceNodeSpec>
            {
                new ResourceNodeSpec { type = ResourceType.Wood,  position = new Vector2(-12, 14), amount = 20 },
                new ResourceNodeSpec { type = ResourceType.Wood,  position = new Vector2(-18,  8), amount = 20 },
                new ResourceNodeSpec { type = ResourceType.Stone, position = new Vector2( 10, 12), amount = 15 },
                new ResourceNodeSpec { type = ResourceType.Fiber, position = new Vector2(  8, 24), amount = 12 },
                new ResourceNodeSpec { type = ResourceType.Food,  position = new Vector2( 12, 22), amount =  8 },
                new ResourceNodeSpec { type = ResourceType.Scrap, position = new Vector2( -6, 32), amount =  4 },
            };

            // 路径 A：兽道从西北切入（设计意图 L1），折线让塔基侧翼形成交叉火力，
            // 同时为后续 A* 替换留好 funnel 雏形
            cfg.pathA = new List<Vector2>
            {
                new Vector2(-12, 42), new Vector2(-6, 32), new Vector2(0, 22), new Vector2(0, 12), new Vector2(0, 2)
            };
            cfg.pathB = new List<Vector2>();

            var wolf = MakeEnemy("野狼", 40, 8, 3f, false, Color.gray);
            var zombie = MakeEnemy("腐尸", 60, 6, 2f, false, new Color(0.5f, 0.9f, 0.4f));

            var w1 = new Wave { groups = new List<SpawnGroup> { Grp(wolf, 4, 0.8f) }, delayAfter = 20f, pathIndex = 0 };
            var w2 = new Wave { groups = new List<SpawnGroup> { Grp(wolf, 6, 0.7f), Grp(zombie, 2, 1.0f) }, delayAfter = 20f, pathIndex = 0 };
            var w3 = new Wave { groups = new List<SpawnGroup> { Grp(zombie, 8, 0.6f) }, delayAfter = 0f, pathIndex = 0 };
            cfg.waves = new List<Wave> { w1, w2, w3 };

            // P0-1：可建造三件套（箭塔 / 木桩墙 / 陷阱）。数值为 [PLACEHOLDER]，待 P1 playtest 回填《数值平衡表 C》。
            // 三件均 Basic 档 → 白天自由建、夜里也可补建（受 D1 ×2 + 专注值闸门约束）。
            cfg.buildableTowers = new List<TowerData>
            {
                MakeTower("箭塔", BuildTier.Basic, RA(ResourceType.Wood, 30),
                    dmg: 15, range: 8f, fireRate: 1f, targetsFlying: false,
                    col: new Color(0.30f, 0.70f, 0.95f)),
                MakeTower("木桩墙", BuildTier.Basic, RA(ResourceType.Wood, 10),
                    dmg: 0, range: 0f, fireRate: 0f, targetsFlying: false,
                    col: new Color(0.45f, 0.32f, 0.20f),
                    isBlocker: true, blockRadius: 0.9f),
                MakeTower("陷阱", BuildTier.Basic, RA(ResourceType.Fiber, 12),
                    dmg: 10, range: 2.5f, fireRate: 0.5f, targetsFlying: false,
                    col: new Color(0.80f, 0.30f, 0.30f),
                    isTrap: true),
            };

            return cfg;
        }

        static EnemyData MakeEnemy(string name, int hp, int dmg, float spd, bool flying, Color col)
        {
            var data = ScriptableObject.CreateInstance<EnemyData>();
            data.enemyName = name;
            data.hp = hp; data.damage = dmg; data.speed = spd; data.isFlying = flying; data.attackTelegraph = 0.6f;
            var go = new GameObject(name);
            // 灰盒可见体：平躺精灵（2D 渲染器原生对象，必定绘制，不依赖光照）。
            // 精灵挂在子物体，因 WaveManager 用 Quaternion.identity 实例化，会覆盖根旋转，
            // 子物体的局部 -90° 旋转才能保留，保证精灵始终平躺朝相机。
            var mesh = new GameObject("EnemyMesh");
            mesh.transform.SetParent(go.transform, false);
            // 局部抬高，避免与平躺地面共面 z-fighting（移除 IMGUI 兜底后仍能干净显示）
            mesh.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            GreyboxSprite.Attach(mesh, col, new Vector2(1.5f, 1.5f), 4);
            // 原 Capsule 自带碰撞体；换精灵后需显式补回球形碰撞体，
            // 否则玩家近战 Physics.OverlapSphere 无法命中敌人。
            go.AddComponent<SphereCollider>().radius = 1f;
            go.AddComponent<Enemy>();
            go.SetActive(false); // 作为模板，Instantiate 时克隆为激活体
            data.prefab = go;
            return data;
        }

        // P0-1：塔数据工厂（同 MakeEnemy 程序化模板，避免手动创建资产）
        static TowerData MakeTower(string name, BuildTier tier, List<ResourceAmount> cost,
            int dmg, float range, float fireRate, bool targetsFlying, Color col,
            bool isBlocker = false, float blockRadius = 0.9f, bool isTrap = false)
        {
            var data = ScriptableObject.CreateInstance<TowerData>();
            data.towerName = name;
            data.tier = tier;
            data.cost = cost;
            data.damage = dmg;          // [PLACEHOLDER · 待 P1 数值 playtest 回填《数值平衡表》C]
            data.range = range;         // [PLACEHOLDER]
            data.fireRate = fireRate;   // [PLACEHOLDER]
            data.targetsFlying = targetsFlying;
            data.isBlocker = isBlocker; // G4 占位：木桩墙=阻挡
            data.blockRadius = blockRadius;
            data.isTrap = isTrap;       // S2-4 占位：陷阱=范围伤害
            var go = new GameObject(name);
            var mesh = new GameObject("TowerMesh");
            mesh.transform.SetParent(go.transform, false);
            mesh.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            GreyboxSprite.Attach(mesh, col, new Vector2(1.6f, 1.6f), 5);
            go.AddComponent<TowerBase>();
            go.SetActive(false); // 模板（同 EnemyData，实例化时需 SetActive(true)）
            data.prefab = go;
            return data;
        }

        // 单资源花费助手（灰盒阶段每塔用单一主材）
        static List<ResourceAmount> RA(ResourceType t, int a)
            => new List<ResourceAmount> { new ResourceAmount { type = t, amount = a } };

        static SpawnGroup Grp(EnemyData e, int count, float spacing)
        {
            return new SpawnGroup { enemy = e, count = count, spacing = spacing };
        }
    }
}
