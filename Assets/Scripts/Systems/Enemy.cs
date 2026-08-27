using UnityEngine;
using System.Collections.Generic;

namespace EmberWatch
{
    /// <summary>
    /// 敌人：沿路径路点移动，抵达终点（核心）对核心造成伤害后消失。
    /// 灰盒阶段用色块；attackTelegraph 为前摇（美术补丁 A4 预告窗口）。
    ///
    /// 本阶段新增（Phase 3 收尾）：
    ///  - G3 占位：接触攻击玩家（敌人走近玩家即按前摇→伤害结算），走位有代价，触发 D3 玩家阵亡失败态。
    ///    行为规格（射程/频率/是否只打玩家还是也打塔）依赖 design-strategist 的 S2-1，待回传后精修。
    ///  - G4 占位：局部避障绕开阻挡墙（BlockerRegistry）。这是"墙=阻挡"的临时方案，非 A*；
    ///    安全网：长时间无进展则强制突进，避免被墙永久卡死导致夜晚无法结束。真正寻路/A* 属 P2（S4-3）。
    /// </summary>
    public class Enemy : MonoBehaviour
    {
        public EnemyData data;
        List<Vector3> path;
        int idx;
        float currentHp;

        // --- G3 占位参数（待 S2-1 规格回填）---
        const float ContactRange = 1.8f;     // 接触判定半径
        const float WindupToDamage = 0f;     // 前摇后即时结算（占位：telegraph 即前摇）

        bool _winding;
        float _windT;

        // --- G4 占位参数 ---
        const float EnemyRadius = 0.6f;
        const float AvoidWeight = 1.6f;
        const float StuckTimeout = 5f;       // 无进展超过此秒数 → 忽略阻挡强制突进

        float _lastCoreDist = float.MaxValue;
        float _noProg;

        public void Setup(EnemyData d, List<Vector3> p)
        {
            data = d;
            path = p;
            idx = 0;
            currentHp = d.hp;
            _winding = false;
            _windT = 0f;
            _lastCoreDist = float.MaxValue;
            _noProg = 0f;
        }

        void Update()
        {
            if (path == null || path.Count == 0) return;

            Vector3 target = (idx < path.Count) ? path[idx] : GameManager.Instance.coreTransform.position;
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            float step = data.speed * Time.deltaTime;

            // --- G4 占位：局部避障（绕开阻挡墙）---
            bool ignoreBlock = _noProg > StuckTimeout;   // 安全网：卡太久就穿墙突进
            Vector3 avoid = ignoreBlock ? Vector3.zero : ComputeAvoidance(transform.position);
            Vector3 desired = dist > 0.0001f ? toTarget / dist : Vector3.zero;
            Vector3 steer = desired + avoid * AvoidWeight;
            if (steer.sqrMagnitude > 0.0001f) steer.Normalize();

            if (dist <= step)
            {
                transform.position = target;
                idx++;
                if (idx >= path.Count) { ReachCore(); return; }
            }
            else
            {
                transform.position += steer * step;
            }

            UpdateProgress();
            UpdatePlayerAttack();
        }

        Vector3 ComputeAvoidance(Vector3 pos)
        {
            Vector3 a = Vector3.zero;
            for (int i = 0; i < BlockerRegistry.blockers.Count; i++)
            {
                var b = BlockerRegistry.blockers[i];
                Vector3 away = pos - b.pos;
                away.y = 0f;
                float d = away.magnitude;
                float infl = b.radius + EnemyRadius + 0.5f;
                if (d < infl && d > 0.0001f)
                    a += (away / d) * ((infl - d) / infl);
            }
            return a;
        }

        // 无进展计时（防止被墙永久卡死 → 夜晚无法结束）
        void UpdateProgress()
        {
            float coreDist = Vector3.Distance(transform.position, GameManager.Instance.coreTransform.position);
            if (coreDist < _lastCoreDist - 0.05f) { _lastCoreDist = coreDist; _noProg = 0f; }
            else { _noProg += Time.deltaTime; }
            _lastCoreDist = coreDist;
        }

        // --- G3 占位：接触攻击玩家 ---
        void UpdatePlayerAttack()
        {
            var player = GameManager.Instance?.player;
            if (player == null) return;
            float d = Vector3.Distance(transform.position, player.transform.position);
            if (d <= ContactRange)
            {
                if (!_winding) { _winding = true; _windT = data.attackTelegraph; }
                _windT -= Time.deltaTime;
                if (_windT <= WindupToDamage)
                {
                    player.TakeDamage(data.damage);
                    _winding = false; // 下次接触重新前摇 → 形成攻击节奏
                }
            }
            else
            {
                _winding = false;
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
