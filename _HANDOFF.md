# 交接文档 · Swipe Runner（roguelite 改造）

> 用途：换工作区 / 开新会话时，让新的 AI 会话在 1 分钟内恢复全部上下文。
> 用法：把本文件复制到新工程根目录，新会话第一句说「先读 `_HANDOFF.md`，然后继续做商店/抽卡 UI 精修与全流程实测」。
> 生成时间：2026-11-12（阶段 1~7 完成后更新）

---

## 一、工程概况

| 项 | 值 |
|---|---|
| Unity | 6000.3.15f1，URP |
| 目录结构 | `Assets/KrolStudio/SwipeGunner/`（游戏）、`Assets/KrolStudio/Plugins/`（Zenject / UniTask / DOTween / GoogleMobileAds） |
| 依赖注入 | Zenject：`Resources/ProjectContext.prefab`（全局容器）+ 每个场景一个 `SceneContext` |
| 异步 | UniTask |
| 入口场景 | `Bootstrap.unity` → 加载 `Level.unity` |
| 关键流程 | `InitGameplayState` → `LaunchState`（零件升级界面）→ `FireModeSelect` → `Tutorial` → `GameLoop` → `Win/Lose` |
| 场景重载 | **每次通关或失败都会 `sceneLoader.Load("Level")` 重载整个场景** |

### 关键认知（踩过的坑，别重复踩）

1. **场景级服务不跨关**：凡是需要跨关保留的状态（如本局 buff），必须放 ProjectContext 容器（`GameInstaller`），不能放 `GameplayInstaller`。
2. **玩家不是场景对象**：`PlayerContext` 由 `GameplayInstaller` 用 `FromComponentInNewPrefab` 懒实例化；敌人也是池化的。
3. **敌人没有刚体**：移动全靠状态机改 `transform.position`；攻击分两套（Chase 是代码直调，Attack 是动画事件）。
4. **UI 走 WindowService**：`WindowBase` + `WindowFactory` + `WindowType`；`Open(type, overlayPage)` 支持叠加，但 `Close()` 有栈行为，别滥用。
5. **数值和资产分离**：会随卡牌变的数值进 `BulletStats`（本局快照），粒子/材质这类资产留在 `ProjectileConfig`。**运行期绝不写 ScriptableObject**（见「已知坑」）。

---

## 二、当前已完成的功能

### 1. 子弹效果流水线（阶段 1）

`Projectile.HandleAttack` 只做两件事：扣直击伤害、把命中交给 `BulletEffects`。具体效果（爆炸/燃烧/冰冻）全在效果列表里。

| 文件（`Logic/Projectile/`） | 说明 |
|---|---|
| `BulletEffects/IBulletEffect.cs` | `void Apply(IHealth target, in BulletEffectContext context)` |
| `BulletEffects/BulletEffects.cs` | 统一入口 `ApplyShot` / `ApplyAll` + 效果注册表；单个效果抛异常只记日志 |
| `BulletEffects/BulletEffectContext.cs` | 只读结构体：`Config / Stats / Sender / HitPoint / HitDirection / DirectTarget / Damage / IsDirectHit` |
| `BulletEffects/ExplosionBulletEffect.cs` | 爆炸：直击额外倍率 + 范围衰减伤害 + 播特效 |
| `BulletEffects/BurnBulletEffect.cs` | 燃烧：转调 `BurnEffect` |
| `BulletEffects/FreezeBulletEffect.cs` | 冰冻：转调 `FreezeEffect` |

新增效果：写一个 `IBulletEffect` → 加进 `BulletEffects.Effects` 数组。调用点不用动。

> 名字别混：`Logic/ExplosionEffect/ExplosionEffect.cs` 是敌人死亡碎成零件的 MonoBehaviour，与子弹无关。

### 2. 范围伤害独立层 + 本局数值（阶段 3）

**范围伤害不再属于"爆炸"，而是独立的一层**：它只决定"一次命中作用于几个敌人"。

| 文件 | 说明 |
|---|---|
| `Logic/Projectile/BulletStats.cs` | 一局的数值快照（结构体）：`AoeRadius / ExplosionDirectExtra / ExplosionDamageMultiplier / ExplosionFalloff / BurnDps / BurnDuration / BurnTickInterval / FreezeDuration` |
| `Logic/Buff/IRunBuffService.cs` + `RunBuffService.cs` | 绑在 ProjectContext 的单例：`Stats`（当前快照）、`Reset()`（失败清零）、`Unlock / AddXxx`（卡牌用） |
| `Logic/Projectile/EnemyQuery.cs` | `FindInRadius(center, radius, results, seen)`：球形查询 + 按 `IHealth` 去重 + 过滤死亡 |
| `Logic/Projectile/ExplosionVfx.cs` | 只剩"在命中点播一次爆炸粒子"，按 `AoeRadius` 缩放（< 1m 时按 1m 播） |
| `Installers/GameInstaller.cs` | `BindInterfacesAndSelfTo<RunBuffService>()` |
| `States/GameplayStateMachine/LoseGameState.cs` | 失败 = run 结束：关卡回第 1 关、芯片清零、技能/数值/商店价格/抽卡记录全部重置，然后存档 |

