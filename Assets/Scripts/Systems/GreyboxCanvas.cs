using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EmberWatch
{
    /// <summary>
    /// UGUI 灰盒渲染器：建一个 Screen Space - Overlay Canvas，每个世界对象挂一个 Image，
    /// 每帧用 Camera.WorldToScreenPoint 把世界坐标转屏幕坐标并设置 RectTransform。
    /// 可靠性远高于 IMGUI（IMGUI 在 Unity 6 编辑器 Game view 下行为不稳定，
    /// 之前六轮用 OnGUI + GUI.DrawTexture 始终画不出来）。
    /// 注意：sortingOrder 设为 100，盖在 HUD 文字之上。
    ///
    /// 关键修正：Image 不赋 sprite 时 UGUI 不会画任何三角形（OnPopulateMesh 因无 sprite 不生成顶点）。
    /// 这里用一张程序生成的 1×1 白 Sprite 当默认贴图，img.color 控色，就当色块用。
    /// </summary>
    public class GreyboxCanvas : MonoBehaviour
    {
        [Header("灰盒对象（由 GameManager 自动注入）")]
        public Transform ground;
        public Transform path;
        public Transform campfire;
        public Transform player;

        [Header("颜色")]
        public Color groundColor    = new Color(0.22f, 0.32f, 0.18f);
        public Color pathColor      = new Color(0.55f, 0.45f, 0.25f);
        public Color campfireColor  = new Color(1f, 0.55f, 0.12f);
        public Color playerColor    = new Color(0.20f, 0.85f, 0.95f);
        public Color wolfColor      = new Color(0.8f, 0.8f, 0.8f);
        public Color zombieColor    = new Color(0.5f, 0.9f, 0.4f);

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
                // 注意：Sprite.Create 是静态方法调用，不能像 new 那样跟对象初始化器 {}，
                // 否则报 CS1513 '}' expected。先拿到引用再逐个设属性。
                _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 100f);
                _whiteSprite.name = "GreyboxWhiteSprite";
                _whiteSprite.hideFlags = HideFlags.HideAndDontSave;
                return _whiteSprite;
            }
        }

        Canvas _canvas;
        Image _groundImg, _pathImg, _campfireImg, _playerImg;
        readonly List<Image> _enemyImgs = new List<Image>();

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

            Debug.Log("[GreyboxCanvas] 启动：UGUI Canvas + 4 张 Image 已建好（已带 white sprite）。");
        }

        Image CreateImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = WhiteSprite;  // 关键：Image 不赋 sprite 不画东西
            img.color = color;
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);  // 中心锚点，便于按世界坐标居中
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            return img;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || _canvas == null) return;

            UpdateRect(_groundImg.rectTransform,   ground,   120f, 120f, cam);
            UpdateRect(_pathImg.rectTransform,     path,     5f,   42f,  cam);
            UpdateRect(_campfireImg.rectTransform, campfire, 6f,   6f,   cam);
            UpdateRect(_playerImg.rectTransform,   player,   2f,   2f,   cam);

            UpdateEnemies(cam);
        }

        void UpdateRect(RectTransform rt, Transform t, float worldW, float worldH, Camera cam)
        {
            if (t == null || rt == null) return;
            Vector3 sp = cam.WorldToScreenPoint(t.position);
            if (sp.z <= 0f) { rt.gameObject.SetActive(false); return; }

            float orthoH = cam.orthographicSize * 2f;
            float orthoW = orthoH * Mathf.Max(0.0001f, cam.aspect);
            float screenW = cam.pixelWidth  > 0 ? cam.pixelWidth  : Screen.width;
            float screenH = cam.pixelHeight > 0 ? cam.pixelHeight : Screen.height;

            float sx = worldW * (screenW / orthoW);
            float sy = worldH * (screenH / orthoH);

            rt.gameObject.SetActive(true);
            // Screen Space Overlay 下 RectTransform.position 直接用屏幕像素坐标（左下原点）
            rt.position = new Vector3(sp.x, sp.y, 0);
            rt.sizeDelta = new Vector2(sx, sy);
        }

        void UpdateEnemies(Camera cam)
        {
            var enemies = FindObjectsByType<Enemy>();
            // 必要时多建一些 enemy Image
            while (_enemyImgs.Count < enemies.Length)
            {
                int idx = _enemyImgs.Count;
                _enemyImgs.Add(CreateImage(_canvas.transform, $"EnemyImg_{idx}", wolfColor));
            }
            for (int i = 0; i < _enemyImgs.Count; i++)
            {
                if (i < enemies.Length)
                {
                    var e = enemies[i];
                    if (e == null) { _enemyImgs[i].gameObject.SetActive(false); continue; }
                    bool isWolf = e.data != null && e.data.enemyName != null && e.data.enemyName.Contains("狼");
                    _enemyImgs[i].color = isWolf ? wolfColor : zombieColor;
                    UpdateRect(_enemyImgs[i].rectTransform, e.transform, 1.5f, 1.5f, cam);
                }
                else
                {
                    _enemyImgs[i].gameObject.SetActive(false);
                }
            }
        }
    }
}
