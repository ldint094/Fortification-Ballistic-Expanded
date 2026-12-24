# Fortification - Ballistic 弹道扩展 (FB Expanded)

An add-on warhead pack for **Fortified Features Framework** / **Fortification - Ballistic** / **The Dead Man's Switch - Expedition (DMSE)** on RimWorld 1.7 (Waylith / .NET 10).

For AOBA / framework authors: this repository is intended as a reference implementation showing how the current Fortified missile hooks can be extended safely under RimWorld 1.7 + Combat Extended.

---

## 中文简介

本模组为 Fortification - Ballistic / DMSE 导弹体系增加 11 款新弹头、弹头级参数设置、炭疽生化系统、白磷燃烧子母弹、战略/战术核弹强化与导弹袭击事件音乐。

预编译 DLL 已放在 `1.7/Assemblies/FBExpanded.dll`，可直接放入 `RimWorld/Mods/` 测试；`Source/` 为完整 C# 源码。

### 适用版本

- RimWorld **1.7**（Waylith 引擎 / .NET 10）
- 实测版本：`1.7.5041 rev1065`
- 目标框架：`net10.0`
- 不兼容 1.5 / 1.6 的 Unity 运行时（DLL 仅面向 1.7）。

### 前置与兼容

**必需依赖（`About.xml` / `modDependencies`）**

- Harmony (`brrainz.harmony`)
- Fortified Features Framework (`AOBA.Framework`)

**导弹内容宿主（完整功能需要）**

- Fortification - Ballistic (`Aoba.Fortification.Ballistic`)
- The Dead Man's Switch - Expedition / DMSE (`Aoba.DeadManSwitch.Expedition`) 及其自身依赖（`Aoba.DeadManSwitch.Core`，按 DMSE 要求启用 Odyssey 等官方内容）
- 本模组在 `loadAfter` 中声明依赖上述框架与内容，确保导弹体、弹头和补丁按顺序加载。

**核心战斗兼容**

- **Combat Extended (`CETeam.CombatExtended`)**：主要测试路径。CE 启用时走 `MissileExplosionCE` / `GenExplosionCE` / `ExplosionCE` 爆炸链，毒气弹头的 `Shell_Toxic` 与白磷弹头的 `Prometheum` 材料也由 `Patches/FBX_CE.xml` 条件替换。
- 未启用 CE 时保留原版 `GenExplosion` 回退路径和基础材料列表；但推荐配合 CE 使用。

**可选/扩展兼容**

- Vanilla Expanded Framework (`OskarPotocki.VanillaFactionsExpanded.Core`)：其 `GenRadial` 200 半径扩展与 CE 的 119 上限存在冲突；本模组内置 `FBXRadial` 安全上限，在 CE 下主动钳制到 119 以内。
- Nuclear Dawn (`Aoba.Fortress.Industrial.NuclearDawn`)：核爆环境状态自动探测，`FTND_Nuclear*` → DMSE 条件 → 原版天气条件依次回退。
- 其他 CE / DMSE 导弹体可在 `Patches/FBX_DMSE_Bodies.xml` 的兼容体中按需追加。

**测试过的加载组合**

Harmony > Core + DLC > Combat Extended > Fortified Features Framework > Fortification - Ballistic > Vanilla Expanded Framework > Aoba.Fortress.Industrial > Aoba.DeadManSwitch.Core > DMSE > Nuclear Dawn > 本模组

### 新增弹头（11 款）

| 内部 defName | 中文名 | English |
|---|---|---|
| `FBX_Warhead_HeavyHE` | 重型高爆弹头 | Heavy HE Warhead |
| `FBX_Warhead_EMP` | 重型 EMP 弹头 | Heavy EMP Warhead |
| `FBX_Warhead_Thermobaric_Light` | 轻型温压弹头 | Light Thermobaric Warhead |
| `FBX_Warhead_Thermobaric_Heavy` | 重型温压弹头 | Heavy Thermobaric Warhead |
| `FBX_Warhead_BunkerBuster_Heavy` | 重型钻地弹头 | Heavy Bunker-Buster Warhead |
| `FBX_Warhead_Nuclear_Tactical` | 战术核弹头 | Tactical Nuclear Warhead |
| `FBX_Warhead_Nuclear_FullMap` | 战略核弹头 | Strategic Nuclear Warhead |
| `FBX_Warhead_WhitePhosphorus` | 白磷弹头 | White Phosphorus Warhead |
| `FBX_Warhead_ChemGas` | 毒气弹头 | Chemical Warhead |
| `FBX_Warhead_BioVirus` | 生化弹头 | Biological Warhead |
| `FBX_Warhead_Decon` | 消毒弹头 | Decontamination Warhead |