当前数值（`SO_ProjectileConfig`）：范围 2m / 爆炸直击 +100%（合计 2 倍）/ 范围伤害 50% + 边缘衰减到 30% / 燃烧 10 dps × 3s，0.5s 一跳 / 冰冻 1.5s。

把 `aoeRadius` 设 0 = 单体 build：所有效果只作用于直击目标，爆炸变成"直击双倍"。

### 3. 子弹爆炸

`ExplosionBulletEffect` 两种结算：
- **直击目标**（`IsDirectHit`）：额外伤害 = `Damage × ExplosionDirectExtra`（默认 1 → 合计 2 倍），同时播一次爆炸特效；
- **范围波及**：`Damage × ExplosionDamageMultiplier × 距离衰减`，击退方向从命中点指向目标。

### 4. 子弹燃烧（DoT + 粒子）

| 文件 | 说明 |
|---|---|
| `Logic/Projectile/BurnEffect.cs` | 挂在敌人身上按 `BurnTickInterval` 跳伤；结束/死亡/回池时销毁并清理粒子；`IsBurnTick` 静态标志 |
| `EnemyHealth.cs` | 燃烧跳伤**不进** `EnemyHitState`（否则会反复打断，甚至卡死在受击状态） |

数值在施加时拷进组件，之后本局数值变化不影响已经点燃的目标。

### 5. 冰冻（阶段 2）

冻结 = **停状态机推进 + 动画速度归零 + 身体换成冰蓝材质**；解冻后「原地继续」（不重置行为、不回 Idle）。**没有粒子特效**，纯靠材质变色。

| 文件 | 改动 |
|---|---|
| `Logic/Projectile/FreezeEffect.cs` | 计时 / 刷新时长 / 换冰蓝材质 / 池回收解冻；组件**常驻**不自我销毁（避免 Destroy 延迟到帧末的竞态） |
| `Logic/DamageImpact/DamageFlashEffect.cs` | 新增 `SetPersistentMaterial / ClearPersistentMaterial`；优先级：命中闪白 > 持续材质（冰冻）> 原始材质 |
| `Enemy.cs` | `isFrozen` / `IsFrozen` / `SetFrozen(bool)`；`Update` 早退；`OnEnable` 兜底复位 |
| `IEnemyContext`（在 Enemy.cs 里） | 新增 `bool IsFrozen { get; }` |
| `EnemyAnimator.cs` | 新增 `SetSpeed(float)` |
| `EnemyHealth.cs` | HitState 条件加 `&& !enemyContext.IsFrozen` |
| `StaticAssets/Materials/M_EnemyFrozen.mat` | URP Lit、纯冰蓝 `(0.42, 0.80, 1)`、无贴图、`_Smoothness 0.85` + 微弱自发光 |

### 6. 关闭了 UMP 同意弹窗（开发期）

`Assets/.../Configs/SO_AdsConfig.asset`：`IsUMPEnabled: 0`、`DebugMode: 0`、`DebugGeography: 0`。
**上线前必须改回 `IsUMPEnabled: 1` 并关掉 DebugMode**（面向欧洲发行时的合规要求）。

### 7. 芯片（阶段 4）

局内货币，直接挂在 `WalletService` 上（新建 `CurrencyType.Chips = 2`），**存档自动生效**（`WalletsData` 会带着它一起序列化，不需要新 SaveKey）。

| 来源 | 数值 | 位置 |
|---|---|---|
| 普通怪击杀 | +1 | `SO_EnemyConfig.chipsPerKill` → `EnemyDamageImpact.OnDied` |
| 触手（精英）击杀 | +3 | `SO_TentacleConfig.chipsPerKill` → `TentacleDamageImpact.OnDied` |
| 通关底薪 | +40（奖励关 ×2） | `SO_RewardConfig.chipsPerLevelClear / rewardLevelInterval / rewardLevelChipsMultiplier` |

**关卡结算和关卡推进是分开的**：
- `WinGameState.Enter()` → `LevelRewardService.AwardLevelClear()`（用"刚打完的这一关"的编号判奖励关）；
- `CompleteWindow.OnEnable()` → `levelPlacer.IncrementLevelIndex()`。
两者顺序反了就会算错关号。

显示：`UI/HUD/TemporaryText.cs`（临时方案，商店 UI 做好后摘掉）。
已接好：`Prefabs/Windows/LaunchScreen.prefab` 里的 `TemporaryText` 对象（顶层、右上角，`currencyType = Chips`，`valueText` 指向自己的 TMP）。
注意 LaunchScreen 窗口是**缓存的**（`WindowService.createdWindows`，只 SetActive 开关），所以订阅写在 `OnEnable`/`OnDisable` 里，每次打开都会刷新当前值。

### 8. 解锁骨架（阶段 5a）

把"有没有技能"和"技能多强"拆成两层：

