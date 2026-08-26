# 余烬守望 (Ember Watch) · Unity 启动脚手架

动作生存塔防（白天搜刮 → 夜晚守塔御敌）的**白盒/Grey-Box 启动工程**。对应设计文档体系：

| 文档 | 文件 |
|------|------|
| 多关递进框架 | `荒野求生塔防_多关递进框架.md` |
| 美术需求规格书 | `余烬守望_美术需求规格书.md` |
| 设计美工审核 | `余烬守望_设计美工审核报告.md` |
| 系统设计补充 GDD | `余烬守望_系统设计补充GDD.md` |
| 数值平衡表 | `余烬守望_数值平衡表.md` |
| 美术约束补丁 | `余烬守望_美术约束补丁.md` |

---

## 0. 如何打开本工程（1 分钟，标准做法）
> Unity 工程的 `ProjectSettings/` 由 Unity 自身生成，不能纯手写（本仓库只含 Assets 脚本）。标准做法：先在 Hub 创建一个 **Unity 6 + 2D (URP)** 模板工程作为壳，再把我的 `Assets/` 合进去。

1. **Unity Hub** → **新建项目** → 模板选 **2D (URP)** → 命名 `EmberWatch` → 选个目录（桌面即可）→ **创建**。
2. 等 Unity 首次打开新工程并完成包解析（URP/Input/2D Sprite 等），然后 **关闭 Unity**。
3. 把我交付的 `EmberWatch/Assets/` **整个文件夹复制/合并** 到你刚创建的工程目录下的 `Assets/`（覆盖或合并皆可，脚本不会与模板冲突）。
   - 同步把我提供的 `EmberWatch/Packages/manifest.json` 覆盖新工程的 `Packages/manifest.json`（确保 URP 2D 包版本一致，可选）。
4. **Unity Hub** → 打开那个新建的 `EmberWatch` 工程 → 等包重新解析 → 进入场景。

打开后见下节「如何运行」。

---

## 1. 如何运行
1. 直接 **Play**。`GameManager` 用了 `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]` 做运行时自举：场景里没挂 GameManager 也会自动建一个（名叫 `GameManager (Auto)`），自动创建/重配置一台**俯视正交相机**（看向 XZ 战场）、生成可见占位体（地面/路径带/橙色营火核心/青色玩家方块），并在缺 HUD 时自动建一个 Canvas 文本。**即便场景里一个物体都没有，也能「按 Play 就看见」**。
2. 直接 **Play**。`GameManager` 已内置「灰盒自举」：自动创建/重配置一台**俯视正交相机**（看向 XZ 战场）、生成可见占位体（地面/路径带/橙色营火核心/青色玩家方块），并在缺 HUD 时自动建一个 Canvas 文本。即便场景里只有一个挂了 GameManager 的空物体，也能「按 Play 就看见」。
   - 若 `GameManager.level` 留空，会自动用 `LevelConfigFactory.BuildL1()` 生成示例 L1：灰盒精灵敌人沿直线路径走向核心。
3. 操作：**WASD** 移动，**鼠标左键** 近战范围攻击。可观察「白天→黄昏→夜晚波次→胜/败」完整循环。

> 自动自举仅为快速验证。正式开发请在场景正确接线（把 ResourceSystem / BuildSystem / WaveManager / PlayerController / UIManager 拖入 GameManager 对应槽，coreTransform 拖营火锚点物体）。

> **黑屏 / 无画面排查（关键）**：本工程由「2D (URP)」模板创建，活动渲染器是 **Renderer2D**。它有两条坑 —— (a) **不绘制 3D 的 `MeshRenderer`**（任何材质都被整段跳过）；(b) 早期试过的 `SpriteRenderer` 在实测中也不稳定绘制（无 `Light2D` 时受光材质渲成纯黑）。因此我们走了两条保险：
> 1. **自动切到 3D 的 Universal Renderer**。`Assets/Editor/EmberWatchSetup.cs` 用 `[InitializeOnLoad]` 在每次编译后检测：若当前 URP Asset 的渲染器列表为空、或含 null 引用（会报 `Default Renderer is missing`）、或是 2D 的 `Renderer2DData`，就自动删除坏资产并重建——调用 URP 官方内部方法 `CreateRendererAsset` 把 3D 渲染器数据**落盘**为 `Assets/Settings/EmberWatch3DRenderer.asset`，再交给官方公开工厂 `UniversalRenderPipelineAsset.Create(rendererData)` 接进新 URP Asset，指派到 Graphics/Quality。注意：早期版本用 `CreateInstance<UniversalRendererData>()` 直接塞进列表再保存，渲染器没有自己的资产文件会被序列化成 null 引用（仍是 `Default Renderer is missing`）——现已改用官方「先落盘再引用」的做法。也可手动菜单 **Tools → EmberWatch → Switch to 3D URP Renderer** 触发。
> 2. **灰盒用 XZ 平躺四边形网格 + `MeshRenderer` + URP Unlit 材质**（`GreyboxSprite`），在 3D 渲染器下必定可见；并额外挂 **`GreyboxGUI`（IMGUI 兜底）**，用 `OnGUI` 画彩色矩形，**完全绕开 URP 渲染器**，保证「按 Play 必可见」。确认 3D URP 正常后，可在 `GameManager.Start` 末尾删掉 `AddComponent<GreyboxGUI>()` 几行，让 MeshRenderer 接管更精细的画面。
>
> 若仍看不到，按顺序检查 —— ① 场景里是否有挂了 `GameManager` 的 GameObject（自举会帮你建相机，但 GameManager 本身需要你挂）；② Console 是否有脚本编译报错（`Arial.ttf` 字体名已换为 `LegacyRuntime.ttf`，否则 `UIManager` 抛异常会中断 `StartLevel`）；③ `[EmberWatch]` 开头的诊断日志里渲染器类型是否为 `UniversalRendererData`（3D）而非 `Renderer2DData`（2D）；④ 若日志出现 `[EmberWatch] 反射字段失败`，说明 URP 版本不兼容 —— 手动在 Project 选中 `EmberWatch3DURP.asset`，于 Inspector 点 **Add Renderer** → 选 **Universal Renderer Data** 即可。正常应能看到深色地面 + 棕色路径带 + 橙色营火 + 青色玩家方块 + 夜晚灰/绿敌人。