### 核心系统

- **弹头装配与 ITab 同步**：装配界面显示的有效最大半径与有效总伤害包含 stage 爆炸，并随全局 / 单弹头倍率实时变化。
- **穿墙爆炸**：全局或单弹头可无视墙体；通过线程静态作用域覆盖 CE `ExplosionCE.ExplosionCellsToHit` 及原版 `Explosion.overrideCells`。
- **白磷弹头**：子母弹抛撒只燃烧不爆炸；48 + 6×N（上限 120）发基础子弹药；全局与单弹头子弹药倍率均可调；对建筑物的灼烧伤害默认提升至 2.5×，可在设置中调整（1×–6×）。
- **毒气弹头**：释放军用烈性毒气云；中毒后约 3 个游戏小时内进展为危重，约 10% 病例继续恶化并可能死亡，其余逐步恢复；防护由 `ToxicEnvironmentResistance` 判定。
- **炭疽生化弹头**：
  - 气溶胶几乎无色不可见，默认持续 1 个游戏日。
  - 在气溶胶中停留越久，严重度叠加越快。
  - 潜伏期只存在 `未知状态 / Unknown condition`，不挂载炭疽本体（健康面板也不会显示炭疽）；达到发病阈值后才切换为 `炭疽 / Anthrax`、阶段标签与病程百分比，并在提示中显示免疫进度/预计免疫天数与预计器官衰竭天数。
  - 严重度进展、器官进行性损伤、器官衰竭死亡；康复后可自然产生免疫力。
  - 治疗与原版瘟疫/感染一致：需要持续有效治疗压低严重度，并等待免疫力逐步建立后康复，不会一次治愈。
  - 污染仅来自炭疽气溶胶直接沾染的人员/物品，以及被感染人员感染当下已有的装备（死亡时保留尸体/装备污染）；后续新获得的装备不会自动污染，且污染不会在物品之间物传物；火焰可清除污染。
  - 搬运污染尸体几乎必然暴露；模组设置可完全关闭炭疽沾染机制（物品/尸体污染与接触传播）。
- **消毒弹头**：在命中区域删除所有炭疽污染标签；清除死者尸体上的炭疽/器官衰竭症状以及其他疾病（如流感、瘟疫等），但不会移除活人的疾病；原料与生化弹头相近，但闪耀世界医药仅需 5 个。
- **核弹**：
  - 战术核弹：可配置穿墙、核落尘、EMP，35% 概率核冬天。
  - 战略核弹：全图分圈冲击波控制器、厚岩顶剥离、核落尘/核冬天/EMP；支持同一地图重复引爆。
- **导弹袭击音乐**：在敌方导弹发射/来袭警报出现时开始从 `Sounds/Music/` 的 5 首 OGG 随机播放；导弹仍在来袭（含装填间隙 120 秒缓冲）时循环播放并压制原版音乐，导弹不再来袭且音乐结束后恢复原版音乐；模组设置可关闭。警报音乐来源标注为 WARNO。
- **模组设置**：全局伤害/半径/子弹药倍率、全局穿墙、全图核弹掀顶、毒气/气溶胶持续时间与中毒速度、白磷建筑伤害倍率、炭疽沾染开关、关闭敌方殖民地屋顶塌方与发现区域提示、来袭导弹音乐开关、每弹头独立倍率与穿墙、`重置全部设置`。

### 核心 Hook 架构

- `Fortified.StagedDetonationUtility.DoStage` — Prefix / Postfix / Finalizer
  - 用 `__state` 临时保存并恢复 `CompositeExplosion.postExplosionSpawnThingDef`；
  - 在 CE 路径丢弃 stage 字段的情况下，按 marker 或弹头 defName 兜底直接生成 `FBX_ChemGasCloud`、`FBX_BioAerosolCloud`、`FBX_NukeWeatherTrigger`、`FBX_NukeTacticalTrigger`，以及执行消毒范围处理（`FBX_DeconTrigger`）。
