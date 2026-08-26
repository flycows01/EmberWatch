using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// 玩家：WASD 移动 + 左键近战范围攻击。HP 归零触发本夜失败（D3）。
    /// 严寒(L5)掉血逻辑预留钩子，由 EnvironmentSystem 接入（本脚手架未含）。
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public float moveSpeed = 5f;
        public int maxHP = 100;
        public float attackRange = 2f;
        public int meleeDamage = 20;
        public LayerMask enemyMask;

        int hp;

        public void Init(LevelConfig c)
        {
            hp = c.playerMaxHP;
            maxHP = c.playerMaxHP;
        }

        void Start()
        {
            // 灰盒可见体：自身无渲染体时，挂一个青色平躺网格（美术补丁 A2：玩家=青色）。
            // 挂在子物体上，保持父级 transform 只受移动逻辑控制（GreyboxSprite 不会覆盖）。
            // 使用 3D MeshRenderer + URP Unlit 材质，要求工程已切到 3D Universal Renderer
            // （菜单 Tools/EmberWatch/Switch to 3D URP Renderer 一次性切换）。
            if (GetComponent<MeshRenderer>() == null)
            {
                var mesh = new GameObject("PlayerMesh");
                mesh.transform.SetParent(transform, false);
                GreyboxSprite.Attach(mesh, new Color(0.20f, 0.85f, 0.95f), new Vector2(2f, 2f), 3);
            }
        }

        void Update()
        {
            float x = Input.GetAxis("Horizontal");
            float z = Input.GetAxis("Vertical");
            Vector3 move = new Vector3(x, 0f, z);
            if (move.sqrMagnitude > 0.001f)
                transform.position += move.normalized * moveSpeed * Time.deltaTime;

            // 建造模式下左键用于放置，不触发近战（P0-1：避免输入冲突）
            if (Input.GetMouseButtonDown(0) && !GameManager.Instance.isBuildMode) Melee();
        }

        void Melee()
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, attackRange, enemyMask);
            foreach (var h in hits)
            {
                var e = h.GetComponent<Enemy>();
                if (e != null) e.TakeDamage(meleeDamage);
            }
        }

        public void TakeDamage(int dmg)
        {
            hp -= dmg;
            if (hp <= 0) GameManager.Instance.OnPlayerDeath();
        }
    }
}
