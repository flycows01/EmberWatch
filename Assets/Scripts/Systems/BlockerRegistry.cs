using System.Collections.Generic;
using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// 阻挡物注册表（G4 占位实现）。
    /// 墙体 / 阻挡型建筑放置时注册「位置 + 半径」，Enemy 的局部避障读取它来做绕行。
    ///
    /// 注：这是"墙=阻挡"的临时占位方案。真正的路径规划（A* / NavMesh）、墙 HP、敌-墙交互、
    /// 墙是否可被破坏等，均依赖 design-strategist 的 G4 规格（见回传阻塞项），届时由主理人协调替换。
    /// 灰盒阶段用静态列表即可，后续可改为 ScriptableObject / 事件驱动。
    /// </summary>
    public static class BlockerRegistry
    {
        public struct Blocker { public Vector3 pos; public float radius; }

        public static readonly List<Blocker> blockers = new List<Blocker>();

        public static void Add(Vector3 pos, float radius)
            => blockers.Add(new Blocker { pos = pos, radius = radius });

        public static void Clear() => blockers.Clear();

        /// <summary>
        /// 避障推力（G4 占位 · 可单测）。返回 pos 处被所有阻挡物推离的合力向量（已置 y=0）。
        /// 距离阻挡中心越近推力越大；超出 (radius+enemyRadius+margin) 不受影响（返回零向量）。
        /// 与 Enemy.ComputeAvoidance 同算法，抽出为静态方法以便 EditMode 单测（架构 §5 #10）。
        /// </summary>
        public static Vector3 PushAway(Vector3 pos, float enemyRadius = 0.6f, float margin = 0.5f)
        {
            Vector3 a = Vector3.zero;
            for (int i = 0; i < blockers.Count; i++)
            {
                var b = blockers[i];
                Vector3 away = pos - b.pos;
                away.y = 0f;
                float d = away.magnitude;
                float infl = b.radius + enemyRadius + margin;
                if (d < infl && d > 0.0001f)
                    a += (away / d) * ((infl - d) / infl);
            }
            return a;
        }
    }
}