- `Fortified.MissileExplosion.Do` / `DoComposite` — Prefix + Finalizer
  - 建立 `[ThreadStatic]` 穿墙作用域，钳制最终半径到安全上限。
- `CombatExtended.ExplosionCE.get_ExplosionCellsToHit` — Postfix
  - 穿墙作用域激活时返回完整径向格，绕过 CE 视线遮挡。
- `Verse.Explosion.StartExplosion` — Prefix
  - 无 CE 回退时设置 `overrideCells`。
- `Fortified.ITab_MissileAssembly.FillTab` — Prefix + Finalizer
  - 标记正在绘制装配界面。
- `Fortified.MissileConfig.get_ExplosionRadius` / `get_DamageAmount` — Prefix
  - 在 ITab 内返回含 stage 的有效值与倍率结果，防止递归重入。
- `Fortified.WorldObject_IncomingMissile.OnArrived(Map)` / `Fortified.IncomingMissileUtility.Make` — Postfix
  - 敌方导弹创建或进入玩家殖民地时触发来袭警报音乐状态。
- `RimWorld.MusicManagerPlay.MusicUpdate` — Postfix
  - 来袭导弹存在或处于 120 秒缓冲期内时循环播放本模组曲目并压制原版音乐；威胁消失后放行原版音乐。
- `Thing.GetInspectString` 与 `Thing` / `ThingWithComps` / `Corpse` 的 `LabelNoCount` — Postfix
  - 对污染物品/尸体追加 `被炭疽污染 / Contaminated by anthrax` 标签。
- `Verse.Pawn.Kill` — Prefix + Postfix、`Verse.Pawn_CarryTracker.TryStartCarry` — Postfix
  - 死亡时污染武器/衣物/随身物品与尸体；搬运污染尸体/物品时立即进行高概率/必然接触判定。
- `Verse.RoofCollapseBufferResolver.CollapseRoofsMarkedToCollapse` / `Verse.FogGrid.NotifyAreaRevealed` — Prefix
  - 非玩家殖民地仍执行坍塌/解雾，但屏蔽刷屏的屋顶塌方与“发现区域”信件/消息（同一设置开关）。
- `MapComponent_AnthraxContamination` — 自动挂载到地图
  - 保存污染物品/尸体列表、接触暴露、火焚清除、消毒范围清除、死亡装备污染、污染标签；无物品间传播。
- `Hediff_Anthrax` / `Hediff_AnthraxIncubation` / `HediffComp_Anthrax` / `HediffComp_AnthraxIncubation` / `HediffComp_ChemGas`
  - 炭疽潜伏期仅显示未知状态、发病后显示病程/免疫/预计死亡时间并按原版疾病方式逐步免疫康复；毒气约 3 小时进展到危重并按小概率走致命分支。
- `FBXRadial`
  - 检测 CE 径向补丁，将安全半径钳制在 CE 的 119 上限以内，避免 VEF 200 与 CE 冲突造成 `Not enough squares`。

### 下载与安装

Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3862269956

1. 将整个文件夹放入 `RimWorld/Mods/`（文件夹名任意，`About/About.xml` 已包含 `packageId: ldiot094.fb.expanded`）。
2. 在 RimWorld 模组列表中启用；1.7 会加载 `1.7/Assemblies/FBExpanded.dll`、`Defs/`、`Patches/`、`Languages/` 与 `Sounds/`。
3. 预编译 DLL 为最新 Release 构建，可直接测试；源码位于 `Source/FBExpanded.cs`。

### 从源码构建

环境：.NET 10 SDK、RimWorld 1.7 根目录（含 `Assembly-CSharp.dll`、`UnityStubs.dll`）与 Harmony 1.7 的 `0Harmony.dll`。

```powershell
cd Source
dotnet build -c Release
```

`FBExpanded.csproj` 默认按 `<RimWorld>/Mods/<this mod>/Source` 相对定位游戏目录，并按 Steam 默认路径推导 Harmony 目录。若目录结构不同：

```powershell
dotnet build -c Release -p:RimWorldDir="<RimWorld install>" -p:HarmonyDir="<folder containing 0Harmony.dll>"
```

输出：`1.7/Assemblies/FBExpanded.dll`。

### 本地化

