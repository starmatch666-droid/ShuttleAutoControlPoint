# ShuttleAutoControlPoint

KSP 1.12.5 轻量零依赖插件，用于根据**实时净推力矢量偏角**自动切换航天飞机驾驶舱控制点（如 `benjee10_shuttle_forwardFuselage` 的 `前进` ↔ `-15°` 控制点）。

## 功能特点
- **发射台 & 固推并联燃烧**：总推力基本沿机身轴线，保持 `前进`。
- **固推分离 / 纯 RS-25 主引擎推进**：净推力偏角超过 `7.5°` 并稳定 `0.15s`，自动切到 `-15°`（`angled`）控制点，并弹出中文屏幕提示。
- **MECO 熄火回正**：无前向推力持续 `2.0s` 自动切回 `前进`。
- **OMS 点火圆轨**：双 AJ-10 偏角约 `20°` 时自动切至 `-15°`，关机后自动回正。
- **防抢控制保护**：当当前主控部件不是驾驶舱本身（例如从对接口控制）时自动休眠。
- **PAW 面板与动作组**：右键驾驶舱提供 `自动切换控制点`、`熄火自动回正` 开关与 `飞控自动状态` 实时读数，并提供 `切换自动控制点` 动作组。

## 依赖
- ModuleManager（仅用于自动向带 `CONTROLPOINT[angled]` 的 `ModuleCommand` 部件挂载模块）
- 无 Harmony 或其他第三方 DLL 依赖

## 安装
将 `GameData/ShuttleAutoControlPoint` 复制到 KSP 安装目录的 `GameData/` 下即可。

## 许可证
[STARM Noncommercial License 1.0](LICENSE)（仅覆盖本仓库原创代码与配置）。