| 层 | 载体 | 谁改 |
|---|---|---|
| 有没有 | `BulletStats.UnlockedEffects`（位掩码，`1 << (int)BulletEffectId`） | 效果卡 → `RunBuffService.Unlock(id)` |
| 多强 | `BulletStats` 的数值字段 | 数值卡 → `RunBuffService.AddXxx()` |

`BulletEffectId`：`Aoe = 0, Explosion = 1, Burn = 2, Freeze = 3`。
每个效果第一行是 `if (!context.Stats.IsUnlocked(id)) return;`，第二行才是数值判断；`ApplyShot` 的范围查询也先看 `IsUnlocked(Aoe)`。

**调试开关**：`SO_ProjectileConfig.debugSkillMode`（三态，`DebugSkillMode`）
- `UseSaved`（**发布必须用这个**）→ 完全按存档走；
- `ForceAllLocked` → 强制纯子弹（忽略存档解锁位），用来验证开局/失败重置/从零构筑；
- `ForceAllUnlocked` → 强制全解锁，用来调手感或测技能组合；
- **调试模式不会写进存档**：`RunBuffService.UpdateProgress` 在调试模式下直接 return，所以随便切，真实进度不受污染。

### 9. 卡牌数据 + 商店逻辑（阶段 5b-1）

| 文件 | 作用 |
|---|---|
| `Logic/Buff/BuffCardDef.cs` | `BuffCardKind {Effect, Numeric, Debuff}`、`BuffStatKey`、`BuffStatModifier`（一条加算）、`BuffCardDef` |
| `Logic/Buff/BuffCardDatabase.cs` | 卡池 SO：`Cards` / `GetShopCards()` / `GetShopCardsExcludingEffects()` / `GetShopEffectCards()` / `GetEffectCards()` / `GetNumericCards()` / `GetDebuffCards()` |
| `Logic/Buff/ShopService.cs` | 只有商店：`GetPrice` / `Stock` / `RefreshStock` / `TryBuy` / `ResetPrices` |
| `Logic/Buff/BuffCardService.cs` | 卡牌应用层（商店/抽卡共用）：`IsOwned` / `Apply` / `GrantDuplicateChips` |
| `StaticAssets/Configs/SO_BuffCards.asset` | 22 张卡（4 效果 + 15 数值 + 3 debuff） |

规则（都是你定的）：
- 加成**全部加算**；数值卡和效果卡独立——没解锁时数值照样累加，解锁那一刻直接用累加后的值。
- 数值卡**可重复买**；**效果卡已拥有后商店里就买不了**（按钮置灰「已拥有」），`RefreshStock` 也不会再把它上架。
- 「重复效果卡折算 `duplicateChips`（150 芯片）」**只属于免费抽卡**（`FreeDrawService.Claim` → `BuffCardService.GrantDuplicateChips`）：抽到重复不能白发空卡。商店是纯买卖，不产芯片。
- 价格**按类别分开计数**：数值卡 `basePrice 200 + 60 × 数值卡购买次数`；效果卡 `600 + 200 × 效果卡购买次数`。
- debuff 用 `modifiers` 两条表达（收益 + 代价），例如「过载弹匣 = 燃烧 +10dps / 冰冻 −0.5s」。
- 失败 → `LoseGameState` 重置整个 run（关卡回 1、芯片清零、卡与数值清空、价格归零、抽卡记录清空）。

### 10. 商店面板（阶段 5b-2，粗糙版）

`Prefabs/Windows/LaunchScreen.prefab` 里新增了两个节点：

| 节点 | 说明 |
|---|---|
| `ShopButton` | 左上角入口，`onClick` 在 `LaunchScreen.OpenShop()` 里用代码注册 |
| `ShopPanel` | 默认 **inactive**，全屏半透明；`SetActive` 开关，**不进 WindowService 栈** |

`ShopPanel` 结构：`Title / Balance / CloseButton / Hint / PrevButton / NextButton / PageLabel / Card_0..2`；
`Balance` 上挂 `TemporaryText`（`currencyType = Chips`），会跟着钱包实时刷新。
每个 `Card_N` 是一个 `BuffCardView`（`Title / Description / Price / BuyButton`）。
`BuffCardView` 是**纯展示组件**：只画标题/描述/价格/按钮文字，点击把卡回调给宿主面板；
"买还是免费拿、能不能点"由 `ShopPanel` / `DrawPanel` 各自决定。它不认识价格和芯片。

**UI 布局规范（1080×1920，2026-11-12 统一）**：
- 两个面板共用：标题 `(0,-110)` 760×100 / 72pt；关闭按钮 `(-95,-105)` 100×100；三个卡槽 `x = -340/0/340`、`y = 30`、300×720；
- 商店额外：`Balance (0,-212)` 40pt 金色、`PageLabel (0,470)`、`Prev/Next (±330,440)`、`Hint (0,180)`、**`RerollButton` (top `0,-330`) 300×84**；
- 抽卡额外：`Message (0,-232)` 34pt；
- 卡槽内部（300×720）：标题 `-24` h60 38pt → **图标 `Icon` `-96` 150×150**（`Image`，`preserveAspect`，无 sprite 时自动隐藏）→ 描述 `-258` 272×220 24pt → 价格 `from bottom 170` 34pt → 按钮 `from bottom 54` 260×92；
  图标数据来自 `BuffCardDef.icon`（Sprite），在 `SO_BuffCards.asset` 里逐张填。
  **技能卡配色**：`BuffCardView` 按 `def.kind == Effect` 换色（标题紫 `0.80,0.62,1`、描述淡紫 `0.74,0.70,0.92`），
  数值卡/debuff 恢复 prefab 里的白/灰。颜色是 prefab 上的序列化字段，要调就改 prefab 上的 6 个 `BuffCardView`。
