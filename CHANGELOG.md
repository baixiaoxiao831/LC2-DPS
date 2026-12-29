# LC2 DPS Meter

[简体中文](#简体中文) · [English](#english)

## 简体中文

### 0.1.44

- 新增「战斗 DPS」。从每间房首次造成伤害开始，按秒统计实际扣血的时间。同一秒打出 100、80、60 点伤害，会计入 240 点伤害和 1 秒输出时间。每位队员单独计时，全队重叠的秒数只算一次。
- 默认仍用「全局 DPS」，累计每间房首击到末击的时间，有伤害的房间至少计 1 秒。
- 安装 ModSettings 0.1.12 后，在「DPS 统计 → DPS 计时方式」随时切换，已有数据立即重算。也可设置配置文件中 `[HUD]` 下的 `CombatDps`。F4 来源明细使用所选成员的计时，F11 曲线仍展示逐秒实际伤害。

### 0.1.43

- 首领状态条在减伤图标旁显示当前防御值，便于区分防御、减伤和异常抗性。这里显示首领自身的防御，个人穿甲另算。

### 0.1.42

- 击败首领后，首领战和本关合计各显示 15 秒，随后显示整局统计。查看背包等界面时暂停倒计时，新战斗开始后恢复实时统计。

### 0.1.41

- 改善了伤害来源识别。常规来源信息缺失时，可根据宝藏标识识别寒冰邪刃、不融冰、冰封魔杖等伤害。保留已有的武器和召唤物归属。
- 补充万剑遗匣、亡者号角、天灾之眼、破晓圣钟等宝藏的明细名称。

## English

### 0.1.44

- Added **Active DPS**. Each room's first damaging hit starts a series of one-second intervals. Only intervals with HP damage count. Hits for 100, 80 and 60 in the same interval contribute 240 damage and one second. Players have individual timers. Overlapping intervals count once for the team.
- **Global DPS** remains the default. It sums the time from first to last damaging hit in each room, with a one-second minimum for rooms with damage.
- Switch under **DPS Meter → DPS timing** with ModSettings 0.1.12 or set `CombatDps` under `[HUD]` in the config. Existing totals recalculate immediately. F4 uses the selected player's timer for source details. F11 still plots raw damage per second.

### 0.1.43

- The boss bar now shows current DEF beside the damage reduction icon. This is the boss's own DEF before individual armor penetration.

### 0.1.42

- After a boss fight, the meter shows the boss fight and stage totals for 15 seconds each, then shows the full run. Opening the inventory pauses the countdown. New combat restores live tracking.

### 0.1.41

- Improved damage attribution when the usual source fields are empty. Treasure identifiers can now resolve hits from Glacial Blade, Unmelting Ice and Icebound Wand while preserving existing weapon and summon attribution.
- Added names for Sword Casket, Horn of the Dead, Calamity Eye and Dawn Bell in the damage breakdown.
