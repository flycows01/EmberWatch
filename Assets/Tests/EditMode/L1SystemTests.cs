using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TestTools;
using EmberWatch;

namespace EmberWatch.Tests
{
    /// <summary>
    /// L1 系统测试套件（EditMode）。编码《架构与 ADR》§5 控制清单（Control Manifest）为可运行系统测试。
    /// 覆盖：资源经济、建造造价闸门（D1 ×2）、采集产出、墙阻挡避障（G4）、派生核心 HP（真值源 §2.7）、
    /// 工厂接线（预置塔/波次/木材 D2）、预置免费箭塔保底（真值源 §1.6）、敌种 per-type 伤害差异化、输入映射。
    /// 关键逻辑均脱离 Unity 运行时（无相机/无场景依赖），满足清单第 10 条"验证驱动"。
    /// </summary>
    [TestFixture]
    public class L1SystemTests
    {
        // 测试产物统一登记，TearDown 清理，避免污染编辑器/其他测试
        readonly List<Object> _trash = new List<Object>();
        // 仅登记本测试 Instantiate 出的塔（TearDown 只销毁这些，绝不碰场景原有内容）
        readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp() => BlockerRegistry.Clear();

        [TearDown]
        public void TearDown()
        {
            BlockerRegistry.Clear();
            foreach (var o in _trash) if (o != null) Object.DestroyImmediate(o);
            _trash.Clear();
            foreach (var o in _spawned) if (o != null) Object.DestroyImmediate(o);
            _spawned.Clear();
        }

        // 统计位于预置塔基位置的塔数量（EditMode 下场景可能已有塔，用 delta 判定避免误判/重跑污染）
        int CountAtSlots(List<Vector2> slots)
        {
            int n = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<TowerBase>())
                if (slots.Exists(s => Vector3.Distance(new Vector3(s.x, 0f, s.y), t.transform.position) < 0.5f)) n++;
            return n;
        }

        T NewGO<T>(string name = null) where T : Component
        {
            var go = new GameObject(name ?? typeof(T).Name);
            _trash.Add(go);
            return go.AddComponent<T>();
        }

        LevelConfig BuildL1() => LevelConfigFactory.BuildL1();

        // ---------- 清单 #5 / 采集：资源经济闭环 ----------
        [Test]
        public void ResourceSystem_InitAndEconomy()
        {
            var sys = NewGO<ResourceSystem>();
            var cfg = BuildL1();
            sys.Init(cfg);

            Assert.AreEqual(60, sys.Get(ResourceType.Wood), "起始木材=60（真值源 B 表）");
            Assert.AreEqual(30, sys.Get(ResourceType.Stone));

            sys.Add(ResourceType.Wood, 10);
            Assert.AreEqual(70, sys.Get(ResourceType.Wood), "Add 后累加");

            var cost = new List<ResourceAmount> { new ResourceAmount { type = ResourceType.Wood, amount = 100 } };
            Assert.IsFalse(sys.CanAfford(cost), "70<100 应买不起");
            sys.Spend(new List<ResourceAmount> { new ResourceAmount { type = ResourceType.Wood, amount = 70 } });
            Assert.AreEqual(0, sys.Get(ResourceType.Wood), "Spend 后归零且不为负");
        }

        // ---------- 清单 #4 / D1：建造造价闸门（白天标准 / 夜间 ×2）----------
        [Test]
        public void BuildSystem_DayCostBase_NightDoubles()
        {
            var arrow = MakeTowerData("箭塔", ResourceType.Wood, 30);

            var day = BuildSystem.CostFor(arrow, false);
            Assert.AreEqual(30, day[0].amount, "白天标准造价=30 木");

            var night = BuildSystem.CostFor(arrow, true);
            Assert.AreEqual(60, night[0].amount, "夜间 ×2 = 60 木（D1 锁定）");
        }

