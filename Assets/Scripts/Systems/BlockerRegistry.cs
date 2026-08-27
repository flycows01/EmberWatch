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
    }
}
