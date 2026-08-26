using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// 输入抽象层（ADR-001）。解耦「玩法逻辑」与「输入设备」，
    /// 使 PC 键鼠与移动端触控共用同一套玩法代码（移动端优先、PC 为副路径）。
    ///
    /// 使用约定：
    ///  - 每帧由 GameManager 在 Update 顶部调用 <see cref="PollFrame"/> 快照边沿事件；
    ///  - 各消费者（PlayerController / BuildController）在同帧读取快照属性，避免多消费者重复消费；
    ///  - 所有"按下"类属性均为边沿触发（仅按下那一帧为 true）。
    /// </summary>
    public interface IInputProvider
    {
        /// <summary>本帧移动轴（x = 世界 X，y = 世界 Z），未归一化；玩法侧按需 normalize。</summary>
        Vector2 MoveAxis { get; }

        /// <summary>建造模式切换（边沿触发）。</summary>
        bool BuildTogglePressed { get; }

        /// <summary>选塔（边沿触发），返回 0 基塔索引；无选择返回 null。</summary>
        int? TowerSelectPressed { get; }

        /// <summary>放置确认（边沿触发，建造模式下）。</summary>
        bool PlacePressed { get; }

        /// <summary>交互 / 采集（边沿触发）。</summary>
        bool InteractPressed { get; }

        /// <summary>近战攻击（边沿触发，非建造模式下）。</summary>
        bool AttackPressed { get; }

        /// <summary>指针在世界地面 (y=0) 的投影点，用于放置 / 选点。</summary>
        Vector3 PointerWorld { get; }

        /// <summary>每帧开始时调用一次，快照边沿事件；之后的读取都基于该快照。</summary>
        void PollFrame();
    }
}