- 左上角按钮：`ShopButton (40,-40)`、`DrawButton (276,-40)`，都是 220×88、36pt；
- **所有 TMP 统一 `FredokaOne-Regular SDF`**（中文走 fallback SimHei）。
- 芯片 HUD：`TemporaryText` 在金币左侧 `(1,1) pivot(1,0.5) (-232,-65)`、25pt、青色、`prefix = "芯片 "`，与金币（`Money`，同上 25pt 白色）在同一水平线。

脚本：`UI/Shop/ShopPanel.cs`、`UI/Shop/DrawPanel.cs`、`UI/Shop/BuffCardView.cs`。

**买卡 / 抽卡是两套，互不影响**：
| | 数据源 | 价格 | 计入涨价 |
|---|---|---|---|
| 买卡（商店） | `ShopService.Stock`（每关按权重刷 9 张） | `basePrice + priceStep × 已购买次数` | ✅ |
| 抽卡（奖励关） | `FreeDrawService.DrawOptions(level, kind)`（分池：效果卡 / 数值卡） | 免费 | ❌（免费领取不计入涨价） |

- 商店 3 张一页，`PrevButton / NextButton / PageLabel` 翻页；
- **重抽**：`ShopPanel` 顶部「重抽 N」按钮 → `ShopService.TryReroll()`。价格 `100 + 100 × 重抽次数`（`RerollBasePrice / RerollPriceStep` 常量），**每次重抽涨 100**，`ResetPrices()`（失败 = 新一局）归零；次数存 `PlayerProgress.ShopRerolls`，退出游戏保留。
- 购买后 `RefreshAll()` 刷新当前页价格和可点性；
- 效果卡 `soldInShop = true`，但**不参与常规权重池**：`RefreshStock` 先按权重抽 9 张数值/debuff，再按 `SO_BuffCards.effectCardChance`（0.18）独立掷骰插 1 张效果卡。
  - 为什么不放进权重池：把效果卡塞进权重池时实测 **56%** 会出现（9 格抽 13 张，权重压不住）。独立掷骰才能真正控制稀有度。
  - 常规池现在有 18 张（15 数值 + 3 debuff），货架 9 格，所以权重开始真正生效：单卡出现率约 4%~61%，debuff 平均每次 1.2 张、19% 的商店一张 debuff 都没有。

**中文显示**：项目原有 TMP 字体（Rowdies 等）没有中文字形。
已加 `StaticAssets/Fonts/Chinese/SimHei SDF.asset`（Dynamic 模式）+ 挂到 `TMP Settings` 的全局 fallback。
⚠️ SimHei 是 Windows 系统字体，**不可随游戏分发**；上线前必须换成有授权的字体（思源黑体 / Noto Sans SC 等），换成同名的 TMP 资产即可，代码不用动。

`RunBuffService` 提供的卡牌 API：`Unlock / IsUnlocked`、`SetAoeRadius / AddAoeRadius`、`AddExplosionExtra / AddExplosionMultiplier`、`AddBurnDps / AddBurnDuration`、`AddFreezeDuration`。

技能**不进存档**（设计如此）：只在内存里跨关保留，失败/冷启动清零。

### 11. 免费抽卡（阶段 6a）

| 文件 | 作用 |
|---|---|
| `Logic/Buff/FreeDrawService.cs` | 规则判定、按池抽 3 张、领取标记、离开关卡时未领则过期 |
| `UI/Shop/DrawPanel.cs` | 抽卡面板：3 个卡槽 + 说明文字；无奖励时显示「本关没有免费抽卡」 |

规则（判断顺序不能错）：
```
level % 15 == 0                  → 效果卡 1 次 + 数值卡 1 次（两轮）
level % 5  == 0                  → 效果卡 1 次
level % 3  == 0                  → 数值卡 1 次
其它                             → 无
```

- **卡池严格隔离**：效果抽卡只从 `GetEffectCards()` 出；数值抽卡只从 `GetNumericCards()` 出，另有 35% 概率混 1 张 debuff。
- **防重抽**：同一关同一类型的 3 张候选会缓存（`optionsCache`），关掉面板再打开看到的是同一批；领取后才清除。
- **重复效果卡**：`FreeDrawService.Claim` → `BuffCardService.GrantDuplicateChips` → 已拥有则折算 `duplicateChips`（只有免费抽卡会这样；商店里已拥有直接不可买）。
- 15 关的两轮：领完效果卡后 `DrawPanel.Refresh()` 自动接上数值卡那一轮。
  一关有多轮时标题带进度（「免费效果卡 1/2」「免费数值卡 2/2」），单轮则只显示名称；说明文字固定为「选择一张」。
