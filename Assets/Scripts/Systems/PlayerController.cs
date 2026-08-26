using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// 玩家：WASD/虚拟摇杆移动 + 左键/点按近战范围攻击。HP 归零触发本夜失败（D3）。
    /// 输入全部来自 IInputProvider（PC 键鼠 / 移动端触控共用）；若输入层未接线则回退直读 Input，
    /// 保证「未接线也能跑」。G2 采集动词由 InteractPressed → GatherNearest 实现。
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public float moveSpeed = 5f;
        public int maxHP = 100;
        public float attackRange = 2f;
        public int meleeDamage = 20;
        public LayerMask enemyMask;

        public float gatherRange = 2.5f; // G2：玩家采集触及半径（与 ResourceNode.gatherRadius 取小）

        int hp;

        public void Init(LevelConfig c)
        {
            hp = c.playerMaxHP;
            maxHP = c.playerMaxHP;
        }

        void Start()
        {
            // 灰盒可见体：自身无渲染体时挂一个青色平躺网格（美术补丁 A2：玩家=青色）。
            if (GetComponent<MeshRenderer>() == null)
            {
                var mesh = new GameObject("PlayerMesh");
                mesh.transform.SetParent(transform, false);
                GreyboxSprite.Attach(mesh, new Color(0.20f, 0.85f, 0.95f), new Vector2(2f, 2f), 3);
            }
        }

        void Update()
        {
            var input = GameManager.Instance?.input;
            Vector3 move = Vector3.zero;
            bool attack = false, interact = false;

            if (input != null)
            {
                Vector2 m = input.MoveAxis;
                move = new Vector3(m.x, 0f, m.y);
                attack = input.AttackPressed;
                interact = input.InteractPressed;
            }
            else // 兜底：直读 Input，保证未接线也能跑
            {
                float x = Input.GetAxis("Horizontal");
                float z = Input.GetAxis("Vertical");
                move = new Vector3(x, 0f, z);
                attack = Input.GetMouseButtonDown(0) && !GameManager.Instance.isBuildMode;
                interact = Input.GetKeyDown(KeyCode.E);
            }

            if (move.sqrMagnitude > 0.0001f)
                transform.position += move.normalized * moveSpeed * Time.deltaTime;

            // 建造模式下左键用于放置，不触发近战（P0-1：避免输入冲突）
            if (attack && !GameManager.Instance.isBuildMode) Melee();
            if (interact) GatherNearest();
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

        // G2：采集最近的未枯竭资源点（按 E / 点采集按钮）。ResourceSystem.Add 已就绪。
        public void GatherNearest()
        {
            var nodes = FindObjectsByType<ResourceNode>();
            ResourceNode best = null;
            float bestD = float.MaxValue;
            foreach (var n in nodes)
            {
                if (n.depleted) continue;
                float d = Vector3.Distance(transform.position, n.transform.position);
                if (d <= n.gatherRadius && d < bestD) { bestD = d; best = n; }
            }
            if (best != null)
            {
                best.Gather();
                GameManager.Instance?.ui?.Refresh();
            }
        }

        public void TakeDamage(int dmg)
        {
            hp -= dmg;
            if (hp <= 0) GameManager.Instance.OnPlayerDeath();
        }
    }
}
