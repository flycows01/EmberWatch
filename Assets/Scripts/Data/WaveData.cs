using System.Collections.Generic;

namespace EmberWatch
{
    // 一波内的某敌种生成组
    [System.Serializable]
    public class SpawnGroup
    {
        public EnemyData enemy;
        public int count = 4;
        public float spacing = 0.8f; // 同组内每只间隔（秒）
    }

    // 一波：多个生成组 + 波后延时 + 来袭路径索引（0=pathA, 1=pathB）
    [System.Serializable]
    public class Wave
    {
        public List<SpawnGroup> groups = new List<SpawnGroup>();
        public float delayAfter = 45f; // 本波结束后到下一波的延时
        public int pathIndex = 0;
    }
}
