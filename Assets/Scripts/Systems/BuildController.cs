using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// 建造控制器（修复 B1 / 闭合 G1）。串起「模式切换 → 选塔 → 放置 → BuildSystem.TryPlace → 塔基吸附」。
    /// 输入完全来自 <see cref="IInputProvider"/>（PC 键鼠 / 移动端触控共用），自身不含任何设备判断。
    ///
    /// 放置策略：优先吸附到指针附近最近的「空闲 TowerSlot」；若附近无可用塔基，则退化为网格自由放置
    /// （BuildSystem.TryPlace 内部做 grid snap）。放置成功后保持建造模式，便于连续建造。
    /// </summary>
    public class BuildController : MonoBehaviour
    {
        [Header("吸附")] public float slotSnapRadius = 3f;   // 指针距塔基多近算"吸附"

        int _selected;

        GameManager GM => GameManager.Instance;

        /// <summary>当前选中塔的 0 基索引（供 HUD / 建造预览读取）。</summary>
        public int SelectedIndex => _selected;

        /// <summary>当前选中塔数据（供建造预览计算造价/射程）。</summary>
        public TowerData SelectedTower
            => (GM?.level?.buildableTowers != null && _selected >= 0 && _selected < GM.level.buildableTowers.Count)
                ? GM.level.buildableTowers[_selected] : null;

        /// <summary>由 UI / 输入选塔（0 基索引）。</summary>
        public void SelectTower(int index)
        {
            var lv = GM?.level;
            if (lv == null || lv.buildableTowers == null || lv.buildableTowers.Count == 0) return;
            _selected = Mathf.Clamp(index, 0, lv.buildableTowers.Count - 1);
            GM.ui?.RefreshBuildMenu(_selected, GM.isBuildMode);
        }

        /// <summary>切换建造模式（PC: B 键；移动端: 建造按钮）。</summary>
        public void ToggleBuildMode()
        {
            if (GM == null) return;
            GM.isBuildMode = !GM.isBuildMode;
            GM.ui?.RefreshBuildMenu(_selected, GM.isBuildMode);
        }

        void Update()
        {
            var input = GM?.input;
            if (input == null) return;

            if (input.BuildTogglePressed) ToggleBuildMode();

            if (GM.isBuildMode)
            {
                var sel = input.TowerSelectPressed;
                if (sel.HasValue) SelectTower(sel.Value);

                if (input.PlacePressed) TryPlaceAt(input.PointerWorld);
            }
        }

        void TryPlaceAt(Vector3 world)
        {
            var lv = GM?.level;
            if (lv == null || lv.buildableTowers == null || lv.buildableTowers.Count == 0) return;
            if (_selected < 0 || _selected >= lv.buildableTowers.Count) _selected = 0;

            var t = lv.buildableTowers[_selected];

            // 优先吸附到最近的空闲塔基；否则网格自由放置
            TowerSlot slot = NearestFreeSlot(world, slotSnapRadius);
            Vector3 placePos = slot != null ? slot.transform.position : world;

            bool ok = GM.buildSystem.TryPlace(t, placePos, GM.resources);
            if (!ok) return;

            if (slot != null) slot.SetOccupied(t);
            if (t.isBlocker) BlockerRegistry.Add(placePos, t.blockRadius);

            GM.ui?.RefreshBuildMenu(_selected, GM.isBuildMode);
        }

        public static TowerSlot NearestFreeSlot(Vector3 world, float radius)
        {
            TowerSlot best = null;
            float bestD = radius * radius;
            foreach (var s in FindObjectsByType<TowerSlot>())
            {
                if (s.isOccupied) continue;
                Vector3 d = s.transform.position - world;
                d.y = 0f;
                float dd = d.sqrMagnitude;
                if (dd <= bestD) { bestD = dd; best = s; }
            }
            return best;
        }
    }
}
