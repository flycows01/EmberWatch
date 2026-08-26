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

        bool IsNight() => GameManager.Instance.phase == GamePhase.Night;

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
        public List<ResourceAmount> CurrentCost(TowerData t)
        {
            var cost = new List<ResourceAmount>();
            float m = IsNight() ? cfg.nightBuildCostMultiplier : 1f;
            foreach (var c in t.cost)
                cost.Add(new ResourceAmount { type = c.type, amount = Mathf.RoundToInt(c.amount * m) });
            return cost;
        }

        // 由 UI/输入调用。返回是否成功放置。
        public bool TryPlace(TowerData t, Vector3 worldPos, ResourceSystem res)
        {
            if (!CanBuild(t)) return false;
            var cost = CurrentCost(t);
            if (!res.CanAfford(cost)) { GameManager.Instance.ui.FlashCannotAfford(); return false; }

            res.Spend(cost);
            if (IsNight()) nightStaminaLeft--;

            Vector3 snapped = Snap(worldPos);
            var go = Instantiate(t.prefab, snapped, Quaternion.identity);
            go.SetActive(true); // 模板是 inactive（与 EnemyData 同理），否则塔不显示且不射击
            var tower = go.GetComponent<TowerBase>();
            if (tower != null) tower.data = t;

            GameManager.Instance.ui.Refresh();
            return true;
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