---

## 2. 目录结构
```
EmberWatch/Assets/Scripts/
├─ Core/GameManager.cs          # 阶段状态机（Dawn→Day→Dusk→Night→Victory/Defeat）
├─ Data/
│  ├─ ResourceType.cs           # 5 种资源枚举
│  ├─ EnemyData.cs              # 敌种 ScriptableObject
│  ├─ TowerData.cs              # 塔/建筑 ScriptableObject（含 BuildTier 夜间限制）
│  ├─ WaveData.cs               # Wave / SpawnGroup
│  ├─ LevelConfig.cs            # 每关 = 一个 LevelConfig（数据驱动）
│  └─ LevelConfigFactory.cs     # L1 示例工厂（开箱即跑）
├─ Systems/
│  ├─ ResourceSystem.cs         # 经济库存（§3）
│  ├─ BuildSystem.cs            # 建造（实现 D1：夜里 ×2 + 专注值闸门）
│  ├─ WaveManager.cs            # 波次生成（沿 pathA/pathB）
│  ├─ Enemy.cs                  # 路径寻敌 + 突破核心
│  ├─ TowerBase.cs              # 塔锁定射击
│  └─ PlayerController.cs       # 移动 + 近战
└─ UI/UIManager.cs              # HUD 骨架
```

---

## 3. L1 示例参数（来自设计文档）
- 阶段时长（**灰盒快进版**，便于快速验证夜晚波次）：白天 12s / 黄昏 10s / 夜晚 60s。正式数值见《数值平衡表》：白天 180s / 黄昏 25s / 夜晚 240s（`[PLACEHOLDER]`）
- 起始资源：木60 石30 纤36 食24 铁12
- 路径 A：`(0,40)→(0,30)→(0,20)→(0,10)→(0,2)`，核心在原点
- 波次：W1 野狼×4 → W2 野狼×6+腐尸×2 → W3 腐尸×8
- 夜间建造：允许，×2 花费，专注值 3 次/夜

---

## 4. 已实现的 D1 规则
`BuildSystem.CanBuild / CurrentCost`：
- 白天：标准造价，自由建造。
- 夜晚：仅 Basic 级（墙/陷阱）可「修复/补建」，`×nightBuildCostMultiplier(2)` 且消耗专注值（每夜 3 次）；Advanced（高级塔/对空/核心）夜间禁建。

---

## 5. 已知占位 / 待接入（下一步）
- **寻路**：当前为直线路点，未做 A\* / NavMesh；多路径汇合、地形改速（L3 泥沼）待接入。
- **环境系统**：L5 严寒掉血、L3 泥沼减速的 `EnvironmentSystem` 未实现（PlayerController 已预留钩子）。
- **塔射击**：即时伤害，无弹道/特效；后续替换为抛射物。
- **美术**：全为 Primitive 占位，按《美术需求规格书》+《美术约束补丁》替换（PPU=64、色盲双编码、玩家青橙边）。
- **数值**：所有 `[PLACEHOLDER]` 需首轮 playtest 回填《数值平衡表》。

---

## 6. 推荐下一步
1. 跑通 L1 白盒，验证「白天搜刮→夜晚守塔」手感。
2. 接入 `EnvironmentSystem` 验证 L3 地形机制（泥沼减速数值调参）。
3. 用 A* Pathfinding Project 替换直线路点，支持多路径与阻挡。
4. 按美术规格书替换占位体，进入着装阶段。
