using UnityEngine;
using UnityEngine.EventSystems;

namespace EmberWatch
{
    // 阶段：黎明结算 → 白天探索 → 黄昏预警 → 夜晚御敌 → 胜/败
    public enum GamePhase { Dawn, Day, Dusk, Night, Victory, Defeat }

    /// <summary>
    /// 总控制器：编排阶段状态机，串起各系统。对应《系统设计补充GDD》§1/§2。
    /// Inspector 中把各系统组件与 coreTransform（营火锚点）拖入。
    ///
    /// 执行序 -100：保证本类的 Update（含 input.PollFrame 快照）在 PlayerController /
    /// BuildController 等消费者之前运行，使本帧输入快照在消费者读取时已就绪。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("系统引用（Inspector 拖入）")]
        public LevelConfig level;
        public ResourceSystem resources;
        public BuildSystem buildSystem;
        public WaveManager waveManager;
        public PlayerController player;
        public UIManager ui;
        public Transform coreTransform; // 营地营火锚点

        [Header("运行时")]
        public GamePhase phase = GamePhase.Dawn;
        public float phaseTimer;
        public int coreHP;
        public int coreMaxHP;

        [Header("建造模式（P0-1）")]
        public bool isBuildMode = false;        // 全局建造模式标志（B 键切换）
        public BuildController buildController; // 建造输入 + 放置闭环

        /// <summary>输入抽象层（ADR-001）。PC 键鼠 / 移动端触控共用；由 Start 按平台选择实现。</summary>
        public IInputProvider input { get; private set; }

        // 灰盒对象引用（兜底：供 GreyboxGUI 用 IMGUI 渲染，确保 Renderer2D 下也可见）
        GameObject _gbGround, _gbPath, _gbCampfire;

