using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using System.IO;
using System.Reflection;

namespace EmberWatch.EditorTools
{
    /// <summary>
    /// 把工程从「2D (URP)」切到「3D Universal Renderer」。
    ///
    /// 根因（黑屏的真正原因）：本工程由「2D (URP)」模板创建，默认活动渲染器是 Renderer2DData，
    /// 它**根本不绘制 3D 的 MeshRenderer**（俯视 3D 玩法的标准对象），所以场景整片黑。
    /// 必须换 3D 的 UniversalRendererData。
    ///
    /// 关键坑（上一版踩过）：用 ScriptableObject.CreateInstance&lt;UniversalRendererData&gt;() 直接塞进
    /// m_RendererDataList 再保存，渲染器对象没有自己的资产文件，序列化成 {fileID: 0}（null 引用），
    /// 于是报 "Default Renderer is missing" 且渲染器实际为空。
    /// 正确做法（沿用 URP 官方菜单的逻辑）：调用官方内部方法 CreateRendererAsset(path, type) —— 它会
    /// CreateInstance + 设默认 postProcessData + AssetDatabase.CreateAsset **落盘**，返回真实资产；
    /// 再交给官方公开工厂 UniversalRenderPipelineAsset.Create(rendererData) 接进 URP 资产。
    ///
    /// 启动时 [InitializeOnLoad] 自动检测并修复；也可用菜单手动触发。
    /// 检测/修复的「有效」判定：渲染器列表非空、且第一个是**非空引用**、默认索引有效、且非 Renderer2DData。
    /// </summary>
    [InitializeOnLoad]
    public static class EmberWatchSetup
    {
        const string settingsDir  = "Assets/Settings";
        const string rendererPath = "Assets/Settings/EmberWatch3DRenderer.asset";
        const string urpPath      = "Assets/Settings/EmberWatch3DURP.asset";

        static EmberWatchSetup()
        {
            EditorApplication.delayCall += () =>
            {
                try { SwitchTo3DRenderer(silent: true); }
                catch (System.Exception ex) { Debug.LogError("[EmberWatch] 自动切换失败：" + ex); }
            };
        }

        [MenuItem("Tools/EmberWatch/Switch to 3D URP Renderer")]
        public static void SwitchTo3DRendererMenu() => SwitchTo3DRenderer(silent: false);

        public static void SwitchTo3DRenderer(bool silent)
        {
            var current = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (current != null && IsRenderer3DValid(current))
            {
                if (!silent) Debug.Log("[EmberWatch] ✓ 当前已是有效 3D URP 渲染器，无需切换。直接 Play 即可。");
                return;
            }

            // 若磁盘上已有一个「坏掉的」URP 资产（渲染器列表为空或含 null 引用），先删掉，保证干净重建。
            var existing = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
            if (existing != null && !IsRenderer3DValid(existing))
                AssetDatabase.DeleteAsset(urpPath);

            if (!AssetDatabase.IsValidFolder(settingsDir))
                AssetDatabase.CreateFolder("Assets", "Settings");

            // 1. 用 URP 官方内部方法创建「已落盘」的 3D 渲染器数据（含默认 postProcessData）
            var rendererData = LoadOrCreateRendererData();
            if (rendererData == null)
            {
                Debug.LogError("[EmberWatch] ✗ 无法创建 3D 渲染器数据（CreateRendererAsset 反射调用失败）。\n" +
                    "请手动修复：Project 中选中 EmberWatch3DURP.asset → Inspector 点 Add Renderer → Universal Renderer Data。");
                return;
            }

            // 2. 用官方公开工厂创建 URP 资产，并把已落盘的渲染器接进去
            var newURP = UniversalRenderPipelineAsset.Create(rendererData);
            newURP.name = "EmberWatch3DURP";
            AssetDatabase.CreateAsset(newURP, urpPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 3. 指派到 Graphics + Quality
            GraphicsSettings.defaultRenderPipeline = newURP;
            QualitySettings.renderPipeline = newURP;
            AssetDatabase.SaveAssets();

            // 4. 验证：从磁盘重新加载，确认渲染器列表第一个是**非空引用**
            var verify = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
            if (IsRenderer3DValid(verify))
                Debug.Log("[EmberWatch] ✓ 已切换到 3D URP 渲染器：" + urpPath +
                          "（渲染器数据已落盘：" + rendererPath + "）。按 Play 即可看见灰盒。");
            else
                Debug.LogError("[EmberWatch] ✗ 切换后渲染器仍为空，请手动在 Inspector 为 URP Asset 添加 Universal Renderer Data。");
        }

        /// <summary>加载或创建已落盘的 3D 渲染器数据资产。沿用 URP 官方 CreateRendererAsset（internal）以保证落盘。</summary>
        static ScriptableRendererData LoadOrCreateRendererData()
        {
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rd != null) return rd;

            // 反射调用 URP 官方内部方法：
            //   internal static ScriptableRendererData CreateRendererAsset(string path, RendererType type, bool relativePath = true, string suffix = "Renderer")
            var m = typeof(UniversalRenderPipelineAsset).GetMethod(
                "CreateRendererAsset", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (m == null) return null;

            var paramType = m.GetParameters()[1].ParameterType;      // RendererType
            var rendererTypeValue = System.Enum.ToObject(paramType, 0); // UniversalRenderer = 0
            // relativePath=false → dataPath = path（即直接用 rendererPath 作为资产路径）
            var result = m.Invoke(null, new object[] { rendererPath, rendererTypeValue, false, "Renderer" })
                         as ScriptableRendererData;
            if (result == null) return null;

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(rendererPath, ImportAssetOptions.ForceUpdate);
            // 从磁盘重新加载，拿到已注册（带正确 fileID）的实例
            return AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        }

        /// <summary>当前 URP Asset 是否带一个有效的 3D（非 2D）默认渲染器。</summary>
        static bool IsRenderer3DValid(UniversalRenderPipelineAsset urp)
        {
            if (urp == null) return false;
            var list = GetField(urp, "m_RendererDataList") as ScriptableRendererData[];
            // 列表为空 —— 正是 "Default Renderer is missing"
            if (list == null || list.Length == 0) return false;
            // 列表含 null 引用（{fileID: 0}）—— 与「空」同样致命，旧版判定漏了这层
            if (list[0] == null) return false;

            int def = 0;
            var defObj = GetField(urp, "m_DefaultRendererIndex");
            if (defObj is int d) def = d;
            if (def < 0 || def >= list.Length) return false;
            if (list[def] == null) return false;
            return !(list[def] is Renderer2DData);
        }

        static object GetField(object target, string name)
        {
            var f = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return f?.GetValue(target);
        }
    }
}
