using UnityEngine;
using System.Collections.Generic;

namespace EmberWatch
{
    /// <summary>
    /// 建造系统。实现 D1 锁定规则：白天标准造价自由建；夜里仅可修复/补 Basic（×2 花费 + 专注值闸门）。
    /// 灰盒阶段用占位 prefab；Inspector 把 groundMask 设为地面层。
    /// </summary>
    public class BuildSystem : MonoBehaviour
    {
        public LayerMask groundMask;
        public float gridSize = 1f;

        LevelConfig cfg;
        int nightStaminaLeft;

        public void Init(LevelConfig c)
        {
            cfg = c;
            nightStaminaLeft = c.nightBuildStamina;
        }

        public int NightStaminaLeft => nightStaminaLeft; // 供 UI 显示 D1 夜间闸门剩余次数

        bool IsNight() => GameManager.Instance != null && GameManager.Instance.phase == GamePhase.Night;

        // 夜里是否允许建造该塔（Advanced 禁建，专注值耗尽禁建）
        public bool CanBuild(TowerData t)
        {
            if (IsNight())
            {
                if (!cfg.nightBuildAllowed) return false;
                if (nightStaminaLeft <= 0) return false;
                if (t.tier == BuildTier.Advanced) return false; // 核心/高级塔夜间不可新建
            }
            return true;
        }

        // 当前造价（夜里 ×multiplier）
        public List<ResourceAmount> CurrentCost(TowerData t) => CostFor(t, IsNight(), cfg.nightBuildCostMultiplier);

        // 造价计算（可单测：不依赖 GameManager 实例）。夜里 ×multiplier（D1 夜间建造 ×2）。
        public static List<ResourceAmount> CostFor(TowerData t, bool isNight, float nightMultiplier = 2f)
        {
            var cost = new List<ResourceAmount>();
            float m = isNight ? nightMultiplier : 1f;
            foreach (var c in t.cost)
                cost.Add(new ResourceAmount { type = c.type, amount = Mathf.RoundToInt(c.amount * m) });
            return cost;
        }

        // 由 UI/输入调用。返回是否成功放置。
        public bool TryPlace(TowerData t, Vector3 worldPos, ResourceSystem res)
        {
            if (!CanBuild(t)) return false;
            var cost = CurrentCost(t);
            if (!res.CanAfford(cost)) { GameManager.Instance?.ui?.FlashCannotAfford(); return false; }

            res.Spend(cost);
            if (IsNight()) nightStaminaLeft--;

            Vector3 snapped = Snap(worldPos);
            var go = Instantiate(t.prefab, snapped, Quaternion.identity);
            go.SetActive(true); // 模板是 inactive（与 EnemyData 同理），否则塔不显示且不射击
            var tower = go.GetComponent<TowerBase>();
            if (tower != null) tower.data = t;

            GameManager.Instance?.ui?.Refresh();
            return true;
        }

        /// <summary>
        /// 预置塔（首关保底 · 真值源 §1.6）：免费在塔基上预建箭塔，不花玩家木材、不受昼夜/专注值闸门约束。
        /// 仅在 LevelConfig.prebuiltTowersFree=true 时由 GameManager.StartLevel 调用（L1 专用；L2+ 为玩家点亮，不免费）。
        /// 放置成功后点亮对应 TowerSlot，墙类不做阻挡注册（预置塔为箭塔）。
        /// </summary>
        public void PlacePrebuiltTowers(List<Vector2> slots, TowerData tower)
        {
            if (tower == null || slots == null) return;
            foreach (var s in slots)
            {
                Vector3 pos = new Vector3(s.x, 0f, s.y);
                var go = Instantiate(tower.prefab, pos, Quaternion.identity);
                go.SetActive(true); // 模板是 inactive，必须激活否则不显示且不射击
                var tb = go.GetComponent<TowerBase>();
                if (tb != null) tb.data = tower;

                var slot = NearestSlot(pos, 2f);
                if (slot != null) slot.SetOccupied(tower);
            }
            GameManager.Instance?.ui?.Refresh();
        }

        static TowerSlot NearestSlot(Vector3 world, float radius)
        {
            TowerSlot best = null;
            float bestD = radius * radius;
            foreach (var s in FindObjectsByType<TowerSlot>())
            {
                Vector3 d = s.transform.position - world;
                d.y = 0f;
                float dd = d.sqrMagnitude;
                if (dd <= bestD) { bestD = dd; best = s; }
            }
            return best;
        }

        Vector3 Snap(Vector3 p)
        {
            return new Vector3(
                Mathf.Round(p.x / gridSize) * gridSize,
                0f,
                Mathf.Round(p.z / gridSize) * gridSize);
        }
    }
}