- **奖励只发一次，不领就错过**：
  - 领取 → 记入 `claimed`；
  - 离开这一关（`WinGameState` / `LoseGameState` 都会调 `ExpireLevel(当前关)`）时仍未领 → 记入 `expired`，**重打这一关也不会再出现**；
  - 所以失败重来不会白嫖到第二次；面板会区分「本关奖励已领取」和「本关奖励已错过」。
  - 注意：**失败时绝对不能清空领取记录**（早先版本调过 `Reset()`，导致失败重打可以再领一次，已修）。

UI：`LaunchScreen` 里新增 `DrawButton`（在 `ShopButton` 右边，紫色）+ `DrawPanel`（克隆自 `ShopPanel`，去掉翻页和余额，加了 `Message` 文本）。

---

## 三、已定的设计

### 双层进度模型（2026-11-12 定稿：方案 B）

```
永久层（失败也保留）：金币 · 零件等级 · 合并板 · 射击模式 · 设置 · 教程标记
局内层（run，失败清零）：关卡进度 · 芯片 · 已购卡 · 技能数值 · 商店涨价计数 · 抽卡记录
```

- **只有失败会重置 run**：关卡回第 1 关、芯片归 0、技能/数值清空、商店价格归零、抽卡记录清空；
- **退出游戏不重置**：所有数据（含局内层）都进存档，重进原地继续；
- 永久层永远保留（零件升级是"永久奖励"）。
- 旧口径（"失败卡清零 / 芯片返还 30% / 价格归零"）已全部作废。

### 存档结构

`PlayerProgress`（JsonUtility → `PlayerPrefs["Progress"]`）现在同时承载两层：

| 字段 | 层 | saver |
|---|---|---|
| `CurrentLevelIndex` | 局内 | `LevelPlacer`（SaveKey.LevelPlacer） |
| `WalletsData`（金币 + 芯片） | 混合 | `WalletService`（SaveKey.WalletService） |
| `BoardData` / `PlayerData` / `IncomeLevel` / `AddPartlevel` | 永久 | `BoardManager` / `UpgradeLevelController` / `UpgradeSystem` |
| `SelectedFireMode` / 设置 / `IsTutorialShown` | 永久 | `FireModeWindow` / `SettingsWindow` 等 |
| `HasRunState` + `RunStats`（解锁位 + 8 个数值） | 局内 | `RunBuffService`（SaveKey.RunStats） |
| `ShopNumericPurchases` / `ShopEffectPurchases` | 局内 | `ShopService`（SaveKey.ShopPrices） |
| `FreeDrawClaimed` / `FreeDrawExpired` | 局内 | `FreeDrawService`（SaveKey.FreeDrawState） |

**商店货架不进存档**：每关 `LaunchState.Enter → RefreshStock()` 重刷。

自动存档：`AutoSaveService` 监听 `Application.focusChanged(false)` 和 `Application.quitting`，切后台/退出时写盘，避免中途杀进程丢掉本关芯片。

### 货币

| 货币 | 来源 | 用途 | 失败 |
|---|---|---|---|
| 金币（现有） | 击杀少量 + 通关奖励 | 零件升级（永久） | 保留 |
| 芯片（新增） | 普通怪 +1、触手/精英 +3、通关底薪 +40（奖励关 ×2） | 商店抽卡（200 起，每次 +60）、重抽 | **清零**（run 重置） |

单关敌人数量：Level_1 ≈ 97、Level_2~4 ≈ 170，实际击杀 60~80% → 单关芯片约 60~140。

### 卡牌

| 类型 | 内容 | 出现位置 |
|---|---|---|
| 效果卡（全 buff） | 爆裂弹头 / 燃烧弹头 / 冰霜弹头 / 范围伤害 / 连锁爆炸（史诗） | **仅每 5 关奖励关免费 3 选 1**，商店不卖 |
| 数值卡 | 射速、弹量、爆炸倍率、范围半径、燃烧 dps/时长、冰冻时长、穿甲、过热恢复 | 商店（花芯片）+ **每 3 关免费** |
| debuff 卡 | 过载弹匣、不稳定装药、轻量化（高收益带代价） | 随机混入数值卡池，3 张候选最多 1 张，可拒绝 |

### 节奏

```
level % 5 == 0                   → 奖励关 + 效果卡免费抽（必出元素）
level % 3 == 0 && level % 5 != 0 → 数值卡免费抽
level % 15 == 0                  → 双抽（效果卡 + 数值卡）
商店：每关都可打开（在 LaunchScreen 内），价格随购买次数递增
```

### UI 方案（重要）

商店 **不做成状态机状态**，而是 `LaunchScreen` 内的一个面板（`SetActive` 切换），避免窗口栈和场景重载问题。

---

## 四、待办（按顺序）