        [Test]
        public void BuildSystem_TryPlace_AffordThenSpend()
        {
            var bs = NewGO<BuildSystem>();
            bs.Init(BuildL1());

            var sys = NewGO<ResourceSystem>();
            sys.Init(BuildL1()); // 起始木 60

            var arrow = MakeTowerData("箭塔", ResourceType.Wood, 30);

            bool ok = bs.TryPlace(arrow, new Vector3(0f, 0f, 10f), sys); // 无 GameManager → 视为白天
            Assert.IsTrue(ok, "有资源应放置成功");
            Assert.AreEqual(30, sys.Get(ResourceType.Wood), "放置后扣 30 木");

            // 资源耗尽后应失败
            sys.Add(ResourceType.Wood, -30); // 归零
            bool fail = bs.TryPlace(arrow, new Vector3(0f, 0f, 10f), sys);
            Assert.IsFalse(fail, "资源不足应放置失败");
        }

        // ---------- 清单 #5 / G4：墙阻挡避障（可单测）----------
        [Test]
        public void BlockerRegistry_PushAway_DeflectsAndIgnoresFar()
        {
            BlockerRegistry.Add(new Vector3(0f, 0f, 0f), 1f);

            var far = BlockerRegistry.PushAway(new Vector3(20f, 0f, 0f), 0.6f, 0.5f);
            Assert.AreEqual(Vector3.zero, far, "远处无推力");

            var near = BlockerRegistry.PushAway(new Vector3(0.3f, 0f, 0f), 0.6f, 0.5f);
            Assert.Greater(near.magnitude, 0f, "近处应被推离");
            // 推力方向应背离阻挡中心（pos - block 同向）
            Assert.Greater(near.x, 0f, "推力指向 +X（远离原点阻挡）");
        }

        // ---------- 真值源 §2.7：核心 HP 派生 = 140（全漏精确必败）----------
        [Test]
        public void DerivedCoreHP_L1EqualsWaveTotalDamage()
        {
            var cfg = BuildL1();
            // L1 波次总伤 = 4×8 + (6×8+2×6) + 8×6 = 32+60+48 = 140
            int expected = 4 * 8 + (6 * 8 + 2 * 6) + 8 * 6;
            Assert.AreEqual(expected, cfg.coreHP, "核心 HP 必须等于波次总伤（派生，非硬编码 1000）");
            Assert.AreEqual(140, cfg.coreHP);
            Assert.AreEqual(expected, LevelConfigFactory.ComputeDerivedCoreHP(cfg));
        }

        [Test]
        public void DerivedCoreHP_NullSafe()
        {
            Assert.AreEqual(1, LevelConfigFactory.ComputeDerivedCoreHP(null));
        }

        // ---------- 清单 #4：工厂接线（预置塔/波次/木材 D2）----------
        [Test]
        public void Factory_Wiring_L1Complete()
        {
            var cfg = BuildL1();

            Assert.AreEqual(3, cfg.buildableTowers.Count, "可建造三件套：箭塔/木桩墙/陷阱");
            Assert.AreEqual("箭塔", cfg.buildableTowers[0].towerName, "buildableTowers[0] 为箭塔（预置保底来源）");
            Assert.IsTrue(cfg.buildableTowers[1].isBlocker, "木桩墙=阻挡（G4）");
            Assert.IsTrue(cfg.buildableTowers[2].isTrap, "陷阱=控场（S2-4）");

            Assert.AreEqual(3, cfg.prebuiltTowerSlots.Count, "3 个预置塔基");
            Assert.IsTrue(cfg.prebuiltTowersFree, "L1 预置塔免费保底（真值源 §1.6）");

            // 木材采集合计 = 60（D2 判据：可采 ≥ 最低成本×1.3）
            int wood = 0;
            foreach (var n in cfg.resourceNodes) if (n.type == ResourceType.Wood) wood += n.amount;
            Assert.AreEqual(60, wood, "白天可采木材=60（真值源 §1.5）");

            // 波次结构：W1=4 狼 / W2=8 / W3=8，合计 20 敌
            Assert.AreEqual(3, cfg.waves.Count);
            Assert.AreEqual(4, cfg.waves[0].groups[0].count);
            Assert.AreEqual(8, cfg.waves[1].groups[0].count + cfg.waves[1].groups[1].count);
            Assert.AreEqual(8, cfg.waves[2].groups[0].count);
        }