- `Languages/ChineseSimplified (简体中文)/Keyed/FBX_Keys.xml`
- `Languages/English/Keyed/FBX_Keys.xml`
- `Languages/English/DefInjected/...`

中文定义写在 `Defs/` 原始字段中；英文内容通过 `DefInjected` 与 Keyed 提供。游戏语言为 English 时加载英文 DefInjected；为简体中文时使用中文原文与中文 Keyed。

---

## English Summary

**Fortification - Ballistic 弹道扩展 (FB Expanded)** is a RimWorld 1.7 (Waylith / .NET 10) add-on for Fortified Features Framework, Fortification - Ballistic and DMSE.

**Steam Workshop:** https://steamcommunity.com/sharedfiles/filedetails/?id=3862269956

**Requirements**
- Required: Harmony, Fortified Features Framework.
- Missile content: Fortification - Ballistic and DMSE (with its own dependencies, including Dead Man's Switch Core / required DLC).
- Primary combat path tested with Combat Extended; a vanilla explosion fallback exists. CE-specific material costs are applied conditionally by `Patches/FBX_CE.xml`.
- Optional compatibility: Vanilla Expanded Framework (radial-pattern size conflict handled by `FBXRadial`), Nuclear Dawn (game conditions auto-detected with DMSE/vanilla fallbacks).

**Highlights**
- 11 new warheads: Heavy HE, Heavy EMP, Light/Heavy Thermobaric, Heavy Bunker-Buster, Tactical Nuclear, Strategic Nuclear, White Phosphorus, Chemical, Biological, Decontamination.
- Settings: global damage/radius/submunition multipliers, wall-ignore, thick-roof stripping, gas duration/lethality, white-phosphorus building damage, anthrax contamination toggle, non-player colony roof-collapse & area-revealed alert suppression, missile-strike alert music toggle, per-warhead multipliers, reset-all button.
- Staged warhead dispatch via `StagedDetonationUtility.DoStage` hooks with marker fallback for CE paths.
- Thread-static wall-ignore scope around `MissileExplosion.Do` / `DoComposite`, applied through CE `ExplosionCE.ExplosionCellsToHit` and vanilla `overrideCells`.
- ITab effective radius/damage sync via `MissileConfig` getter prefixes inside `ITab_MissileAssembly.FillTab`.
- White phosphorus cluster submunitions burn without an explosive blast; building burn damage defaults to 2.5× (adjustable 1×–6×); submunition counts scale with damage/radius and global/per-warhead multipliers.
- Chemical gas reaches a critical stage in about 3 in-game hours, with a small (~10%) fatal trajectory and gradual recovery otherwise.
- Anthrax system: invisible 1-day aerosol, exposure stacking, incubation shows only “Unknown condition” (no anthrax hediff exists until onset, so health UI never shows it early), onset progress/immunity/days-to-death tooltip, progressive organ damage, organ-failure death, vanilla-style gradual tending/immunity recovery (no instant cure), contamination limited to aerosol-contaminated persons/items and gear present at infection (no item-to-item spread, no auto-contaminating newly acquired gear), fire decontamination, plus a settings toggle for the contamination mechanic.
- Decontamination warhead: clears anthrax contamination tags in the impact area and removes anthrax/organ-failure and vanilla disease symptoms from dead corpses only (living pawns unaffected); costs 5 Glitterworld medicine and other materials similar to the biological warhead.
- Strategic nuclear strike supports repeated detonations on the same map.
- Missile-strike alert music: 5 OGG tracks in `Sounds/Music/`, starts on enemy launch/alert, loops while missiles are incoming and suppresses vanilla music until the threat ends, with a settings toggle. Alert music is credited to WARNO.

**Repository layout**

```text
About/                 Mod metadata
Defs/                  Warheads, hediffs, clouds, triggers, SongDefs
Patches/               CE and DMSE conditional patches
Languages/             English + Simplified Chinese
Sounds/Music/          Runtime OGG tracks
1.7/Assemblies/        Prebuilt Release FBExpanded.dll
Source/                C# source and net10.0 project
README.md
.gitignore
```

**Build**

```powershell
cd Source
dotnet build -c Release
# or with explicit paths:
dotnet build -c Release -p:RimWorldDir="<RimWorldDir>" -p:HarmonyDir="<HarmonyAssembliesDir>"
```

No license file is included in this repository; please contact the repository owner / upstream authors regarding licensing and redistribution.