| 阶段 | 内容 | 状态 |
|---|---|---|
| 0 | git 基线（新工程已建） | ✅ 用户已完成 |
| 1 | **`BulletEffects` 流水线**：爆炸 + 燃烧收进效果列表 | ✅ 已完成 |
| 2 | **冰冻效果** | ✅ 已完成 |
| 3 | **`BulletStats` + `RunBuffService` + 范围伤害独立层** | ✅ 已完成 |
| 4 | **芯片**：击杀 +1/+3、通关 +40（奖励关 ×2）+ `TemporaryText` 显示 | ✅ 已完成 |
| 5a | **解锁骨架**：`BulletEffectId` + 位掩码 + `Unlock/IsUnlocked` + 各效果 `AddXxx` + 调试开关 | ✅ 已完成 |
| 5b-1 | **卡牌数据 + 商店逻辑**：`BuffCardDef` / `BuffCardDatabase` / `ShopService` / `SO_BuffCards.asset`（22 张卡） | ✅ 已完成 |
| 5b-2 | **ShopPanel**：LaunchScreen 内的商店面板（3 张候选 + 价格 + 购买） | ✅ 已完成（粗糙版，待精简） |
| 6a | **免费抽卡**：每 3/5/15 关的 3 选 1（`FreeDrawService` + `DrawPanel`） | ✅ 已完成 |
| 6b | ~~失败返还 30% 芯片~~ → 改为「失败 = run 结束，重置局内层」 | ➖ 已作废 |
| 7 | **全量持久化**：`PlayerProgress` 扩字段 + 三个服务实现存读 + `SaveKey` 三个新 key + 自动存档 | ✅ 已完成 |

### 一次命中现在是怎么走的

```
Projectile.HandleAttack
├─ Attack(target, damage)                      直击伤害（PlayerStats.CurrentDamage）
└─ BulletEffects.ApplyShot(context)            Stats = runBuffService.Stats
     ├─ 1) 直击目标：永远走一遍（即使已经被直击伤害打死）
     │     ExplosionBulletEffect  → 加播特效 + 额外倍率伤害
     │     BurnBulletEffect       → BurnEffect.ApplyTo
     │     FreezeBulletEffect     → FreezeEffect.ApplyTo
     └─ 2) IsUnlocked(Aoe) 且 AoeRadius > 0 ?
            EnemyQuery.FindInRadius(HitPoint, AoeRadius)
              └─ 每个目标（IsDirectHit = false）：再跑一遍同样的效果列表
```

每个效果自己有两道闸：
```
if (!Stats.IsUnlocked(id)) return;   // 本局有没有这张卡
if (数值 <= 0) return;               // 解锁后有多强
```

要点：
- **作用对象**（打一个还是打一片）只在 `ApplyShot` 决定，效果本身不知道"范围"这回事；
- 三个效果谁都不依赖谁（燃烧不再寄生在爆炸的溅射循环里）；
- `ImpactExplosion` 已删除：范围查询 → `EnemyQuery`，伤害 → `ExplosionBulletEffect`，特效 → `ExplosionVfx`。

### 阶段 1/2/3 的实现细节与坑

**效果流水线**
- `ApplyAll` 只过滤空引用，**不过滤死亡目标**：直击那一枪可能已经把目标打死，但爆炸特效/范围伤害仍要触发。所以每个效果都必须能安全处理死亡目标（`TakeDamage` 对 0 血是空操作；燃烧/冰冻自己判 `IsAlive`）。
- 静态数组 `BulletEffects.Effects` 跨场景存活；效果实例必须无状态（有状态的东西挂到目标身上，或放进 `RunBuffService`）。
- 效果数组的顺序 = 施放顺序。

**范围伤害**
- 没有范围技能时**完全不查物理**（比之前每发都查还省）。
- 半径来自 `Stats.AoeRadius`；想调就改 `RunBuffService`（卡牌）或 SO 的 `aoeRadius`（基准值）。

**冰冻**
- **外观只能换材质，不能乘色**：敌人 `M_BlackStickman` 是白底 + 黑色贴图，给 `_BaseColor` 乘冰蓝结果仍是黑。所以走 `DamageFlashEffect.SetPersistentMaterial` 整块替换。
- **换材质必须经由 `DamageFlashEffect`**：它持有渲染器列表和原始材质；自己换的话，命中闪白结束时 `ResetMaterial` 会把冰蓝抹掉。
- **早退条件必须带 `Current > 0`**：`EnemyDeadState` 也靠 `Enemy.Update` 驱动（离开视野回收、玩家靠近推一把），无条件早退会导致尸体永远留在场上。
- **不能用 `SetActive(false)` 冻结**：敌人会消失、`FreezeEffect` 也被禁用 → 没人倒计时 → 永远解不开；也不能用 `enemy.enabled = false`：解冻时触发 `OnEnable`（回池重置逻辑）会回满血、回 Idle。
- **冰冻只支持 Stickman（`Enemy`）**：`Tentacle` 走另一套 `TentacleStateMachine`，`ApplyTo` 拿不到 `Enemy` 会直接返回。

