---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# TF4ALL CSP 桥接

TF4ALL CSP 桥接是一个在 Assetto Corsa 里运行的小脚本，它把游戏的力反馈直接交给插件。[安装它](assetto-corsa-setup.md)只需点一下。

## 为什么需要脚本

Assetto Corsa 不会把它最终的转向力发布到插件能读到的任何地方。Custom Shaders Patch 里有一个地方存在这个数值：FFB 后处理槽位，CSP 把它提供给想在力去往方向盘的路上加工它的脚本。

桥接就待在那个槽位里。它不加工任何东西。它在游戏处理完力的那一刻读取这个力，然后交给插件。

## 它带给你什么

- **方向盘的手感和你调的完全一样。** 桥接交出的是最终的力，经过了你的游戏内增益和所有 CSP FFB 调整，所以你的调校原封不动地传过来。
- **动态 OLED 和 LED 方案的变化不再损失力。** 由插件承载力时，我们写入 LED 或动态 OLED 时方向盘的 FFB 不会中断。[原因](force-and-lights.md)。
- **灯光和车辆匹配。** 桥接还会从车辆文件里读出换挡灯数据：每颗灯亮起的转速、使用的颜色，以及在红线时闪烁的速度。

## 它不会做什么

它不会改变你游戏的力反馈设置，无论是在游戏里还是在 CSP 里，移除它会让 Assetto Corsa 完全恢复原样。

## 保持最新

插件随附这个脚本，并会自己更新已安装的副本。CSP 桥接更新后第一次进入 Assetto Corsa 时，需要重启 Assetto Corsa，因为 CSP 只在启动时读取它的脚本。
