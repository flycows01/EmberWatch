using UnityEngine;
using UnityEngine.UI;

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

        public void Init(LevelConfig c)
        {
            if (phaseText == null) BuildHud();
            Refresh();
            RefreshBuildMenu(0, false); // 初始显示建造菜单提示
        }

        // 灰盒自举：若场景里没有挂 HUD Text，自动建一个 Canvas + 文本，方便确认阶段在跑
        void BuildHud()
        {
            var cv = new GameObject("HUD");
            var canvas = cv.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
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
        }

        public void FlashCannotAfford(string reason = null)
        {
            // 灰盒阶段：先以日志提示，后续接红字闪烁（美术补丁 A4 对比度要求）
            Debug.LogWarning("[EmberWatch] 无法建造" + (reason != null ? "：" + reason : "（资源不足 / 夜间禁建 / 专注值耗尽）"));
        }
    }
}
