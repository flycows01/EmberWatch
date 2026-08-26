using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// 移动端触控输入实现（主路径，但本阶段以「可接入」为目标；
    /// 正式上线建议接 Unity OnScreenControl / 自绘虚拟摇杆 prefab，此处用屏幕分区启发式占位）。
    ///
    /// 映射：
    ///  - 左半屏拖拽 = 虚拟摇杆移动（带死区与限幅）；
    ///  - 右半屏点按 = 上下文动作（建造模式→放置，非建造→攻击）；
    ///  - 建造开关 / 选塔 / 采集由 UIManager 的触控按钮驱动（本类对应属性恒为 false）。
    ///
    /// 注意：本实现"可编译、可接入"，但并非最终手感方案——正式触控手感（摇杆死区曲线、
    /// 双摇杆、按钮皮肤）需配合 design-strategist 的输入规格与美术一同精修。
    /// </summary>
    public class TouchInput : MonoBehaviour, IInputProvider
    {
        Vector2 _move;
        bool _place, _attack;
        Vector3 _pointer;

        int _joyFinger = -1;        // 当前占用虚拟摇杆的手指 id（-1 = 空闲）
        Vector2 _joyStart;

        public Vector2 MoveAxis => _move;
        public bool BuildTogglePressed => false;          // 由 UI 按钮驱动
        public int? TowerSelectPressed => null;           // 由 UI 按钮驱动
        public bool PlacePressed => _place;
        public bool InteractPressed => false;             // 由 UI 采集按钮驱动
        public bool AttackPressed => _attack;
        public Vector3 PointerWorld => _pointer;

        public void PollFrame()
        {
            _move = Vector2.zero;
            _place = false;
            _attack = false;
            _pointer = Vector3.zero;

            int joyZoneW = Mathf.Max(1, Screen.width / 2);

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);

                if (t.phase == TouchPhase.Began)
                {
                    if (t.position.x < joyZoneW && _joyFinger < 0)
                    {
                        _joyFinger = t.fingerId;
                        _joyStart = t.position;
                    }
                }
                else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                {
                    if (t.fingerId == _joyFinger)
                    {
                        Vector2 delta = t.position - _joyStart;
                        if (delta.magnitude > 12f)
                        {
                            float mag = Mathf.Min(delta.magnitude / 80f, 1f);
                            _move = delta.normalized * mag;
                        }
                    }
                    else if (t.position.x >= joyZoneW)
                    {
                        _pointer = ProjectToGround(t.position);
                    }
                }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    if (t.fingerId == _joyFinger)
                    {
                        _joyFinger = -1;
                        _move = Vector2.zero;
                    }
                    else if (t.position.x >= joyZoneW)
                    {
                        _pointer = ProjectToGround(t.position);
                        if (GameManager.Instance != null && GameManager.Instance.isBuildMode) _place = true;
                        else _attack = true;
                    }
                }
            }
        }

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
