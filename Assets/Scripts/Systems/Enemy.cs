using UnityEngine;
using System.Collections.Generic;

namespace EmberWatch
{
    /// <summary>
    /// 敌人：沿路径路点移动，抵达终点（核心）对核心造成伤害后消失。
    /// 灰盒阶段用 Capsule/色块；attackTelegraph 为前摇（美术补丁 A4 预告窗口）。
    /// </summary>
    public class Enemy : MonoBehaviour
    {
        public EnemyData data;
        List<Vector3> path;
        int idx;
        float currentHp;

        public void Setup(EnemyData d, List<Vector3> p)
        {
            data = d;
            path = p;
            idx = 0;
            currentHp = d.hp;
        }

        void Update()
        {
            if (path == null || path.Count == 0) return;

            Vector3 target = (idx < path.Count) ? path[idx] : GameManager.Instance.coreTransform.position;
            Vector3 dir = target - transform.position;
            float step = data.speed * Time.deltaTime;

            if (dir.magnitude <= step)
            {
                transform.position = target;
                idx++;
                if (idx >= path.Count) ReachCore();
            }
            else
            {
                transform.position += dir.normalized * step;
            }
        }

        void ReachCore()
        {
            GameManager.Instance.DamageCore(data.damage);
            Destroy(gameObject);
        }

        public void TakeDamage(int dmg)
        {
            currentHp -= dmg;
            if (currentHp <= 0) Destroy(gameObject);
        }
    }
}