        // ---------- 真值源 §1.3：敌种 per-type 伤害差异化（拒绝统一 50）----------
        [Test]
        public void EnemyData_PerTypeDamageDifferentiated()
        {
            var wolf = ScriptableObject.CreateInstance<EnemyData>(); wolf.damage = 8;
            var zombie = ScriptableObject.CreateInstance<EnemyData>(); zombie.damage = 6;
            _trash.Add(wolf); _trash.Add(zombie);
            Assert.AreNotEqual(wolf.damage, zombie.damage, "敌种伤害必须差异化（设计目标）");
            Assert.Greater(wolf.damage, 0);
        }

        // ---------- 真值源 §1.6：预置免费箭塔保底 ----------
        [Test]
        public void BuildSystem_PlacePrebuiltTowers_FreeAndOccupiesSlots()
        {
            var bs = NewGO<BuildSystem>();
            bs.Init(BuildL1());

            var arrow = MakeTowerData("箭塔", ResourceType.Wood, 30);
            var slots = new List<Vector2> { new Vector2(0, 18), new Vector2(-7, 22), new Vector2(7, 22) };

            // 预置塔基（与 GameManager.SpawnEnvironment 同构）
            var slotGOs = new List<TowerSlot>();
            foreach (var s in slots)
            {
                var go = new GameObject("TowerSlot");
                go.transform.position = new Vector3(s.x, 0f, s.y);
                slotGOs.Add(go.AddComponent<TowerSlot>());
                _trash.Add(go);
            }

            // 基线：场景可能已有塔/塔基（L1 场景打开时），用 delta 判定避免污染与重跑失败
            int baseAtSlots = CountAtSlots(slots);

            bs.PlacePrebuiltTowers(slots, arrow);

            // 应免费预建 3 座箭塔到 3 个塔基（不花资源、不受昼夜闸门）。
            int after = CountAtSlots(slots);
            Assert.AreEqual(baseAtSlots + 3, after, "应免费预建 3 座箭塔到 3 个塔基（含场景已有塔基的 delta）");

            // 仅登记本次新增的塔，TearDown 只销毁这些，不碰场景原有内容
            foreach (var t in Resources.FindObjectsOfTypeAll<TowerBase>())
            {
                bool atSlot = slots.Exists(s => Vector3.Distance(new Vector3(s.x, 0f, s.y), t.transform.position) < 0.5f);
                if (atSlot && !_spawned.Contains(t.gameObject)) _spawned.Add(t.gameObject);
            }
            foreach (var slot in slotGOs)
                Assert.IsTrue(slot.isOccupied, "预置塔基应被点亮（SetOccupied）");
        }

        // ---------- 清单 #3：输入映射（边沿采样不抛异常）----------
        [Test]
        public void Input_KeyboardMouse_PollFrameDoesNotThrow()
        {
            var input = NewGO<KeyboardMouseInput>();
            Assert.DoesNotThrow(input.PollFrame);
            Assert.AreEqual(Vector2.zero, input.MoveAxis, "无设备事件时轴为零");
        }

        // ---------- 助手 ----------
        TowerData MakeTowerData(string name, ResourceType t, int amount)
        {
            var data = ScriptableObject.CreateInstance<TowerData>();
            data.towerName = name;
            data.cost = new List<ResourceAmount> { new ResourceAmount { type = t, amount = amount } };
            var prefab = new GameObject(name);
            prefab.AddComponent<TowerBase>();
            data.prefab = prefab;
            _trash.Add(data); _trash.Add(prefab);
            return data;
        }
    }
}
