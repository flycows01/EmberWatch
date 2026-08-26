using UnityEngine;

namespace EmberWatch
{
    // 敌种数据（ScriptableObject），按关卡解锁。前摇 attackTelegraph 对应美术补丁 A4 的 0.5–0.8s 预告窗口。
    [CreateAssetMenu(fileName = "EnemyData", menuName = "EmberWatch/EnemyData")]
    public class EnemyData : ScriptableObject
    {
        public string enemyName;
        public GameObject prefab;          // 灰盒阶段用 Capsule/色块占位
        public int hp = 40;                // [PLACEHOLDER]
        public int damage = 8;             // [PLACEHOLDER]
        public float speed = 3f;           // m/s
        public bool isFlying = false;      // L4 蚀翼 = true
        public float attackTelegraph = 0.6f; // 前摇秒数（A4）
    }
}
