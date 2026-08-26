using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// IMGUI 灰盒渲染器：兜底方案，用 OnGUI 画彩色矩形。
    /// 完全绕开 URP 渲染器（无论 Renderer2D 还是 3D Universal Renderer 都能画），
    /// 保证「按 Play 必可见」。正式切到 3D URP 后可删掉本组件，MeshRenderer 即可接管渲染。
    /// 工作原理：Camera.WorldToScreenPoint 把世界坐标转屏幕坐标，
    /// 用 orthographicSize + aspect 算出世界→屏幕的缩放系数。
    ///
    /// 关键修正：用 cam.pixelWidth / cam.pixelHeight（相机渲染目标尺寸 = Game view 尺寸），
    /// 而不是 Screen.width / Screen.height（编辑器下是整个显示器尺寸），否则矩形会被画到
    /// 屏幕外导致完全不可见。
    /// </summary>
    public class GreyboxGUI : MonoBehaviour
    {
        [Header("灰盒对象（由 GameManager 自动注入）")]
        public Transform ground;
        public Transform path;
        public Transform campfire;
        public Transform player;

        [Header("颜色（提亮一点，暗色与相机背景色太接近）")]
        public Color groundColor = new Color(0.22f, 0.32f, 0.18f);
        public Color pathColor = new Color(0.55f, 0.45f, 0.25f);
        public Color campfireColor = new Color(1f, 0.55f, 0.12f);
        public Color playerColor = new Color(0.20f, 0.85f, 0.95f);
        public Color wolfColor = new Color(0.8f, 0.8f, 0.8f);
        public Color zombieColor = new Color(0.5f, 0.9f, 0.4f);

        static Texture2D _white;
        static Texture2D White
        {
            get
            {
                if (_white == null)
                {
                    _white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                    _white.SetPixel(0, 0, Color.white);
                    _white.Apply();
                    _white.hideFlags = HideFlags.HideAndDontSave;
                }
                return _white;
            }
        }

        bool _logged;
        int _frameCount;

        void OnGUI()
        {
            _frameCount++;

            // 仅在 Repaint 事件执行绘制（避免 Layout 等其他事件里重复画，也防止某些 IMGUI 状态下绘制失败）
            if (Event.current.type != EventType.Repaint) return;

            var cam = Camera.main;
            if (cam == null) return;

            if (!_logged)
            {
                _logged = true;
                Debug.Log($"[GreyboxGUI] 首次 OnGUI(Repaint). cam.pixelW={cam.pixelWidth} cam.pixelH={cam.pixelHeight} " +
                          $"ScreenW={Screen.width} ScreenH={Screen.height} orthoSize={cam.orthographicSize} aspect={cam.aspect:F2} " +
                          $"ground={(ground != null)} path={(path != null)} campfire={(campfire != null)} player={(player != null)} " +
                          $"enemies={FindObjectsByType<Enemy>().Length}");
            }

            DrawWorldRect(ground, 120f, 120f, groundColor);
            DrawWorldRect(path, 5f, 42f, pathColor);
            DrawWorldRect(campfire, 6f, 6f, campfireColor);
            DrawWorldRect(player, 2f, 2f, playerColor);

            var enemies = FindObjectsByType<Enemy>();
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e == null) continue;
                bool isWolf = e.data != null && e.data.enemyName != null && e.data.enemyName.Contains("狼");
                DrawWorldRect(e.transform, 1.5f, 1.5f, isWolf ? wolfColor : zombieColor);
            }
        }

        /// <summary>把世界坐标 + 世界尺寸 画成屏幕矩形。orthographicSize 是半高，世界高 = 2*orthoSize。</summary>
        void DrawWorldRect(Transform t, float worldW, float worldH, Color color)
        {
            if (t == null) return;
            var cam = Camera.main;
            if (cam == null) return;

            Vector3 sp = cam.WorldToScreenPoint(t.position);
            if (sp.z <= 0f) return; // 在相机背后

            float orthoH = cam.orthographicSize * 2f;
            float orthoW = orthoH * Mathf.Max(0.0001f, cam.aspect);

            // 关键：用相机的渲染目标尺寸（= Game view 尺寸），不是 Screen 全屏尺寸
            float screenW = cam.pixelWidth > 0 ? cam.pixelWidth : Screen.width;
            float screenH = cam.pixelHeight > 0 ? cam.pixelHeight : Screen.height;

            // 世界宽 → 屏幕宽
            float sx = worldW * (screenW / orthoW);
            // 世界高 → 屏幕高
            float sy = worldH * (screenH / orthoH);

            float guiX = sp.x - sx * 0.5f;
            // GUI 坐标 Y 向上，屏幕 Y 向下，所以翻转
            float guiY = (screenH - sp.y) - sy * 0.5f;

            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(guiX, guiY, sx, sy), White);
            GUI.color = old;
        }
    }
}
