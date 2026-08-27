using UnityEngine;
using UnityEngine.UI;
using System.Collections;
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
        public Text warningText;   // 黄昏/威胁预警演出（布景图例 S2-5）
        public Text statusText;    // 实时状态行（场上敌人/波次/选中塔/模式）—— 验证"循环在跑"的数字证据
        public Text flashText;     // 缺资源 / 不可建造 红字闪烁（替代纯日志）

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

            // 黄昏/威胁预警（布景图例 S2-5）：核心循环四阶段之一的"黄昏·预警"演出锚点
            warningText = MakeText(cv.transform, "WarningText", new Vector2(0.5f, 0.80f), 24);
            warningText.alignment = TextAnchor.MiddleCenter;
            warningText.color = new Color(1f, 0.78f, 0.28f); // 暖橙警示（与营火橙区分：加描边语义靠文字前缀 ⚠）
            warningText.text = "";

            // 实时状态行：让"流程在跑"有数字证据（场上敌人数 / 波次进度 / 选中塔 / 建造模式）
            statusText = MakeText(cv.transform, "StatusText", new Vector2(0.5f, 0.88f), 16);
            statusText.alignment = TextAnchor.MiddleCenter;
            statusText.color = new Color(0.75f, 1f, 0.85f);

            // 缺资源 / 不可建造 红字闪烁（默认隐藏，触发时短暂出现）
            flashText = MakeText(cv.transform, "FlashText", new Vector2(0.5f, 0.45f), 28);
            flashText.alignment = TextAnchor.MiddleCenter;
            flashText.color = new Color(1f, 0.35f, 0.30f);
            flashText.text = "";
            flashText.gameObject.SetActive(false);
        }

        // 实时状态行（每帧刷新）：模式 / 选中塔 / 场上敌人 / 波次进度。这是"循环在跑"的最直接数字证据。
        void Update()
        {
            if (statusText == null || GameManager.Instance == null) return;
            var gm = GameManager.Instance;
            int enemies = gm.waveManager != null ? gm.waveManager.activeEnemies.Count : 0;
            int wavesDone = gm.waveManager != null ? gm.waveManager.WavesCleared : 0;
            int totalW = gm.waveManager != null ? gm.waveManager.TotalWaves : 0;
            string mode = gm.isBuildMode ? "[建造ON]" : "[OFF]";
            string sel = gm.buildController?.SelectedTower?.towerName ?? "-";
            statusText.text = $"{mode} 选:{sel} | 敌:{enemies} | 波:{wavesDone}/{totalW}";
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

        // 黄昏/威胁预警演出（布景图例 S2-5）：远烟/风信台词。空串 = 清除预警。
        public void ShowWarning(string s) { if (warningText) warningText.text = s ?? ""; }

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
            // 灰盒阶段：日志保留（调试用），同时用 HUD 红字闪烁给可见反馈
            Debug.LogWarning("[EmberWatch] 无法建造" + (reason != null ? "：" + reason : "（资源不足 / 夜间禁建 / 专注值耗尽）"));
            if (flashText == null) return;
            flashText.text = "✗ 无法建造" + (reason != null ? "：" + reason : "（资源不足 / 夜间禁建 / 专注值耗尽）");
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(FlashRoutine());
        }

        Coroutine _flashRoutine;
        IEnumerator FlashRoutine()
        {
            const float dur = 1.1f;
            float t = 0f;
            flashText.gameObject.SetActive(true);
            while (t < dur)
            {
                float k = t / dur;
                // 前 0.5 实红，后 0.6 淡出
                float a = k < 0.5f ? 1f : Mathf.Clamp01(1f - (k - 0.5f) / 0.5f);
                flashText.color = new Color(1f, 0.35f, 0.30f, a);
                t += Time.deltaTime;
                yield return null;
            }
            flashText.gameObject.SetActive(false);
            _flashRoutine = null;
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
