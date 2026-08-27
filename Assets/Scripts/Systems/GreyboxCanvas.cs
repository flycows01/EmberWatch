using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EmberWatch
{
    /// <summary>
    /// UGUI 灰盒渲染器（必定可见，绕开 URP 渲染器差异）：把世界对象投影到屏幕画色块 + 文字标签。
    /// 基础覆盖：地面/路径/营火/玩家/敌人。
    /// 新增（让灰盒「可验证」）：
    ///  - 塔 / 采集点 / 塔基：此前只有 3D MeshRenderer 在画，在 Renderer2D 下会被整段跳过导致不可见；
    ///    现统一走屏幕空间渲染 + 文字标签，无论 2D/3D 渲染器都能看清「谁是谁」。
    ///  - 建造预览幽灵（绿=可建 / 红=不可建）+ 射程圈：让「操作有没有反应」一目了然。
    /// 全程不依赖任何美术图。
    /// </summary>
    public class GreyboxCanvas : MonoBehaviour
    {
        [Header("灰盒对象（由 GameManager 自动注入）")]
        public Transform ground;
        public Transform path;
        public Transform campfire;
        public Transform player;

        [Header("颜色")]
        public Color groundColor   = new Color(0.22f, 0.32f, 0.18f);
        public Color pathColor     = new Color(0.55f, 0.45f, 0.25f);
        public Color campfireColor = new Color(1f, 0.55f, 0.12f);
        public Color playerColor   = new Color(0.20f, 0.85f, 0.95f);
        public Color wolfColor     = new Color(0.80f, 0.80f, 0.80f);
        public Color zombieColor   = new Color(0.50f, 0.90f, 0.40f);

        static Sprite _whiteSprite;
        static Sprite WhiteSprite
        {
            get
            {
                if (_whiteSprite != null) return _whiteSprite;
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
                {
                    name = "GreyboxWhiteTex",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Point,
                };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 100f);
                _whiteSprite.name = "GreyboxWhiteSprite";
                _whiteSprite.hideFlags = HideFlags.HideAndDontSave;
                return _whiteSprite;
            }
        }

        // 射程圈用的程序化圆贴图（软边）
        static Sprite _circleSprite;
        static Sprite CircleSprite
        {
            get
            {
                if (_circleSprite != null) return _circleSprite;
                int s = 64;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
                {
                    name = "GreyboxCircleTex",
                    hideFlags = HideFlags.HideAndDontSave,
                };
                Color[] px = new Color[s * s];
                float r = (s - 1) * 0.5f;
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = x - r, dy = y - r;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(r - d + 1f); // 内部≈1，边缘淡出
                        px[y * s + x] = new Color(1f, 1f, 1f, a);
                    }
                tex.SetPixels(px);
                tex.Apply();
                _circleSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
                _circleSprite.name = "GreyboxCircleSprite";
                _circleSprite.hideFlags = HideFlags.HideAndDontSave;
                return _circleSprite;
            }
        }

        Canvas _canvas;
        Image _groundImg, _pathImg, _campfireImg, _playerImg;
        Text _playerLabel;
        readonly List<Image> _enemyImgs = new List<Image>();
        readonly List<Text> _enemyLabels = new List<Text>();

        // 动态实体池（塔 / 采集点 / 塔基），每个含色块 + 文字标签
        readonly List<EntityVisual> _towerVis = new List<EntityVisual>();
        readonly List<EntityVisual> _nodeVis = new List<EntityVisual>();
        readonly List<EntityVisual> _slotVis = new List<EntityVisual>();

        // 建造预览
        Image _ghostImg, _rangeImg;
        Text _ghostLabel;

        class EntityVisual { public Image img; public Text label; }

        void Start()
        {
            var cvGo = new GameObject("GreyboxCanvas");
            _canvas = cvGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;  // 在 HUD（默认 0）之上
            var scaler = cvGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            _groundImg   = CreateImage(cvGo.transform, "GB_GroundImg",   groundColor);
            _pathImg     = CreateImage(cvGo.transform, "GB_PathImg",     pathColor);
            _campfireImg = CreateImage(cvGo.transform, "GB_CampfireImg", campfireColor);
            _playerImg   = CreateImage(cvGo.transform, "PlayerImg",      playerColor);
            _playerLabel = CreateLabel(_canvas.transform, "PlayerLabel", "玩家");

            _ghostImg = CreateImage(cvGo.transform, "GB_GhostImg", Color.green);
            _ghostImg.gameObject.SetActive(false);
            _ghostLabel = CreateLabel(_canvas.transform, "GhostLabel", "");
            _rangeImg = CreateImage(cvGo.transform, "GB_RangeImg", Color.green);
            _rangeImg.sprite = CircleSprite;
            _rangeImg.gameObject.SetActive(false);

            Debug.Log("[GreyboxCanvas] 启动：UGUI Canvas 已建（实体标签 + 建造预览已就绪）。");
        }

        Image CreateImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = WhiteSprite;  // 关键：Image 不赋 sprite 不画东西
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);  // 中心锚点，便于按世界坐标居中
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            return img;
        }

        Text CreateLabel(Transform parent, string name, string text)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.color = Color.white;
            t.fontSize = 13;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(120f, 18f);
            return t;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || _canvas == null) return;

            UpdateRect(_groundImg.rectTransform,   ground,   120f, 120f, cam);
            UpdateRect(_pathImg.rectTransform,     path,     5f,   42f,  cam);
            UpdateRect(_campfireImg.rectTransform, campfire, 6f,   6f,   cam);
            UpdateEntityVisual(_playerImg, _playerLabel, player, 2f, 2f, playerColor, "玩家", cam, true);

            UpdateEnemies(cam);
            UpdateTowers(cam);
            UpdateNodes(cam);
            UpdateSlots(cam);
            UpdateBuildGhost(cam);
        }

        // 实体（玩家/塔/采集点/塔基）：色块 + 屏幕坐标文字标签
        void UpdateEntityVisual(Image img, Text label, Transform t, float worldW, float worldH, Color color, string text, Camera cam, bool visible)
        {
            if (!visible || t == null) { img.gameObject.SetActive(false); if (label != null) label.gameObject.SetActive(false); return; }
            Vector3 sp = cam.WorldToScreenPoint(t.position);
            if (sp.z <= 0f) { img.gameObject.SetActive(false); if (label != null) label.gameObject.SetActive(false); return; }
            float orthoH = cam.orthographicSize * 2f;
            float orthoW = orthoH * Mathf.Max(0.0001f, cam.aspect);
            float screenW = cam.pixelWidth > 0 ? cam.pixelWidth : Screen.width;
            float screenH = cam.pixelHeight > 0 ? cam.pixelHeight : Screen.height;
            float sx = worldW * (screenW / orthoW);
            float sy = worldH * (screenH / orthoH);
            img.gameObject.SetActive(true);
            img.rectTransform.position = new Vector3(sp.x, sp.y, 0);
            img.rectTransform.sizeDelta = new Vector2(sx, sy);
            img.color = color;
            if (label != null)
            {
                label.gameObject.SetActive(true);
                label.text = text;
                label.rectTransform.position = new Vector3(sp.x, sp.y + sy * 0.5f + 10f, 0);
            }
        }

        void UpdateEnemies(Camera cam)
        {
            var enemies = FindObjectsByType<Enemy>();
            while (_enemyImgs.Count < enemies.Length)
            {
                int idx = _enemyImgs.Count;
                _enemyImgs.Add(CreateImage(_canvas.transform, $"EnemyImg_{idx}", wolfColor));
                _enemyLabels.Add(CreateLabel(_canvas.transform, $"EnemyLabel_{idx}", ""));
            }
            for (int i = 0; i < _enemyImgs.Count; i++)
            {
                if (i < enemies.Length && enemies[i] != null)
                {
                    var e = enemies[i];
                    bool isWolf = e.data != null && e.data.enemyName != null && e.data.enemyName.Contains("狼");
                    Color c = isWolf ? wolfColor : zombieColor;
                    string nm = e.data != null ? e.data.enemyName : "";
                    UpdateEntityVisual(_enemyImgs[i], _enemyLabels[i], e.transform, 1.5f, 1.5f, c, nm, cam, true);
                }
                else
                {
                    _enemyImgs[i].gameObject.SetActive(false);
                    if (_enemyLabels[i] != null) _enemyLabels[i].gameObject.SetActive(false);
                }
            }
        }

        void UpdateTowers(Camera cam)
        {
            var towers = FindObjectsByType<TowerBase>();
            while (_towerVis.Count < towers.Length)
            {
                int idx = _towerVis.Count;
                _towerVis.Add(new EntityVisual
                {
                    img = CreateImage(_canvas.transform, $"TowerImg_{idx}", Color.gray),
                    label = CreateLabel(_canvas.transform, $"TowerLabel_{idx}", ""),
                });
            }
            for (int i = 0; i < _towerVis.Count; i++)
            {
                if (i < towers.Length && towers[i] != null)
                {
                    var tb = towers[i];
                    string nm = tb.data != null ? tb.data.towerName : "塔";
                    UpdateEntityVisual(_towerVis[i].img, _towerVis[i].label, tb.transform, 1.6f, 1.6f, TowerColor(nm), nm, cam, true);
                }
                else
                {
                    _towerVis[i].img.gameObject.SetActive(false);
                    _towerVis[i].label.gameObject.SetActive(false);
                }
            }
        }

        void UpdateNodes(Camera cam)
        {
            var nodes = FindObjectsByType<ResourceNode>();
            while (_nodeVis.Count < nodes.Length)
            {
                int idx = _nodeVis.Count;
                _nodeVis.Add(new EntityVisual
                {
                    img = CreateImage(_canvas.transform, $"NodeImg_{idx}", Color.white),
                    label = CreateLabel(_canvas.transform, $"NodeLabel_{idx}", ""),
                });
            }
            for (int i = 0; i < _nodeVis.Count; i++)
            {
                if (i < nodes.Length && nodes[i] != null)
                {
                    var n = nodes[i];
                    UpdateEntityVisual(_nodeVis[i].img, _nodeVis[i].label, n.transform, 1.4f, 1.4f,
                        ResourceNode.ColorOf(n.type), NodeShort(n.type), cam, !n.depleted);
                }
                else
                {
                    _nodeVis[i].img.gameObject.SetActive(false);
                    _nodeVis[i].label.gameObject.SetActive(false);
                }
            }
        }

        void UpdateSlots(Camera cam)
        {
            var slots = FindObjectsByType<TowerSlot>();
            while (_slotVis.Count < slots.Length)
            {
                int idx = _slotVis.Count;
                _slotVis.Add(new EntityVisual
                {
                    img = CreateImage(_canvas.transform, $"SlotImg_{idx}", new Color(0.45f, 0.45f, 0.45f)),
                    label = CreateLabel(_canvas.transform, $"SlotLabel_{idx}", ""),
                });
            }
            for (int i = 0; i < _slotVis.Count; i++)
            {
                if (i < slots.Length && slots[i] != null)
                {
                    var s = slots[i];
                    Color c = s.isOccupied ? new Color(0.30f, 0.70f, 0.95f) : new Color(0.45f, 0.45f, 0.45f);
                    string nm = s.isOccupied ? "" : "塔基"; // 占用后塔会盖在上面，避免重复标签
                    UpdateEntityVisual(_slotVis[i].img, _slotVis[i].label, s.transform, 1.6f, 1.6f, c, nm, cam, true);
                }
                else
                {
                    _slotVis[i].img.gameObject.SetActive(false);
                    _slotVis[i].label.gameObject.SetActive(false);
                }
            }
        }

        // 建造预览：指针处半透明幽灵（绿=可建 / 红=不可建）+ 射程圈
        void UpdateBuildGhost(Camera cam)
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.isBuildMode || gm.buildController == null || gm.input == null)
            {
                _ghostImg.gameObject.SetActive(false);
                _rangeImg.gameObject.SetActive(false);
                return;
            }
            var t = gm.buildController.SelectedTower;
            if (t == null) { _ghostImg.gameObject.SetActive(false); _rangeImg.gameObject.SetActive(false); return; }

            Vector3 pointer = gm.input.PointerWorld;
            var slot = BuildController.NearestFreeSlot(pointer, gm.buildController.slotSnapRadius);
            Vector3 pos = slot != null ? slot.transform.position : pointer;

            bool valid = gm.buildSystem.CanBuild(t) && gm.resources.CanAfford(gm.buildSystem.CurrentCost(t));
            Color good = new Color(0.30f, 0.95f, 0.40f);
            Color bad  = new Color(0.95f, 0.30f, 0.30f);
            Color c = valid ? good : bad;

            float orthoH = cam.orthographicSize * 2f;
            float orthoW = orthoH * Mathf.Max(0.0001f, cam.aspect);
            float screenW = cam.pixelWidth > 0 ? cam.pixelWidth : Screen.width;
            float screenH = cam.pixelHeight > 0 ? cam.pixelHeight : Screen.height;

            Vector3 sp = cam.WorldToScreenPoint(pos);

            // 幽灵方块（半透明）
            _ghostImg.gameObject.SetActive(true);
            _ghostImg.sprite = WhiteSprite;
            float sx = 1.6f * (screenW / orthoW);
            float sy = 1.6f * (screenH / orthoH);
            _ghostImg.rectTransform.position = new Vector3(sp.x, sp.y, 0);
            _ghostImg.rectTransform.sizeDelta = new Vector2(sx, sy);
            _ghostImg.color = new Color(c.r, c.g, c.b, 0.5f);
            _ghostLabel.gameObject.SetActive(true);
            _ghostLabel.text = (valid ? "可建:" : "不可建:") + t.towerName;
            _ghostLabel.rectTransform.position = new Vector3(sp.x, sp.y + sy * 0.5f + 10f, 0);

            // 射程圈
            _rangeImg.gameObject.SetActive(true);
            _rangeImg.sprite = CircleSprite;
            float dia = Mathf.Max(0.1f, t.range * 2f);
            float rsx = dia * (screenW / orthoW);
            float rsy = dia * (screenH / orthoH);
            _rangeImg.rectTransform.position = new Vector3(sp.x, sp.y, 0);
            _rangeImg.rectTransform.sizeDelta = new Vector2(rsx, rsy);
            _rangeImg.color = new Color(c.r, c.g, c.b, 0.16f);
        }

        // 地面/路径/营火（无标签，保持原逻辑）
        void UpdateRect(RectTransform rt, Transform t, float worldW, float worldH, Camera cam)
        {
            if (t == null || rt == null) return;
            Vector3 sp = cam.WorldToScreenPoint(t.position);
            if (sp.z <= 0f) { rt.gameObject.SetActive(false); return; }

            float orthoH = cam.orthographicSize * 2f;
            float orthoW = orthoH * Mathf.Max(0.0001f, cam.aspect);
            float screenW = cam.pixelWidth > 0 ? cam.pixelWidth : Screen.width;
            float screenH = cam.pixelHeight > 0 ? cam.pixelHeight : Screen.height;

            float sx = worldW * (screenW / orthoW);
            float sy = worldH * (screenH / orthoH);

            rt.gameObject.SetActive(true);
            rt.position = new Vector3(sp.x, sp.y, 0);
            rt.sizeDelta = new Vector2(sx, sy);
        }

        static Color TowerColor(string name)
        {
            if (name != null)
            {
                if (name.Contains("墙"))   return new Color(0.45f, 0.32f, 0.20f);
                if (name.Contains("陷阱")) return new Color(0.80f, 0.30f, 0.30f);
                if (name.Contains("箭塔")) return new Color(0.30f, 0.70f, 0.95f);
            }
            return new Color(0.60f, 0.60f, 0.60f);
        }

        static string NodeShort(ResourceType t)
        {
            switch (t)
            {
                case ResourceType.Wood:  return "木";
                case ResourceType.Stone: return "石";
                case ResourceType.Fiber: return "纤";
                case ResourceType.Food:  return "食";
                case ResourceType.Scrap: return "铁";
                default: return "";
            }
        }
    }
}
