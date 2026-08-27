# 余烬守望 (Ember Watch) · 架构与 ADR（Phase 3 技术搭建收尾）

- **文档版本**：v1.0（ENG-P3-1 交付）
- **作者**：程基岩（engineering-lead）
- **对应任务**：ENG-P3-1（P0）｜ 锁定决策：Unity 6 + 2D URP、移动端优先（PC 副路径）、评审强度 full
- **范围**：修复编译阻断 B1、闭合核心循环四动词（G1–G4）、移动端输入架构、配套 ADR 与评审清单。

---

## 1. 架构总览（Phase 3 收尾后）

```
┌────────────────────────────────────────────────────────────────┐
│  GameManager（状态机 · 编排者 · 输入快照仲裁）                  │
│   - [DefaultExecutionOrder(-100)] 保证每帧先 PollFrame 再派发   │
│   - 持有 IInputProvider（按平台选 KeyboardMouse / Touch）        │
│   - 持有 buildController / buildSystem / waveManager / resources │
└───────┬───────────────────────────────────────────┬────────────┘
        │ 输入边界                                    │ 系统边界
        ▼                                            ▼
┌──────────────────────┐                  ┌──────────────────────────┐
│ IInputProvider        │                  │ BuildSystem（D1 造价/夜间）│
│  ├ KeyboardMouseInput │                  │ ResourceSystem（库存）     │
│  └ TouchInput         │                  │ WaveManager（波次）        │
└──────────┬───────────┘                  │ BlockerRegistry（G4 占位） │
           │ PollFrame 快照               └──────────────────────────┘
           ▼
┌──────────────────────┐   ┌────────────────────┐   ┌────────────────────┐
│ PlayerController      │   │ BuildController     │   │ Enemy              │
│  - 移动/近战(攻击)    │   │  - 模式/选塔/放置   │   │  - G3 接触攻玩家    │
│  - G2 采集 Gather     │   │  - 吸附 TowerSlot   │   │  - G4 局部避障      │
└──────────────────────┘   └─────────┬──────────┘   └────────────────────┘
                                      ▼
                           TowerSlot.SetOccupied / TowerBase(箭塔·墙·陷阱)

UIManager：HUD + 触控友好快捷栏（建造/选塔/采集按钮，双端冗余）
```

**分层原则**（与角色规范一致）：
- *数据驱动*：TowerData / LevelConfig / ResourceNodeSpec 全部 ScriptableObject + 工厂程序化生成，无手动资产依赖。
- *玩法不持有平台细节*：PlayerController / BuildController / Enemy 只读 `IInputProvider` 快照，完全不出现 `Input.GetKey/Touch` 设备分支。
- *服务端/权威在 GameManager*：失败态、核心 HP、夜间闸门由 GameManager 统一裁决（D3 / D1）。

---

## 2. ADR-001：输入抽象层（IInputProvider）

- **状态**：Accepted
- **决策日期**：2026-08-26

### 上下文
锁定决策要求「移动端优先、PC 副路径」。原 `PlayerController.Update` 直接 `Input.GetAxis / GetMouseButtonDown`，`GameManager` 仅用 `isBuildMode` 布尔位做建造态，无任何输入抽象。这导致：
1. 移动端触控无法接入（无虚拟摇杆/点按语义）；
2. 建造/采集/选塔的输入分散在多处，难统一做「双端一致」；
3. 多消费者（玩家移动、攻击、建造放置）在同一帧各自读 `Input`，边沿事件可能被重复/漏消费。

### 备选方案
| 方案 | 优点 | 缺点 |
|------|------|------|
| A. 直接 `Input` + 移动端用 `Input.touches` 散落各处 | 改动最小 | 设备分支侵入玩法；不可测试；双端易漂移 |
| B. **（采纳）`IInputProvider` 接口 + 两套实现 + 每帧快照** | 玩法与设备解耦；可单元测试；双端共用玩法代码；PC/移动一键切换 | 多一层抽象；需保证快照时序 |
| C. 引入 Unity 新 Input System + InputActionAsset | 官方标准、可可视化配置 | 与现有 `com.unity.ugui`/legacy `Input` 混用需重写 PlayerController；Phase 3 时间不足，且需 design 先定输入规格 |

### 决定
采用 **方案 B**：
- 定义 `IInputProvider`（`Core/IInputProvider.cs`），暴露 `MoveAxis / BuildTogglePressed / TowerSelectPressed / PlacePressed / InteractPressed / AttackPressed / PointerWorld`，并要求消费者**每帧开始时调用一次 `PollFrame()`** 快照边沿事件。
- `GameManager`（执行序 `-100`）在 `Update` 顶部调用 `input.PollFrame()`，使同帧内所有消费者读到一致快照。
- 两套实现：`KeyboardMouseInput`（WASD/方向键、B 切换、1-9 选塔、左键放置/攻击、E 采集、屏幕射线投影到 y=0 平面）、`TouchInput`（左半屏拖拽=虚拟摇杆、右半屏点按=上下文动作、UI 按钮驱动模式/选塔/采集）。
- 平台选择：`Application.isMobilePlatform ? TouchInput : KeyboardMouseInput`。PC 路径为「按 Play 即编译可跑」的保底。
- 兜底：若 `GameManager.Instance.input == null`，`PlayerController` 回退直读 `Input`，保证未接线也不崩。

