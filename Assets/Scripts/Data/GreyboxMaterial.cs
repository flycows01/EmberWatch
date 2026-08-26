using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// 灰盒占位体专用材质：使用 URP Unlit（或回退 Unlit/Color）。
    /// 关键点：本项目是「2D (URP)」模板，活动渲染器是 Renderer2D，它不会用 3D 方向光去照亮
    /// 普通 Lit 材质的 3D MeshRenderer，导致灰盒在深色背景下渲染「发黑、看不见」。
    /// Unlit 材质直接输出颜色，不依赖任何光照，在 2D / 3D 渲染器下都必定可见。
    /// </summary>
    public static class GreyboxMaterial
    {
        public static Material Make(Color c)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (sh == null) return null;
            var m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }
    }
}
