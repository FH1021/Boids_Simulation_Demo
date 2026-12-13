# Boids_Simulation_Demo
一个基于 Boids 模型的三维群体行为动画模拟，使用 Unity 2022.3.62f1c1 开发，可直接运行于 Windows x64 平台。鸟群在三维空间中遵循经典群集规则运动，并支持鼠标屏幕空间交互与自由视角旋转。

---

## 一、功能特性

### 核心模拟
- **分离（Separation）**：个体间距离过近时相互排斥，避免碰撞
- **对齐（Alignment）**：个体趋向于与邻居保持相近的飞行方向
- **聚合（Cohesion）**：个体趋向于向邻居群组的中心靠拢
- **球形软边界**：超出活动半径后逐渐施加向心力，并在到达硬边界时反弹
- **旋涡扰动 + 噪声漂移**：让群体运动更自然、不呆板
- **轨迹拖尾**：每个个体带有渐隐的彩色尾迹

### 交互与表现
- **屏幕空间力场**：按鼠标到个体在画面上的**像素距离**判定影响范围，彻底解决三维深度导致"鼠标够不着鸟群"的问题
- **跟随鼠标的影响圆环**：红色圆环表示驱散，绿色表示聚拢，半径随分辨率自适应
- **右键拖动旋转视角**：手动控制环绕角度与俯仰，松开后恢复自动环绕
- **自动环绕相机**：带轻微上下浮动的持续环绕镜头
- **中文信息面板**：实时显示个体数、帧率、当前状态与操作提示

---

## 二、操作说明

| 操作 | 效果 |
|------|------|
| 鼠标移动 | 驱散力场圆环范围内的鸟群（红色圆环） |
| 按住鼠标左键 | 切换为聚拢力场（绿色圆环），吸引鸟群 |
| 按住鼠标右键拖动 | 旋转视角，松开后恢复自动环绕 |
| 空格 | 暂停 / 继续模拟 |
| R | 重置鸟群（重新随机布阵，**不改变个体数量**） |
| ↑ / ↓ | 增加 / 减少 20 个个体（范围 20–500） |

> 注：R 键只重新布阵鸟群并重置随机数种子，个体数量会保持当前值，这是设计行为。

---

## 三、目录结构

```
BoidsSimulation/
├── Assets/
│   ├── Scripts/
│   │   ├── BoidFlock.cs          # 核心：Boids 规则、交互、渲染、UI
│   │   └── BoidCameraRig.cs      # 相机自动环绕与右键旋转
│   ├── Editor/
│   │   └── BoidsBuild.cs         # 命令行构建入口，生成场景与材质
│   ├── Materials/                # 构建时生成的材质资源（*.mat）
│   └── Scenes/
│       └── BoidsScene.unity      # 构建时自动生成的演示场景
├── Build/                        # 完整可执行程序目录
│   ├── BoidsSimulation.exe
│   ├── BoidsSimulation_Data/
│   ├── UnityPlayer.dll
│   └── MonoBleedingEdge/
├── BoidsSimulation_Windows_x64.zip    # 分发压缩包（含完整 Build 目录）
├── Boids_Simulation_Demo_Full.mp4      # 34 秒全功能演示视频
├── Boids_Simulation_Demo_Full_Poster.png
├── Boids_Simulation_Demo_20s.mp4       # 早期 20 秒群集演示视频
└── README.md
```

---

## 四、源码说明

### `Assets/Scripts/BoidFlock.cs`（核心）
- `InitializeFlock()`：按数量随机生成个体位置、速度与拖尾渲染器
- `Simulate(dt)`：遍历个体计算三条 Boids 规则、边界力、鼠标力场、旋涡与噪声
- `UpdatePredator()` / `UpdateFieldVisual()`：读取鼠标屏幕坐标，将力场圆环投影到合适的三维深度
- `CreateSharedResources()`：优先使用序列化材质资源，找不到时才回退到运行时创建着色器
- `OnGUI()`：绘制左上角中文信息面板

### `Assets/Scripts/BoidCameraRig.cs`
- 自动环绕：按 `orbitSpeed` 持续改变方位角，带正弦浮动高度
- 右键拖动：读取 `Mouse X/Y` 轴修正偏航与俯仰，并暂停自动环绕

### `Assets/Editor/BoidsBuild.cs`
- `Build()`：命令行构建入口，配置 PlayerSettings 并调用 `BuildPipeline.BuildPlayer`
- `PrepareScene()`：用代码创建相机、灯光、场景与参数
- `AssignMaterials()`：在编辑器阶段生成并绑定材质资源，避免 Player 中 `Shader.Find` 被裁剪导致黑屏

---

## 五、运行方式

**不要单独复制 exe**。Unity 程序需要同目录的配套文件才能运行。

- 直接运行：`Build/BoidsSimulation.exe`
- 分发他人：解压 `BoidsSimulation_Windows_x64.zip` 后运行其中的 exe，或用 ZIP 覆盖整个旧 `Build` 文件夹

