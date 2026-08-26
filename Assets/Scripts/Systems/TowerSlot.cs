using UnityEngine;

namespace EmberWatch
{
    /// <summary>
    /// 预置塔基（场景物件）。第 1 步只做视觉占位（灰方块 = 未点亮）；
    /// 第 2 步接入"选中塔基 + 点亮 → BuildSystem.TryPlace → 塔实例化"。
    /// </summary>
    public class TowerSlot : MonoBehaviour
    {
        public bool isOccupied;        // 放塔后置 true，阻止重复建造
        public Vector2 slotPosition;   // XZ 平面，便于 UI 显示 / 网格对齐
        MeshRenderer _mr;

        void Start()
        {
            slotPosition = new Vector2(transform.position.x, transform.position.z);
            // 与现有灰盒一致：MeshRenderer + URP Unlit（依赖 EmberWatchSetup 已切到 3D 渲染器）
            if (GetComponent<MeshRenderer>() == null)
            {
                var mesh = new GameObject("SlotMesh");
                mesh.transform.SetParent(transform, false);
                GreyboxSprite.Attach(mesh, new Color(0.45f, 0.45f, 0.45f), new Vector2(1.6f, 1.6f), 5);
                _mr = mesh.GetComponent<MeshRenderer>();
            }
            else
            {
                _mr = GetComponent<MeshRenderer>();
            }
        }

        // P0-1：玩家在塔基放塔后点亮 → 换亮青色（已占用视觉锚；与玩家青橙边、营火橙区分）
        public void SetOccupied(TowerData t)
        {
            isOccupied = true;
            if (_mr != null)
            {
                var lit = new Color(0.30f, 0.70f, 0.95f);
                if (_mr.material.HasProperty("_BaseColor")) _mr.material.SetColor("_BaseColor", lit);
                if (_mr.material.HasProperty("_Color")) _mr.material.SetColor("_Color", lit);
                _mr.material.color = lit;
            }
        }
    }
}