---

## 五、已知坑（务必遵守）

| 坑 | 说明 / 规避 |
|---|---|
| **PhysX 原生崩溃** | `ScKinematicUpdateTask` 空指针，`0xc0000005 @ Unity.dll+0xA44F60`，发生在物理步内。**不要在 FixedUpdate 里创建/销毁刚体、改 isKinematic/velocity**。当前范围伤害是同步结算（和原来 `ImpactExplosion.Resolve` 一样）；如果压测又崩，把 `BulletEffects.ApplyShot` 挪到 `UniTask.NextFrame` 里延迟一帧 |
| **HitState 死锁** | `EnemyHitState.Enter` 只处理“上一个状态是 Idle/Wander/Chase”，其他状态进去不会播动画也没有回调 → 永久卡住。**DoT 类伤害必须跳过 HitState**（`BurnEffect.IsBurnTick`）；**冻结时同理**（`Animator.speed = 0` 时受击动画永远播不完，所以要 `!enemyContext.IsFrozen`） |
| **别在运行期写 ScriptableObject** | `SO_ProjectileConfig` 是全局资产。运行期改它会污染所有对局；而且**编辑器退出 Play 会自动回滚**，导致编辑器里测不出来、打包后才出错。本局数值一律走 `RunBuffService` |
| **场景重载丢状态** | 跨关数据必须放 ProjectContext 级服务（`RunBuffService` 就是） |
| **静态状态跨局残留** | `static` 字段不会随场景重载重置。效果实例保持无状态；跨局数据放服务里并由 `Reset()` 清空 |
| **WindowService 栈** | `Open` 会隐藏当前窗口并压栈，`Close` 会重开栈顶；商店建议做成面板而不是新窗口 |
| **失败 = run 结束** | `LoseGameState.Enter()` 依次：`LevelPlacer.ResetToFirstLevel()` → 芯片清零 → `RunBuffService.ResetForNewRun()` → `ShopService.ResetPrices()` → `FreeDrawService.Reset()` → 存档 → 开失败界面。**顺序不能乱**：重置完必须立刻存盘（`FailWindow.OnEnable` 还会再存一次） |
| **调试模式的写保护** | `RunBuffService.UpdateProgress` 在 `debugSkillMode != UseSaved` 时直接 return —— 调试用的解锁状态永远不会进存档。所以 `ForceAllLocked` / `ForceAllUnlocked` 可以随便切，切回 `UseSaved` 立刻恢复真实进度 |
| **`debugSkillMode` 上线前必须回 `UseSaved`** | `SO_ProjectileConfig` 里现在是 `UseSaved`。发布前确认不是 Force*，否则玩家一开局就白送四个技能或者永远没技能 |
| **三个 run 服务必须 `NonLazy()` 绑定** | `RunBuffService` / `ShopService` / `FreeDrawService` 在构造函数里 `Register(SaveKey...)`。如果懒加载，它们会在 `InitGameplayState` 读完档之后才构造，`LoadProgress` 永远轮不到 → 存档读不回来。绑定时已加 `.NonLazy()`，别删 |
| **一个 SaveKey 只能挂一个 saver** | `SaveLoadService.saverService` 是 `Dictionary<SaveKey, IProgressSaver>`，同 key 注册会覆盖。所以 run 状态拆成了三个 key：`RunStats` / `ShopPrices` / `FreeDrawState` |
| **读档未完成时不能存档（会把存档写空）** | `ProjectContext` 的服务在游戏启动时就构造好了，但**数据要等 `InitGameplayState` 才从存档回灌**。这期间钱包是 0、关卡是 0。`AutoSaveService` 如果在此时被触发（切窗口/退出），就会把 0 写回存档 —— 实测进游戏时切了一下窗口，金币和芯片被清零，关卡号却保留了（因为它来自已加载的 progress 对象）。现在用 `IPersistentProgressService.IsLoaded` 做闸门：`InitGameplayState.NotifyProgressReaderServices()` 先 `MarkUnloaded()`，回灌完再 `MarkLoaded()`；`AutoSaveService` 和编辑器退出存档都检查这个标记 |
| **强退可以规避失败** | "退出游戏保存一切"意味着玩家可以在快死时杀进程，重进从本关开头继续（卡和芯片都在）。这是本设计的固有漏洞，单机休闲向可以接受；要堵就得做"进关即存档 / 退出视为失败" |
| **字体授权** | `SimHei SDF` 由 Windows 系统字体 `simhei.ttf` 生成，**不能随游戏分发**。上线前换成有授权的 CJK 字体（思源黑体 / Noto Sans SC）：替换 `StaticAssets/Fonts/Chinese/` 下的 ttf 并重建 TMP 资产，然后把 `TMP Settings` 的 fallback 指向新资产 |
| **`.meta` 不能丢** | 迁移/复制工程时丢 meta = GUID 变化 = 场景与预制体引用全断 |
| **Level_1 有断引用（历史遗留）** | `Level_1.prefab` 里的 `WallContext` 物体挂着已删除的 `Wall` / `WallHealth` / `WallDamageImpact`（guid 在工程里都找不到），每次 Play 都会刷 `The referenced script on this Behaviour is missing!`。该物体 `m_IsActive: 0`，暂不影响玩法 |
| **仓库体积** | `.gitignore` 必须排除 `Library/ Temp/ Logs/ obj/ Build/ UserSettings/` |

