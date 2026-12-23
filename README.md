# TowerDefend-Demo

基于 **Siki学院** Unity 塔防课程学习完成，并在此基础上进行了代码重构、性能优化与功能扩展的 3D 塔防演示 Demo。

## 项目简介

- **引擎版本**：Unity `6000.3.21f1`（C# / uGUI / TextMesh Pro）
- **核心场景**：
  - `Assets/Scenes/Start.unity`：主界面场景
  - `Assets/Scenes/SampleScene.unity`：关卡战斗场景
- **项目定位**：学习与技术演示 Demo

## 核心功能

- **三种炮塔与升级/出售**
  - 标准炮塔（Standard Turret）、导弹炮塔（Missile Turret）、激光炮塔（Laser Turret）
  - 炮塔仅旋转头部部件瞄准目标，底座保持固定
  - 点击已建造地块弹出世界空间管理面板，支持升级与出售（返还累计花费的 50%）
- **波次刷怪与结算**
  - 内置 4 波递进刷怪配置
  - 敌人到达终点时触发失败结算界面（`GameOver`），支持重新开始或返回主菜单
  - 全部 4 波敌人清除后暂停游戏并弹出 **「恭喜通关」** 结算面板，点击 **「MENU」** 返回主界面
- **经济与反馈**
  - 建造与升级消耗金币，金币不足时触发金额文字闪烁动画
  - 敌人自带动态血条显示，命中、死亡与建造均配有粒子特效

## 优化与重构亮点

相较于基础课程实现，本项目重点加入了以下工程化优化：

### 1. 通用对象池（Object Pool）
- 新增 `Assets/Scripts/ObjectPoolManager.cs`（场景级自动创建单例，随场景切换自动清理，避免跨场景残留失效引用）。
- 定义 `IPoolable` 生命周期接口与 `PooledObject` 标记组件，防止重复回收并自动恢复预制体原始 `localScale`。
- **池化范围**：子弹（`Bullet`）、敌人（`enemy`）、爆炸/死亡/建造粒子特效（`PlayEffect`），以及激光命中持续特效（`Laser`）。
- 支持延迟回收令牌校验（防止对象被提前复用后被旧协程误回收）和 `Prewarm` 预热。

### 2. 观察者模式（Observer Pattern）
- 新增 `Assets/Scripts/GameEvents.cs` 强类型静态事件总线（基于 C# `event Action<...>`，零装箱、低 GC，无需手动挂载到场景）。
- **核心事件**：
  - 敌人生命周期：`OnEnemySpawned`、`OnEnemyDied`、`OnEnemyReachedGoal`、`OnEnemyDespawned`
  - 波次状态：`OnWaveStarted`、`OnWaveCleared`、`OnAllWavesCompleted`
  - 经济与状态：`OnMoneyChanged`、`OnMoneyInsufficient`、`OnGameOver`
- **解耦效果**：
  - 炮塔（`rigbody` / `Laser`）订阅 `OnEnemyDespawned`，解决对象池禁用敌人时不触发 `OnTriggerExit` 的问题。
  - 波次管理器（`GameManger`）通过事件实时维护存活敌人集合，替代每帧遍历子物体。
  - 结算界面（`GameOver` / `Victory`）与核心战斗逻辑完全解耦。

### 3. JSON 配置驱动敌人与波次数据
- 新增 `Assets/Resources/enemies.json` 与 `Assets/Scripts/EnemyDataConfig.cs`（使用 Unity 内置 `JsonUtility` + `Resources`，零第三方依赖）。
- 集中管理敌人属性（`maxHP`、`speed`）和波次参数（`enemyId`、`count`、`rate`、`enable`），修改 JSON 后无需改动场景或预制体即可生效。
- 当 JSON 缺失或解析失败时，自动回退到 Inspector 中的默认配置。

### 4. 体验与细节修复
- 修复主界面（`Start.unity`）按钮引用 `update.controller` 导致悬停/选中时缩放暴涨 6～9 倍的问题，改为在 `Menu.cs` 中使用 `UIButtonPulse` 做轻量相对缩放（悬停 `1.05x` / 按下 `0.975x`）。
- `Victory.cs` 采用动态系统字体渲染中文「恭喜通关」，避免静态 SDF 字体缺字方框问题，并加入 `GameOver.IsShown` 互斥校验防止结算面板重叠。
- 射线检测忽略 Trigger 碰撞体，防止已建造炮塔的射程球拦截地块点击。

## 目录结构

```text
Assets/
├── Resources/
│   └── enemies.json           # 敌人属性与四波刷怪 JSON 配置
├── Scenes/
│   ├── Start.unity            # 主界面场景
│   └── SampleScene.unity      # 关卡场景
├── prefab/                    # 敌人、炮塔、子弹、特效、地块预制体
├── animation/                 # UI 与按钮动画控制器
└── Scripts/
    ├── ObjectPoolManager.cs   # 通用对象池管理器与 IPoolable 接口
    ├── GameEvents.cs          # 观察者模式事件总线
    ├── EnemyDataConfig.cs     # JSON 配置数据模型与加载器
    ├── GameManger.cs          # 波次刷怪管理器
    ├── enemy.cs               # 敌人移动、受击、血条与回池
    ├── Bullet.cs              # 追踪子弹与命中特效回池
    ├── rigbody.cs             # 炮塔基类（瞄准、发弹、事件监听）
    ├── Laser.cs               # 激光炮塔子类
    ├── build.cs               # 建造与金币管理
    ├── Map.cs                 # 地块交互（建造/升级/出售）
    ├── UpdateUi.cs            # 炮塔升级/出售世界空间面板
    ├── GameOver.cs            # 失败结算界面
    ├── Victory.cs             # 通关结算界面（恭喜通关 + MENU）
    ├── Menu.cs                # 主界面逻辑与按钮缩放修正
    └── UIButtonPulse.cs       # 通用 uGUI 按钮相对缩放动效
```

## 运行方式

1. 使用 Unity Hub 打开本项目（推荐版本 **`6000.3.21f1`**）。
2. 确保 `File -> Build Settings` 中已加入以下两个场景：
   - `Assets/Scenes/Start.unity`
   - `Assets/Scenes/SampleScene.unity`
3. 打开 `Assets/Scenes/Start.unity` 并点击 **Play** 即可开始演示。
4. 如需调整敌人血量、移速或波次节奏，直接编辑 `Assets/Resources/enemies.json` 并保存即可。

## 素材与致谢

本项目基于 **Siki学院** 相关 Unity 塔防课程学习制作，在此基础上完成了代码重构与功能优化。  
**项目中使用的所有模型、贴图、特效、音效、字体等素材均来源于 Siki学院**，仅供个人学习、交流与技术演示使用，请勿用于商业用途。