### 后果
- **正面**：四动词（移动/攻击/建造/采集）与平台解耦；后续 design 只需调输入映射，不动玩法；PC 与移动端共享同一套 `BuildController`/`PlayerController`。
- **负面/风险**：`TouchInput` 为屏幕分区启发式占位（非最终手感），正式需配合 design 的输入规格与美术做 OnScreenControl/双摇杆精修——已在阻塞项标注。
- **时序约束**：`GameManager` 必须保持执行序 `-100`（或至少早于消费者），否则快照可能滞后一帧。已落 `[DefaultExecutionOrder(-100)]`。

---

## 3. ADR-002：渲染管线 3D URP 切换（黑屏修复）

- **状态**：Accepted（既有，本文补录为 ADR 以固化决策）
- **决策日期**：早于 Phase 3（EmberWatchSetup 已实现），本次归档。

### 上下文
工程由「2D (URP)」模板创建，默认活动渲染器为 `Renderer2DData`，**不绘制 3D 的 MeshRenderer**（俯视 3D 玩法的标准对象），导致场景整片黑屏。灰盒占位体（`GreyboxSprite` 用 MeshRenderer + URP Unlit）因此不可见。

### 备选方案
| 方案 | 说明 |
|------|------|
| A. 全改用 2D Sprite 渲染 | 与「俯视 3D 玩法」的长期方向冲突，且会让后续 3D 美术返工 |
| B. **（采纳）编译后自动把渲染器切到 3D `UniversalRendererData`** | 沿用 `EmberWatchSetup` 的 `[InitializeOnLoad]` 检测 + 官方 `CreateRendererAsset` 反射落盘 + `UniversalRenderPipelineAsset.Create` |

### 决定
- `Assets/Editor/EmberWatchSetup.cs`：编译后自动检测，若渲染器列表为空 / 含 null 引用 / 是 `Renderer2DData`，则用 URP 官方内部 `CreateRendererAsset` 创建**已落盘**的 3D 渲染器数据，再用公开工厂接入新 URP 资产，指派到 `GraphicsSettings` + `QualitySettings`。
- 保留 `GreyboxCanvas`（UGUI Image 按世界坐标投影）作为兜底渲染，叠加在 `GreyboxSprite`（MeshRenderer）之上，确保即便渲染器判断异常也能看到战场。
- HUD Canvas 的 `sortingOrder` 已上浮到 `1000`（见 §5 评审清单第 7 条），使 HUD 与建造快捷栏始终可见可点，不被灰盒 UGUI 层（sortingOrder=100）覆盖。

### 后果
- **正面**：解决了黑屏根因，灰盒「按 Play 即见」；与 Unity 6 + URP 17.5 兼容。
- **负面/风险**：依赖 URP 内部反射方法（版本耦合）。升级 URP 大版本时需回归验证 `m_RendererDataList` 字段与 `CreateRendererAsset` 签名（已在 `EmberWatchSetup` 注释中标注）。

---

## 4. ADR-003（补录）：G4「墙=阻挡」占位策略与防卡死安全网

- **状态**：Accepted（占位，待 design-strategist G4 规格回传后由主理人协调精修）

### 上下文
审计发现 G4：木桩墙=无效建筑（敌人直线路点移动、无视碰撞）。设计 pillar「布防=策略」塌半边。但墙 HP、敌-墙交互、墙是否可被破坏等规格（S2-2/S2-4）尚未由 design 锁定。

### 决定
**不砍墙**，采用低风险的占位方案保住「布防有代价」的可玩性：
- 墙体（`TowerData.isBlocker`）放置时注册到 `BlockerRegistry`（位置+半径）；
- `Enemy` 改用「直线路点 + 局部避障转向」绕开阻挡（boids 式 push-away + 前向偏置），而非纯直线；
- **安全网**：敌人若对核心距离长时间（5s）无进展，则忽略阻挡强制突进，避免被墙永久卡死导致夜晚无法结束（否则关卡挂起、无法验证胜负）。

### 后果
- 占位实现可演示「墙能挡、能绕」，但**非 A\* 寻路**；完全封死唯一通道时敌人会穿墙（安全网生效）。
- 真正方案（A\* / NavMesh、墙 HP、敌-墙战斗）依赖 design G4/S2-2 规格，列入阻塞项。

---

## 5. 架构评审清单（Control Manifest · 可立即执行的一页规则）

> 评审强度 = full。以下规则为 Phase 3 收尾的硬门禁，任何改动若违反即打回。

