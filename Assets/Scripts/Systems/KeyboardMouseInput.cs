using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// PC 键鼠输入实现（副路径，但必须保证「按 Play 即编译可跑」）。
    /// 映射：WASD/方向键移动；B 切换建造模式；1-9 选塔；左键放置(建造模式)/攻击(非建造)；E 采集。
    /// 指针世界点 = 主相机经屏幕点向 y=0 平面投影（无需地面碰撞体，纯数学求交）。
    /// </summary>
    public class KeyboardMouseInput : MonoBehaviour, IInputProvider
    {
        Vector2 _move;
        bool _buildToggle, _interact, _place, _attack;
        int? _towerSelect;
        Vector3 _pointer;

        public Vector2 MoveAxis => _move;
        public bool BuildTogglePressed => _buildToggle;
        public int? TowerSelectPressed => _towerSelect;
        public bool PlacePressed => _place;
        public bool InteractPressed => _interact;
        public bool AttackPressed => _attack;
        public Vector3 PointerWorld => _pointer;

        public void PollFrame()
        {
            _move = new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));

            _buildToggle = Input.GetKeyDown(KeyCode.B);

            _towerSelect = null;
            for (int i = 0; i < 9; i++)
            {
                if (Input.GetKeyDown((KeyCode)(KeyCode.Alpha1 + i)) ||
                    Input.GetKeyDown((KeyCode)(KeyCode.Keypad1 + i)))
                {
                    _towerSelect = i;
                    break;
                }
            }

            bool buildMode = GameManager.Instance != null && GameManager.Instance.isBuildMode;
            _place = buildMode && Input.GetMouseButtonDown(0);
            _attack = !buildMode && Input.GetMouseButtonDown(0);
            _interact = Input.GetKeyDown(KeyCode.E);

            _pointer = ProjectToGround(Input.mousePosition);
        }

        /// <summary>把屏幕点投影到世界 y=0 平面（相机射线与平面求交）。</summary>
        static Vector3 ProjectToGround(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return Vector3.zero;
            Ray ray = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (plane.Raycast(ray, out float dist)) return ray.GetPoint(dist);
            return Vector3.zero;
        }
    }
}
