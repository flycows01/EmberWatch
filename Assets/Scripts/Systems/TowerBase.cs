using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// 塔基类：锁定射程内最近敌人开火。对非飞行敌忽略（除非 targetsFlying）。
    /// 灰盒阶段直接对敌人调用 TakeDamage；后续可替换为弹道/特效。
    /// </summary>
    public class TowerBase : MonoBehaviour
    {
        public TowerData data;
        float cd;

        void Update()
        {
            if (data == null) return;
            cd -= Time.deltaTime;
            if (cd > 0f) return;

            if (data.isTrap)
            {
                // 占位：陷阱 = 范围内 AoE 伤害（机制 S2-4 待 design 规格回填：减速/定身/触发方式/时长）。
                bool hit = false;
                foreach (var e in GameManager.Instance.waveManager.activeEnemies)
                {
                    if (e == null || e.dead) continue;
                    if (!data.targetsFlying && e.data.isFlying) continue;
                    if (Vector3.Distance(transform.position, e.transform.position) <= data.range)
                    {
                        e.TakeDamage(data.damage);
                        hit = true;
                    }
                }
                if (hit) cd = 1f / data.fireRate;
            }
            else
            {
                var target = FindTarget();
                if (target != null)
                {
                    Fire(target);
                    cd = 1f / data.fireRate;
                }
            }
        }

        Enemy FindTarget()
        {
            Enemy best = null;
            float bestDist = data.range;
            foreach (var e in GameManager.Instance.waveManager.activeEnemies)
            {
                if (e == null || e.dead) continue;
                if (!data.targetsFlying && e.data.isFlying) continue;
                float d = Vector3.Distance(transform.position, e.transform.position);
                if (d <= bestDist) { bestDist = d; best = e; }
            }
            return best;
        }

        void Fire(Enemy t) => t.TakeDamage(data.damage);
    }
}