---

## 六、工具与环境

- **Unity MCP**：会话内可用 `mcp__unity__*` 工具（读场景、执行 C#、编译校验）。掉线先 `mcp_connector_reconnect`（key：`json-unity`）；仍失败说明 Unity 没开或 `Window > MCP for Unity` 里的 Server 没启动。
- **编译校验流程**：`refresh_unity(compile=request)` → `read_console(types=["error"])`。
- **pwsh 可能不可用**：沙箱给工作区授予写权限时会报 `SetNamedSecurityInfoW failed (Win32 5)`，此时改用 `read`/`grep`/`glob` 或 MCP 的 `execute_code`。
- **Play 模式自动化测试有限制**：工程 `Run In Background` 是关的，编辑器一失焦 `Time.time` 就停；用 MCP 自动跑 Play 测试时记得先确认焦点，否则子弹根本不飞。
- **清档**：菜单 `Tools/Save/Clear Save`（`Scripts/Editor/SaveDebugTools.cs`）。删除 `PlayerPrefs["Progress"]`，**必须先退出 Play 模式**，否则会被 `AutoSaveService` 立刻覆盖。
- **调技能解锁**：`SO_ProjectileConfig.debugSkillMode`
  - 想看纯子弹 → `ForceAllLocked`；想全效果 → `ForceAllUnlocked`；真实流程 → `UseSaved`；
  - 调试模式不进存档，切换后**下次进关/重进 Play 生效**，不用清档。
- **备份**：旧工程里有 `_Backup_Explosion_2026-11-06/` 与 `_Backup_Burn_2026-11-06/`。

---

## 七、常用入口文件

| 想改什么 | 去哪 |
|---|---|
| 一次命中打谁（单体/范围） | `Logic/Projectile/BulletEffects/BulletEffects.cs`（`ApplyShot`）、`Logic/Projectile/EnemyQuery.cs` |
| 新增/调整效果 | `Logic/Projectile/BulletEffects/*BulletEffect.cs` + `BulletEffects.Effects` 数组 |
| 本局数值（范围半径、爆炸倍率、燃烧/冰冻） | `Logic/Buff/RunBuffService.cs`、`Logic/Projectile/BulletStats.cs`；基准值在 `SO_ProjectileConfig` |
| 技能解锁 / 卡牌接口 | `Logic/Projectile/BulletEffectId.cs`、`RunBuffService.Unlock / AddXxx`；调试开关 `SO_ProjectileConfig.debugSkillMode` |
| 卡牌数据 / 商店 | `Logic/Buff/BuffCardDef.cs`、`BuffCardDatabase.cs`、`ShopService.cs`；卡表在 `SO_BuffCards.asset` |
| 免费抽卡 | `Logic/Buff/FreeDrawService.cs`、`UI/Shop/DrawPanel.cs` |
| 中文字体 | `StaticAssets/Fonts/Chinese/SimHei SDF.asset` + `TMP Settings` 的 fallback（上线前换授权字体） |
| 芯片 / 关卡结算 | `Logic/Reward/LevelRewardService.cs`（通关奖励）、`States/GameplayStateMachine/LoseGameState.cs`（失败重置 run）、`SO_RewardConfig`、`SO_EnemyConfig` / `SO_TentacleConfig` 的 `chipsPerKill` |
| 存档 / 局内持久化 | `Data/PlayerProgress.cs`、`Infrastructure/Enums.cs`（SaveKey）、`Logic/Save/AutoSaveService.cs` |
| 货币显示（临时） | `UI/HUD/TemporaryText.cs`（按货币类型订阅）；`MoneyText.cs` 也按类型过滤了 |
| 爆炸/燃烧/冰冻的具体表现 | `Logic/Projectile/{BurnEffect,FreezeEffect,ExplosionVfx}.cs` |
| 敌人行为 | `Infrastructure/States/EnemyStateMachine/*`、`Logic/Stickman/Enemy.cs` |
| 关卡与刷怪 | `Logic/Level/LevelPlacer.cs`、`Logic/Placers/EnemyPlacer.cs` |
| 玩家数值 | `Logic/Player/PlayerStats.cs`、`UpgradeLevelController.cs` |
| 弹药/开火 | `Logic/Turret/TurretShooting.cs`、`Logic/Ammo/AmmoTracker.cs` |
| 存档 | `Services/SaveLoadService/*`、`Data/PlayerProgress.cs`、`Infrastructure/Enums.cs`（SaveKey） |
| 全局绑定 | `Installers/GameInstaller.cs`（ProjectContext）/ `GameplayInstaller.cs`（SceneContext） |
| 广告 | `Monetization/**`、`Configs/SO_AdsConfig.asset` |