        // 运行时自举：场景里没挂 GameManager 时自动建一个，真正"按 Play 必能跑"。
        // 解决反复踩坑的"场景里没有 GameManager 物体所以 Start 不跑"问题。
        // 场景里已有 GameManager 的项目不受影响（Instance != null 时早返回）。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoCreateIfMissing()
        {
            if (GameManager.Instance != null) return;
            var go = new GameObject("GameManager (Auto)");
            go.AddComponent<GameManager>();
        }

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
        }

        void Start()
        {
            // 留空时自动回退到 L1 示例，工程开箱即跑（灰盒）
            if (level == null) level = LevelConfigFactory.BuildL1();

            // 运行时最小自举：缺引用则补默认，便于快速验证循环（正式项目请在场景正确接线）
            if (coreTransform == null) coreTransform = new GameObject("CoreAnchor").transform;
            if (resources == null) resources = gameObject.AddComponent<ResourceSystem>();
            if (buildSystem == null) buildSystem = gameObject.AddComponent<BuildSystem>();
            if (waveManager == null) waveManager = gameObject.AddComponent<WaveManager>();
            if (player == null)
            {
                // 玩家必须是独立 GameObject（可移动），不能挂在管理器自身上
                var pgo = new GameObject("Player");
                player = pgo.AddComponent<PlayerController>();
            }
            if (ui == null) ui = gameObject.AddComponent<UIManager>();
            if (buildController == null) buildController = gameObject.AddComponent<BuildController>();
            // 输入抽象层：移动端优先、PC 副路径（键鼠）。两者皆可编译可跑。
            if (input == null)
                input = Application.isMobilePlatform
                    ? (IInputProvider)gameObject.AddComponent<TouchInput>()
                    : gameObject.AddComponent<KeyboardMouseInput>();
            EnsureEventSystem(); // 让 UIManager 的建造/采集按钮可被点击（PC 鼠标 / 移动端触控）
            player.enemyMask = -1; // 灰盒阶段命中全部层

            // 灰盒自举：相机框住战场 + 生成可见占位体（地面/路径/营火）。
            // 即便场景里只有一个挂了 GameManager 的空物体，也能「按 Play 就看见」
            EnsureCamera();
            SpawnGreybox();
            if (player != null) player.transform.position = new Vector3(6f, 1.4f, 10f);

            // 诊断：打印当前渲染器类型——一眼看出是 Renderer2D 还是 3D Universal Renderer
            LogRendererType();

            // 兜底：用 UGUI Canvas + Image 画灰盒（比 IMGUI 在 Unity 6 编辑器下稳定得多）
            // 之前用 OnGUI + GUI.DrawTexture 始终画不出来（OnGUI 在跑但 Game view 不显示矩形），
            // 切到 UGUI Canvas（HUD 文字用的也是这套）后 100% 可见。
            // 等正式接 3D 美术后这套可删，MeshRenderer 接管。
            var canvas = gameObject.AddComponent<GreyboxCanvas>();
            canvas.ground = _gbGround != null ? _gbGround.transform : null;
            canvas.path = _gbPath != null ? _gbPath.transform : null;
            canvas.campfire = _gbCampfire != null ? _gbCampfire.transform : null;
            canvas.player = player != null ? player.transform : null;

            StartLevel(level);
        }

        // 灰盒自举：确保俯视相机框住 XZ 战场，避免默认 2D 相机（看向 XY 平面）看不到 XZ 平面的物体
        void EnsureCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                cam = go.AddComponent<Camera>();
                go.tag = "MainCamera";
            }
            // 2D 模板可能挂了 PixelPerfectCamera，会每帧覆盖 orthographicSize，移除之
            var pp = cam.GetComponent("PixelPerfectCamera");
            if (pp != null) Destroy(pp);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
            cam.orthographic = true;
            cam.orthographicSize = 26f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 300f;
            cam.cullingMask = -1;
            // 俯视：相机在正上方看向 -Y。世界坐标 X → 屏幕 X，世界 Z → 屏幕 Y（屏幕顶部 = 世界 +Z）。
            // 关键修正：用 LookRotation(Vector3.down, Vector3.forward) 显式指定「朝下」和「上方向」，
            // 不要再用 Quaternion.Euler(-90,0,0) —— Unity 6 里 -90° 绕 X 实际是抬头看天，
            // 导致地面/路径/营火全在视野外，只剩 HUD 文字 + 背景色。
            cam.transform.position = new Vector3(0f, 60f, 21f);
            cam.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        }

        // 灰盒占位体：地面 + 路径带 + 营火核心，全部用 MeshRenderer + 自建 XZ 四边形网格 + URP Unlit 材质。
        // 要求工程已切到 3D 的 Universal Renderer（菜单 Tools/EmberWatch/Switch to 3D URP Renderer 一次性切换）；
        // 若仍在 2D Renderer2D 下，MeshRenderer 会被整段跳过，画面只剩相机背景色 + HUD。
        void SpawnGreybox()
        {
            // 地面：平躺网格，铺满俯视相机视野
            _gbGround = new GameObject("GB_Ground");
            _gbGround.transform.position = new Vector3(0f, 0f, 21f);
            GreyboxSprite.Attach(_gbGround, new Color(0.16f, 0.20f, 0.15f), new Vector2(120f, 120f), 0);

            if (level.pathA != null && level.pathA.Count >= 2)
            {
                Vector3 a = ToV3(level.pathA[0]);
                Vector3 b = ToV3(level.pathA[level.pathA.Count - 1]);
                Vector3 mid = (a + b) * 0.5f;
                float len = Vector3.Distance(a, b) + 4f;
                _gbPath = new GameObject("GB_PathA");
                // 略微抬高到地面之上，避免与平躺地面四边形共面 z-fighting（俯视正交相机下尤明显）
                _gbPath.transform.position = new Vector3(mid.x, 0.02f, mid.z);
                GreyboxSprite.Attach(_gbPath, new Color(0.34f, 0.29f, 0.21f), new Vector2(5f, len), 1);
            }

            Vector2 last = (level.pathA != null && level.pathA.Count > 0)
                ? level.pathA[level.pathA.Count - 1] : Vector2.zero;
            coreTransform.position = ToV3(last);
            // 营火核心：橙色平躺网格（Unlit 材质，不依赖光照）
            _gbCampfire = new GameObject("GB_Campfire");
            _gbCampfire.transform.SetParent(coreTransform, false);
            // 局部抬高，避免与平躺地面共面 z-fighting
            _gbCampfire.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            GreyboxSprite.Attach(_gbCampfire, new Color(1f, 0.55f, 0.12f), new Vector2(6f, 6f), 2);
        }

        static Vector3 ToV3(Vector2 v) => new Vector3(v.x, 0f, v.y);

        // 诊断：打印当前 URP 渲染器类型，便于排查「MeshRenderer 为何不显示」
        void LogRendererType()
        {
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (rp == null) { Debug.Log("[EmberWatch] Render Pipeline: 无 URP（Built-in）"); return; }
            Debug.Log("[EmberWatch] Render Pipeline: " + rp.GetType().Name);
            if (rp is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
            {
                var field = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetField(
                    "m_RendererDataList",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (field != null)
                {
                    var list = field.GetValue(urp) as UnityEngine.Rendering.Universal.ScriptableRendererData[];
                    if (list != null && list.Length > 0)
                    {
                        var t = list[0].GetType().Name;
                        bool is2D = list[0] is UnityEngine.Rendering.Universal.Renderer2DData;
                        Debug.Log($"[EmberWatch] 渲染器数据类型: {t} {(is2D ? "（2D！MeshRenderer 会被跳过 → 只能靠 GreyboxGUI 兜底）" : "（3D，MeshRenderer 应可见）")}");
                    }
                }
            }
        }

        public void StartLevel(LevelConfig cfg)
        {
            level = cfg;
            BlockerRegistry.Clear(); // 每关重置阻挡物（避免上一局墙体残留影响本局寻路）
            coreMaxHP = cfg.coreHP;
            coreHP = coreMaxHP;

            resources.Init(cfg);
            buildSystem.Init(cfg);
            player.Init(cfg);
            ui.Init(cfg);

            SpawnEnvironment(); // P0 第 1 步：场景物件（塔基 + 采集点视觉占位）

            // 首关保底（真值源 §1.6）：L1 开局免费预建 3 箭塔到塔基，玩家无需花费即拥有基础防线。
            // L2+ 的 prebuiltTowersFree=false → 塔基需玩家自行点亮（花费木材），不免费。
            if (cfg.prebuiltTowersFree && cfg.buildableTowers != null && cfg.buildableTowers.Count > 0)
                buildSystem.PlacePrebuiltTowers(cfg.prebuiltTowerSlots, cfg.buildableTowers[0]);

            EnterPhase(GamePhase.Dawn);
        }

        void EnterPhase(GamePhase p)
        {
            phase = p;
            switch (p)
            {
                case GamePhase.Dawn:
                    phaseTimer = 3f; // 短暂结算
                    ui.ShowPhase("黎明 · 结算");
                    break;
                case GamePhase.Day:
                    phaseTimer = level.dayDuration;
                    ui.ShowPhase("白天 · 探索采集");
                    break;
                case GamePhase.Dusk:
                    phaseTimer = level.duskDuration;
                    ui.ShowPhase("黄昏 · 预警布防");
                    ui.ShowWarning("⚠ 北边烟动了……它们来了（风信预警）"); // 布景图例 S2-5 黄昏预告
                    break;
                case GamePhase.Night:
                    phaseTimer = level.nightDuration;
                    ui.ShowPhase("夜晚 · 御敌");
                    ui.ShowWarning(""); // 预警演出结束，进入实战
                    waveManager.StartNight(level);
                    break;
                case GamePhase.Victory:
                    ui.ShowPhase("胜利 · 火光不灭");
                    break;
                case GamePhase.Defeat:
                    ui.ShowPhase("失败 · 火种熄灭");
                    break;
            }
            ui.Refresh();
        }

        void Update()
        {
            if (phase == GamePhase.Victory || phase == GamePhase.Defeat) return;

            phaseTimer -= Time.deltaTime;
            input?.PollFrame(); // 每帧顶部已无更早时机；此处紧邻消费前再保底快照一次
            waveManager?.PruneDead(); // 每帧裁剪死敌引用，避免塔（尤其陷阱 AoE）访问已销毁对象
            ui.UpdatePhase(phase, Mathf.Max(0f, phaseTimer));

            if (phase == GamePhase.Dawn && phaseTimer <= 0) EnterPhase(GamePhase.Day);
            else if (phase == GamePhase.Day && phaseTimer <= 0) EnterPhase(GamePhase.Dusk);
            else if (phase == GamePhase.Dusk && phaseTimer <= 0) EnterPhase(GamePhase.Night);
            else if (phase == GamePhase.Night && phaseTimer <= 0 && waveManager.AllWavesCleared)
                EnterPhase(GamePhase.Victory);
        }

        // 敌人突破到核心
        public void DamageCore(int dmg)
        {
            coreHP -= dmg;
            ui.UpdateCore(coreHP, coreMaxHP);
            if (coreHP <= 0) EnterPhase(GamePhase.Defeat);
        }

        // 保证场景存在 EventSystem，使 UIManager 的建造/采集按钮（PC 鼠标 / 移动端触控）可点击。
        void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }

        // 玩家阵亡 = 本夜失败（D3）
        public void OnPlayerDeath() => EnterPhase(GamePhase.Defeat);

        // WaveManager 在所有波次清空后回调
        public void OnAllWavesCleared()
        {
            if (phase == GamePhase.Night && phaseTimer <= 0) EnterPhase(GamePhase.Victory);
        }

        // P0 第 1 步：实例化场景物件（塔基 + 采集点），仅视觉占位，不接交互。
        // 第 2/3 步会给它们加建造/采集逻辑。
        void SpawnEnvironment()
        {
            if (level.prebuiltTowerSlots != null)
            {
                foreach (var p in level.prebuiltTowerSlots)
                {
                    var go = new GameObject("TowerSlot");
                    go.transform.position = ToV3(p);
                    go.AddComponent<TowerSlot>();
                }
            }
            if (level.resourceNodes != null)
            {
                foreach (var n in level.resourceNodes)
                {
                    var go = new GameObject("ResourceNode_" + n.type);
                    go.transform.position = ToV3(n.position);
                    var node = go.AddComponent<ResourceNode>();
                    node.type = n.type;
                    node.amount = n.amount;
                    node.gatherRadius = n.gatherRadius;
                }
            }
        }
    }
}
