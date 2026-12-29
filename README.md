# LC2 DPS 0.1.44

[English](#english) · [更新日志](CHANGELOG.md#简体中文) · [Changelog](CHANGELOG.md#english)

## 简体中文

在「模组设置 → DPS 统计 → DPS 计时方式」切换，界面选项需要 ModSettings 0.1.12 或更新版本。也可以直接修改 `BepInEx/config/lc2.local.dps.cfg` 的 `[HUD]` 下的 `CombatDps`。

- **全局 DPS**（默认，`false`）按每间房首次到末次造成伤害的时长累计，每间有伤害的房间至少计 1 秒。
- **战斗 DPS**（`true`）从每间房首次伤害开始，每秒只要有实际扣血就计 1 秒。个人分别计时，全队同一秒多人命中只算一次。来源明细沿用所选成员的输出秒数。单独积累冰冻不计时。

切换立即重算已有统计。F5 仍切换统计范围，F11 的逐秒伤害曲线保留原始数据。

首领状态条显示目标当前防御值、减伤或易伤、固定减伤与异常抗性。防御值按目标面板读取，个人穿甲不会改变所有人看到的数值。

查看当前房间或整局的伤害统计，按成员展开伤害来源。插件集成了**首领和精英状态条**、元素积累提示和暴击飘字。安装 [ModSettings](https://github.com/baixiaoxiao831/LC2-ModSettings) 后可在游戏内调整显示。

击败首领后，面板依次显示首领战 15 秒、本关合计 15 秒，然后停在整局统计。隐藏面板或查看背包、宝藏和战斗回顾时暂停计时。下一场战斗会恢复原来的统计模式。主堡可按 F5 跳到整局。

**请友善使用。** 数据适合复盘自己的配装和团队配合。联机时部分伤害来源信息可能缺失，请勿用统计结果指责队友。

| 按键 | 功能 |
| --- | --- |
| F8 | 显示或隐藏统计面板，状态条和记录独立运行 |
| F5 | 切换自动统计与整局统计 |
| F4 | 切换查看的成员 |
| F11 | 在结算界面打开战斗回顾 |

开启战斗回顾后，最近 20 局的记录保存在本机 `BepInEx/LC2-Replays/`。分享记录前请检查玩家名称。

### 源码导航

- `src/Meter/` 负责命中归属、伤害分类和统计面板。
- `src/StatusBars/` 和 `src/Effects/` 分别负责状态条和暴击显示，字形在 `assets/glyphs/`。
- `src/History/` 负责记录和回放。修改分类时可先看 `tests/source-test.ps1`，再检查历史记录兼容性。

### 构建与安装

1. 在 Windows 上安装 PowerShell 7 和 .NET 9 SDK。准备好《失落城堡 2》和 [BepInEx 6](https://github.com/BepInEx/BepInEx) 的 Unity IL2CPP x64 版。
2. 首次使用 BepInEx 时先启动一次游戏，等主菜单加载后退出。确认游戏根目录下有 `dotnet/`、`BepInEx/core/` 和 `BepInEx/interop/LC2.Core.dll`。
3. 在仓库根目录运行以下命令，按提示输入游戏根目录的完整路径，无需引号。去掉 `-Test` 可跳过离线测试。

```powershell
$env:LC2_GAME_DIR = (Read-Host "Lost Castle 2 folder")
pwsh -NoProfile -File ./build.ps1 -GameDir $env:LC2_GAME_DIR -Test
```

脚本只构建和测试。安装时请退出游戏，将 `bin/Release/net6.0/LC2Dps.dll` 复制到游戏的 `BepInEx/plugins/`，确保该插件只保留一份。游戏更新后若接口变化，请先确认 BepInEx 已重新生成互操作程序集，再运行测试。

本项目为非官方模组，采用 [MIT 许可](LICENSE)。游戏、加载器及其生成的程序集均由本机提供，仓库不包含这些文件。

## English

Choose **Mod Settings → DPS Meter → DPS timing** with ModSettings 0.1.12 or later. You can also edit `CombatDps` in `[HUD]` in `BepInEx/config/lc2.local.dps.cfg`.

- **Global DPS** (default, `false`) uses the time from the first to the last damaging hit per room, with a one-second minimum for rooms with damage.
- **Active DPS** (`true`) counts one-second intervals with actual HP loss starting from the first hit in each room. Each player has a separate count. Overlapping hits count once for the team. Source rows use the selected player's seconds. Freeze buildup alone adds no time.

Switching modes recalculates existing stats. F5 still selects the scope. F11 retains the original per-second damage graph.

The boss bar shows current DEF, damage reduction or vulnerability, flat reduction and status resistance. DEF is the target's own stat, before attacker-specific penetration.

Inspect damage by player and source for the current room or the full run. Includes **boss and elite status bars**, elemental buildup and critical hit effects. Install [ModSettings](https://github.com/baixiaoxiao831/LC2-ModSettings) for in-game controls.

After defeating a boss, the meter shows the boss fight for 15 seconds, the stage total for 15 seconds, then the full run. Hiding the HUD or opening inventory, treasure selection or run history pauses the timer. The next fight restores your previous mode. In the castle, press F5 to skip to the full run.

**Please use the meter kindly.** Review your build and team coordination. Co-op events may lack source details, so avoid using these numbers to blame teammates.

| Key | Action |
| --- | --- |
| F8 | Toggle the meter independently of status bars and recording |
| F5 | Switch between automatic and full-run totals |
| F4 | Cycle through players |
| F11 | Open run history on the results screen |

With recording enabled, the last 20 runs are stored locally in `BepInEx/LC2-Replays/`. Check for player names before sharing recordings.

### Source guide

- `src/Meter/` handles hit attribution, damage categories and the HUD.
- `src/StatusBars/` and `src/Effects/` render status bars and critical hits. Glyphs live in `assets/glyphs/`.
- `src/History/` records and displays runs. When changing categories, start with `tests/source-test.ps1` and check replay compatibility.

### Build and install

1. On Windows, install PowerShell 7 and the .NET 9 SDK. You also need a local copy of Lost Castle 2 with [BepInEx 6](https://github.com/BepInEx/BepInEx) for Unity IL2CPP x64.
2. Run the game once with BepInEx, wait for the main menu, then exit. Check for `dotnet/`, `BepInEx/core/` and `BepInEx/interop/LC2.Core.dll` in the game folder.
3. Run these commands from the repository root. Enter the full game folder path without quotes. Omit `-Test` to skip the offline checks.

```powershell
$env:LC2_GAME_DIR = (Read-Host "Lost Castle 2 folder")
pwsh -NoProfile -File ./build.ps1 -GameDir $env:LC2_GAME_DIR -Test
```

The script builds and tests the plugin. To install it, close the game and copy `bin/Release/net6.0/LC2Dps.dll` to `BepInEx/plugins/` in your game folder. Keep only one copy of the plugin. After a game update, let BepInEx regenerate the interop assemblies before retesting.

This unofficial mod is available under the [MIT License](LICENSE). The game, loader and generated assemblies are supplied by your installation and are excluded from this repository.
