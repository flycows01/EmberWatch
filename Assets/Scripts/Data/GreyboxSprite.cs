using UnityEngine;
using UnityEngine.Rendering;

namespace EmberWatch
{
    /// <summary>
    /// 灰盒占位体：自建 XZ 平面四边形网格 + MeshRenderer + Unlit 材质。
    /// 适用于 3D 的 Universal Renderer（俯视 3D 玩法的标准做法）。
    /// 网格朝上（法线 +Y），相机从 +Y 俯视即可看到正面。
    /// worldSize.x = 世界 X 跨度，worldSize.y = 世界 Z 跨度。
    /// 注：3D 渲染器按深度排序，sortingOrder 参数在 3D 模式下无效（保留仅为接口兼容）。
    /// </summary>
    public static class GreyboxSprite
    {
        static Mesh _quad;
        static Material _unlit;

        static Mesh Quad
        {
            get
            {
                if (_quad == null)
                {
                    _quad = new Mesh { name = "GreyboxQuad" };
                    // 顶点在 XZ 平面上，法线 +Y 朝上（被俯视相机看到正面）
                    _quad.vertices = new Vector3[]
                    {
                        new Vector3(-0.5f, 0f, -0.5f), // 0: 左下
                        new Vector3( 0.5f, 0f, -0.5f), // 1: 右下
                        new Vector3( 0.5f, 0f,  0.5f), // 2: 右上
                        new Vector3(-0.5f, 0f,  0.5f), // 3: 左上
                    };
                    _quad.uv = new Vector2[]
                    {
                        new Vector2(0f, 0f),
                        new Vector2(1f, 0f),
                        new Vector2(1f, 1f),
                        new Vector2(0f, 1f),
                    };
                    // 绕序：从 +Y 看是逆时针，Unity 默认正面朝 +Y
                    _quad.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
                    _quad.RecalculateNormals();
                    _quad.RecalculateBounds();
                }
                return _quad;
            }
        }

        static Material Unlit
        {
            get
            {
                if (_unlit != null) return _unlit;

                // 依次尝试多个 Unlit 着色器名（覆盖 Unity 6 / URP 17 不同版本与回退）
                string[] candidates =
                {
                    "Universal Render Pipeline/Unlit", // URP 标准
                    "URP/Unlit",                       // 某些自定义 URP 包
                    "Unlit/Color",                     // Built-in（URP 工程下也能找到）
                    "Sprites/Default",                 // 最后兜底（2D 模板下也能找到）
                };
                foreach (var name in candidates)
                {
                    var s = Shader.Find(name);
                    if (s != null)
                    {
                        _unlit = new Material(s) { name = "GreyboxUnlit", hideFlags = HideFlags.HideAndDontSave };
                        break;
                    }
                }
                if (_unlit == null)
                    Debug.LogError("[GreyboxSprite] ✗ 找不到任何 Unlit 着色器！MeshRenderer 将不显示颜色。");
                return _unlit;
            }
        }

        public static void Attach(GameObject go, Color color, Vector2 worldSize, int sortingOrder)
        {
            var mf = go.AddComponent<MeshFilter>();
            mf.mesh = Quad;
            var mr = go.AddComponent<MeshRenderer>();
            // 复制 Unlit 母材质，避免所有灰盒共享同一实例（颜色相互覆盖）
            var mat = new Material(Unlit) { name = $"Greybox_{color}" };
            // 兼容 URP（_BaseColor）和 Built-in（_Color）
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mat.color = color;
            mr.material = mat;
            // 灰盒阶段关掉投影：免得 URP 默认方向光在网格上投出方向不明的暗影误导排版
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            // 局部缩放：X 沿 worldSize.x，Y=1 保持薄板，Z 沿 worldSize.y
            go.transform.localScale = new Vector3(worldSize.x, 1f, worldSize.y);
        }
    }
}
