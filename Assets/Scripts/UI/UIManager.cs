using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace EmberWatch
{
    /// <summary>
    /// HUD 骨架：阶段/计时、资源、核心HP、专注值。灰盒阶段用 UGUI Text 占位。
    /// 美术补丁 A4：高压粒子下对比度≥4.5:1，关键信息加描边。
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public Text phaseText;
        public Text timerText;
        public Text resourceText;
        public Text coreText;
        public Text staminaText;
        public Text buildText;     // P0-1：建造菜单状态

        // 触控友好快捷栏（环形/快捷栏占位）：每个可建造塔一个按钮，另加建造开关 + 采集按钮
        readonly List<Button> _buildButtons = new List<Button>();
        Button _buildToggleBtn;
        Button _gatherBtn;

        public void Init(LevelConfig c)
        {
            if (phaseText == null) BuildHud();
            Refresh();
            RefreshBuildMenu(0, false); // 初始显示建造菜单提示
            BuildQuickbar();           // 触控友好快捷栏 + 建造/采集按钮
        }

        // 灰盒自举：若场景里没有挂 HUD Text，自动建一个 Canvas + 文本，方便确认阶段在跑
        void BuildHud()
        {
            var cv = new GameObject("HUD");
            var canvas = cv.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // 置于灰盒 UGUI 层（GreyboxCanvas.sortingOrder=100）之上，保证 HUD 文字与建造快捷栏可见可点
            canvas.sortingOrder = 1000;
            cv.AddComponent<UnityEngine.UI.CanvasScaler>();
            phaseText = MakeText(cv.transform, "PhaseText", new Vector2(0.5f, 1f), 30);
            timerText = MakeText(cv.transform, "TimerText", new Vector2(0.5f, 0.94f), 22);
            coreText = MakeText(cv.transform, "CoreText", new Vector2(0.02f, 0.98f), 20);
            resourceText = MakeText(cv.transform, "ResourceText", new Vector2(0.02f, 0.92f), 18);
            staminaText = MakeText(cv.transform, "StaminaText", new Vector2(0.02f, 0.86f), 18);
            buildText = MakeText(cv.transform, "BuildText", new Vector2(0.5f, 0.02f), 18);
            buildText.alignment = TextAnchor.LowerCenter;
        }

        Text MakeText(Transform parent, string name, Vector2 anchor, int size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.color = Color.white;
            t.fontSize = size;
            t.alignment = TextAnchor.UpperCenter;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = Vector2.zero;
            return t;
        }

        public void ShowPhase(string s) { if (phaseText) phaseText.text = s; }

        public void UpdatePhase(GamePhase p, float t) { if (timerText) timerText.text = $"{t:0}s"; }

        public void UpdateCore(int hp, int max) { if (coreText) coreText.text = $"核心 {hp}/{max}"; }

        public void Refresh()
        {
            if (resourceText == null || GameManager.Instance?.resources == null) return;
            var r = GameManager.Instance.resources;
            resourceText.text =
                $"木{r.Get(ResourceType.Wood)} 石{r.Get(ResourceType.Stone)} " +
                $"纤{r.Get(ResourceType.Fiber)} 食{r.Get(ResourceType.Food)} 铁{r.Get(ResourceType.Scrap)}";
        }

        // P0-1：建造菜单状态（选塔 / 模式 / 夜间 D1 闸门剩余）
        public void RefreshBuildMenu(int index, bool mode)
        {
            if (buildText == null) return;
            var lv = GameManager.Instance?.level;
            var bs = GameManager.Instance?.buildSystem;
            if (lv == null || lv.buildableTowers == null) return;
            string s = mode ? "[建造模式 ON]" : "[建造 OFF · 按B切换]";
            s += "\n1-4选塔: ";
            for (int i = 0; i < lv.buildableTowers.Count; i++)
            {
                var t = lv.buildableTowers[i];
                string sel = (i == index) ? "[" + (i + 1) + "]" : "" + (i + 1);
                string tag = t.tier == BuildTier.Advanced ? "(夜禁)" : "";
                s += $"{sel}{t.towerName}{tag} ";
            }
            if (bs != null) s += $"\n夜间专注值:{bs.NightStaminaLeft}";
            buildText.text = s;

            // 快捷栏选中高亮（触控友好：选中的塔按钮高亮）
            for (int i = 0; i < _buildButtons.Count; i++)
            {
                var img = _buildButtons[i] != null ? _buildButtons[i].GetComponent<Image>() : null;
                if (img != null)
                    img.color = (i == index)
                        ? new Color(0.30f, 0.55f, 0.85f, 0.95f)
                        : new Color(0.15f, 0.18f, 0.25f, 0.85f);
            }
        }

        public void FlashCannotAfford(string reason = null)
        {
            // 灰盒阶段：先以日志提示，后续接红字闪烁（美术补丁 A4 对比度要求）
            Debug.LogWarning("[EmberWatch] 无法建造" + (reason != null ? "：" + reason : "（资源不足 / 夜间禁建 / 专注值耗尽）"));
        }

        // 触控友好快捷栏：底部一排塔按钮 + 右上「建造」开关 + 「采集」按钮。
        // PC 下这些按钮也可用鼠标点击，与键盘 B/数字键/E 互为冗余（满足"双端皆可"）。
        void BuildQuickbar()
        {
            if (_buildButtons.Count > 0) return; // 已建过则不重复
            var lv = GameManager.Instance?.level;
            if (lv == null || lv.buildableTowers == null || lv.buildableTowers.Count == 0) return;
            var parent = phaseText != null ? phaseText.transform.parent : null;
            if (parent == null) return;

            // 底部水平排布容器
            var qb = new GameObject("BuildQuickbar");
            qb.transform.SetParent(parent, false);
            var hl = qb.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childAlignment = TextAnchor.MiddleCenter;
            var rf = qb.GetComponent<RectTransform>();
            rf.anchorMin = new Vector2(0.5f, 0f); rf.anchorMax = new Vector2(0.5f, 0f);
            rf.pivot = new Vector2(0.5f, 0f);
            rf.anchoredPosition = new Vector2(0f, 95f);
            rf.sizeDelta = new Vector2(440f, 70f);

            for (int i = 0; i < lv.buildableTowers.Count; i++)
            {
                var t = lv.buildableTowers[i];
                var b = MakeButton(qb.transform, $"{i + 1}.{t.towerName}");
                int idx = i;
                b.onClick.AddListener(() =>
                {
                    var bc = GameManager.Instance?.buildController;
                    if (bc == null) return;
                    bc.SelectTower(idx);
                    if (!GameManager.Instance.isBuildMode) bc.ToggleBuildMode();
                });
                _buildButtons.Add(b);
            }

            // 建造开关（右上）
            _buildToggleBtn = MakeButton(parent, "建造(B)");
            var tb = _buildToggleBtn.GetComponent<RectTransform>();
            tb.anchorMin = tb.anchorMax = new Vector2(1f, 1f); tb.pivot = new Vector2(1f, 1f);
            tb.anchoredPosition = new Vector2(-120f, -28f); tb.sizeDelta = new Vector2(110f, 40f);
            _buildToggleBtn.onClick.AddListener(() => GameManager.Instance?.buildController?.ToggleBuildMode());

            // 采集（触屏友好，右上下方）
            _gatherBtn = MakeButton(parent, "采集(E)");
            var gb = _gatherBtn.GetComponent<RectTransform>();
            gb.anchorMin = gb.anchorMax = new Vector2(1f, 1f); gb.pivot = new Vector2(1f, 1f);
            gb.anchoredPosition = new Vector2(-10f, -28f); gb.sizeDelta = new Vector2(110f, 40f);
            _gatherBtn.onClick.AddListener(() => GameManager.Instance?.player?.GatherNearest());

            // 初始高亮当前选中塔（默认第 1 个）
            RefreshBuildMenu(0, GameManager.Instance != null && GameManager.Instance.isBuildMode);
        }

        Button MakeButton(Transform parent, string label)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<Button>();
            var img = go.AddComponent<Image>();
            img.color = new Color(0.15f, 0.18f, 0.25f, 0.85f);
            b.targetGraphic = img;
            var txt = new GameObject("Label");
            txt.transform.SetParent(go.transform, false);
            var t = txt.AddComponent<Text>();
            t.text = label;
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.color = Color.white;
            t.alignment = TextAnchor.MiddleCenter;
            t.fontSize = 16;
            t.raycastTarget = false; // 文本不拦截按钮点击
            var tr = txt.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.sizeDelta = Vector2.zero;
            var rb = go.GetComponent<RectTransform>();
            rb.sizeDelta = new Vector2(130f, 60f);
            return b;
        }
    }
}
