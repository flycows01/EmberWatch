using UnityEngine;
using System.Collections.Generic;

namespace EmberWatch
{
    // 单笔资源花费
    [System.Serializable]
    public class ResourceAmount
    {
        public ResourceType type;
        public int amount;
    }

    /// <summary>
    /// 资源库存系统。对应《系统设计补充GDD》§3 经济模型。
    /// </summary>
    public class ResourceSystem : MonoBehaviour
    {
        // 运行时库存（由 Init 从 LevelConfig 重建）。Dictionary 不是 Unity 可序列化类型，
        // 标 NonSerialized 显式声明"不序列化"，消除 UAC1009 警告；字段初始化器保证永远非空。
        [System.NonSerialized]
        public Dictionary<ResourceType, int> inventory = new Dictionary<ResourceType, int>();

        public void Init(LevelConfig cfg)
        {
            inventory.Clear();
            foreach (ResourceType t in System.Enum.GetValues(typeof(ResourceType)))
                inventory[t] = 0;

            Add(ResourceType.Wood, cfg.startWood);
            Add(ResourceType.Stone, cfg.startStone);
            Add(ResourceType.Fiber, cfg.startFiber);
            Add(ResourceType.Food, cfg.startFood);
            Add(ResourceType.Scrap, cfg.startScrap);
        }

        public void Add(ResourceType t, int amt)
        {
            if (!inventory.ContainsKey(t)) inventory[t] = 0;
            inventory[t] = Mathf.Max(0, inventory[t] + amt);
        }

        public int Get(ResourceType t) => inventory.ContainsKey(t) ? inventory[t] : 0;

        public bool CanAfford(List<ResourceAmount> cost)
        {
            foreach (var c in cost) if (Get(c.type) < c.amount) return false;
            return true;
        }

        public void Spend(List<ResourceAmount> cost)
        {
            foreach (var c in cost) Add(c.type, -c.amount);
        }
    }
}
