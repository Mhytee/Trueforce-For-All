---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Farming Simulator

我们的 TF4ALL Enhanced Telemetry 模组会通过方向盘带来地面质感、农具落下开始作业时的撞击感，以及车轮离地时把震动切掉。Farming Simulator 不公开这些所需的物理数据，所以由模组发送。

你的转向力并不依赖它。无论哪种情况，插件都会用自己的力替换游戏的回中弹簧（[那是什么](telemetry-ffb.md)）。FFB 页上的静止摩擦会让停着的方向盘保持扎实，开起来后逐渐放松。

1. 为你的游戏安装它。它会直接复制到游戏的 mods 文件夹。
2. 如果 Farming Simulator 正在运行，请重启它。它只在启动时读取 mods 文件夹。
3. 载入存档时，在模组列表里勾选 **TF4ALL Enhanced Telemetry**。

**移除**会把它拿掉，在 Windows 里卸载插件也会移除它。
