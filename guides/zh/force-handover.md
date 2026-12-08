---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 力的交接

有些模拟器会发布它们算出来的转向力。在这些游戏里，插件会读取这个力，通过 Trueforce 送到方向盘，而不是从 USB 连接上采集。手感仍然是模拟器自己的，插件的效果叠加在上面。

这和[遥测驱动的 FFB](telemetry-ffb.md)正好相反，后者是插件自己构建转向力。两者都在 FFB 页上，这个页的措辞会随你所在的游戏而变。

## 在哪些游戏里有效

- **iRacing**：即使关掉它自己的力反馈，它也会继续发布转向扭矩。[设置](iracing-setup.md)。
- **RaceRoom**：在遥测数据里发布转向力。[设置](raceroom-setup.md)。
- **Le Mans Ultimate**：在共享内存里发布转向柱扭矩。[设置](lmu-setup.md)。
- **Assetto Corsa**：通过 [TF4ALL CSP 桥接](csp-bridge.md)，交出经过你的游戏内增益和所有 CSP 调整之后的最终力。[设置](assetto-corsa-setup.md)。

## 为什么要交接

这让我们能控制方向盘的其他部分。转速灯和动态 OLED 与游戏的力共用一条通道，所以正常使用它们会打断力。由插件来承载力，就没有什么可打断的了。[原因](force-and-lights.md)。

## 每个模拟器的设置都不一样，不能照搬

在 iRacing 里，**不要**把它的强度设为 0：插件会读取这个数值，设成 0 会让方向盘完全没力。关掉它的力反馈，数值别动。

在 RaceRoom 里，停用力反馈。它的强度滑块可以保持原样。

在 Le Mans Ultimate 里，把 Vendor Specific Force Feedback 设为 Off，强度保持原样。

请按照那个模拟器自己的设置指南来做，不要照搬另一个模拟器的设置。