1. **编译门**：工程必须能在 Unity 6（6000.5.9f1）按 Play 编译通过；禁止使用 `FindObjectsOfType` 旧 API（用 `FindObjectsByType<T>`）；确认 `BuildController` 类已存在且被 `GameManager` 引用。
2. **输入时序**：`GameManager` 保持 `[DefaultExecutionOrder(-100)]`；任何新增「每帧读输入」的消费者不得早于 `input.PollFrame()` 执行；边沿事件（按下类）只允许在 `PollFrame` 内采样一次。
3. **平台无关**：`PlayerController` / `BuildController` / `Enemy` 中**禁止**出现 `Input.GetKey/GetMouseButton/Touch` 等设备分支；一律经 `GameManager.Instance.input`。
4. **建造闭环**：放置必须经 `BuildSystem.TryPlace` → 成功则 `TowerSlot.SetOccupied`（吸附）或自由网格落点；墙类（isBlocker）放置须 `BlockerRegistry.Add`。`buildableTowers` 必须由 `LevelConfigFactory.BuildL1` 用 `MakeTower` 填充（箭塔/木桩墙/陷阱三件套），不得为空。
5. **核心循环四动词**：G1 建造闭环、G2 采集（玩家走近 + E/采集按钮 → `ResourceSystem.Add`）、G3 敌人接触攻击玩家（`PlayerController.TakeDamage` → D3 失败态）、G4 墙占位阻挡 —— 缺一不可，且均有灰盒可玩路径。
6. **数值纪律**：所有塔/敌/核心数值维持 `[PLACEHOLDER]` 标注；禁止引入无 rationale 的 magic number；经济平衡以 design 数值平衡表为唯一真值源。
7. **UI 层序**：HUD Canvas `sortingOrder = 1000`，保证建造快捷栏/采集按钮在灰盒 UGUI 层（100）之上可见可点；新增 UI 不得破坏该层级。
8. **渲染管线**：保持 `EmberWatchSetup` 的 3D URP 自动切换；新增视觉对象优先 `GreyboxSprite`（MeshRenderer + URP Unlit），避免再次触发 2D 渲染器黑屏。
9. **失败态权威**：核心 HP≤0 与玩家 HP≤0 均经 `GameManager` 裁决进入 `Defeat`；玩法对象不得自行 `SceneManager.LoadScene` 或绕过状态机。
10. **可测试性**：关键逻辑（输入映射、造价校验、采集、避障）应可脱离 Unity 运行时单测；新加玩法先写测试再实现（验证驱动）。

---

## 6. 交付代码清单（ENG-P3-1）

**新增**
- `Assets/Scripts/Core/IInputProvider.cs` — 输入抽象接口
- `Assets/Scripts/Systems/KeyboardMouseInput.cs` — PC 键鼠实现
- `Assets/Scripts/Systems/TouchInput.cs` — 移动端触控实现（占位/可接入）
- `Assets/Scripts/Systems/BuildController.cs` — 建造闭环（B1/G1 修复）
- `Assets/Scripts/Systems/BlockerRegistry.cs` — G4 阻挡注册表（占位）

**修改**
- `Core/GameManager.cs` — 接入 `IInputProvider`、`[DefaultExecutionOrder(-100)]`、`PollFrame`、EventSystem 自举、`BlockerRegistry.Clear`
- `Systems/PlayerController.cs` — 改用输入抽象 + G2 采集 `GatherNearest`
- `Systems/Enemy.cs` — G3 接触攻玩家 + G4 局部避障 + 防卡死安全网
- `Systems/ResourceNode.cs` — `Gather()` 产出资源
- `Systems/TowerBase.cs` — 陷阱 AoE 占位分支
- `Data/TowerData.cs` — `isBlocker / blockRadius / isTrap` 字段
- `Data/LevelConfigFactory.cs` — `MakeTower` 扩展 + `buildableTowers` 三件套填充 + `RA` 助手
- `UI/UIManager.cs` — 触控友好快捷栏（建造/选塔/采集按钮）+ 选中高亮 + HUD 层序 1000

---

## 7. 阻塞项 / 待 design 回传（Handoff）

1. **G4 墙阻挡规格（design-strategist）**：墙 HP、敌-墙交互、墙可否被破坏、真正寻路（A\*/NavMesh）均未锁定。当前为占位实现（ADR-003），**建议保留墙、不要砍**，待规格回传由主理人协调精修。
2. **S2-1 敌人攻击行为规格（design-strategist）**：敌人攻击谁（玩家/塔/核心）、射程/频率/前摇结算方式未定。当前 G3 为「接触即按 telegraph 结算」的占位，需在规格回传后校准 `ContactRange / AttackInterval` 与是否追打玩家。
3. **S2-2 建筑 HP / 修复系统**：D1「夜间修复」语义依赖建筑 HP 定义，当前 `BuildSystem` 只能新建不能修复受损建筑；需 design 补建筑 HP 模型后再实现修复闭环。
4. **S2-4 陷阱机制**：陷阱当前为「范围 AoE 伤害」占位；减速/定身/触发方式/时长需 design 规格回填（数值平衡表 C）。
5. **移动端手感**：`TouchInput` 为屏幕分区启发式占位，正式虚拟摇杆/双摇杆/按钮皮肤需配合 design 输入规格与美术资源落地（OnScreenControl prefab）。

> 以上均不影响「PC 端按 Play 编译可跑、L1 核心循环可玩」的 Phase 3 验收；属于 full 评审下留给 design 并行的规格依赖，非工程阻断。
