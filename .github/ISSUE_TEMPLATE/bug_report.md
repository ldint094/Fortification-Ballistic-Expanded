---
name: Bug report
about: 反馈 Fortification - Ballistic 弹道扩展 (FB Expanded) 的问题 / Report a bug
title: "[Bug] "
labels: bug
assignees: ''
---

# Bug 反馈 / Bug Report

请尽量完整填写以下信息，方便复现和定位问题。  
Please fill in as much of the following as possible so the issue can be reproduced and diagnosed.

## 1. 环境信息 / Environment

- **RimWorld 版本 / RimWorld version**：  
  （例如 / e.g. `1.7.5041 rev1065`，Waylith / .NET 10）
- **是否启用 Combat Extended (CE)**：是 / 否（CE 版本 / version：）
  - Combat Extended enabled: Yes / No (version: )
- **是否启用 DMSE (The Dead Man's Switch - Expedition)**：是 / 否（版本 / version：）
  - DMSE enabled: Yes / No (version: )
- **是否启用 Nuclear Dawn**：是 / 否（版本 / version：）
  - Nuclear Dawn enabled: Yes / No (version: )
- **其他相关 Mod / Other related mods**：  
  （例如 Fortified Features Framework、Fortification - Ballistic、Vanilla Expanded Framework，以及其他可能影响爆炸/导弹/病毒的 Mod）

## 2. 使用的弹头与导弹体 / Warhead and Missile Body

- **弹头（defName 或中文名）/ Warhead (defName or display name)**：  
  （例如 / e.g. `FBX_Warhead_ChemGas`、`FBX_Warhead_Nuclear_FullMap`）
- **导弹体（defName 或名称）/ Missile body (defName or name)**：  
  （例如 / e.g. `DMSE_MissileBody_LegacyBallistic`、`DMSE_MissileBody_Tochka`）
- **模组设置 / Mod settings**（如修改过倍率、穿墙、子弹药数量、病毒或音乐设置请填写）：  
  - 全局伤害 / Global damage multiplier：
  - 全局半径 / Global radius multiplier：
  - 子弹药数量 / Submunition count multiplier：
  - 单弹头覆盖设置 / Per-warhead overrides：
  - 其他 / Other：

## 3. 问题描述与复现步骤 / Problem Description and Steps to Reproduce

### 问题描述 / What happened
（请描述实际发生了什么，以及你期望发生什么。  
Describe what actually happened and what you expected to happen.）

### 复现步骤 / Steps to reproduce
1. 
2. 
3. 
4. 

### 发生频率 / Frequency
- [ ] 必定复现 / Always
- [ ] 偶尔复现 / Sometimes
- [ ] 仅一次 / Once

### 是否有截图或录像 / Screenshots or video (optional)
（可直接拖入或粘贴链接。 / Attach or paste links if available.）

## 4. 日志 / Logs

请附上 RimWorld 1.7 的 `Player.log`（位于游戏用户数据目录的 `Logs` 文件夹下，路径通常为：  
`%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Logs\Player.log`）。

Please attach the RimWorld 1.7 `Player.log` (located in the `Logs` folder under the RimWorld user data directory, usually:  
`%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Logs\Player.log`).

- **Player.log 文件 / Player.log file**：  
  （拖入文件或粘贴关键报错段落；如果日志很大，请至少包含第一次出现 `[弹道扩展]` 或异常前后的内容。  
  Drag and drop the file or paste the relevant error section; if the log is large, please at least include the context around the first `[弹道扩展]` line or exception.）

- **是否有红字 / Red errors in game**：是 / 否  
  （如有，请一并复制完整堆栈。 / If yes, please copy the full stack trace.）