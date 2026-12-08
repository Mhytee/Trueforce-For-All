---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 遥测驱动的 FFB

插件不必把游戏自己的力反馈直接传过去，也可以用遥测数据自己构建转向力。它有真实的抓地感：车头推头时方向盘变轻，车尾甩出时方向盘会往反打方向拉。

它还能解放方向盘的转速灯和屏幕。[原因](force-and-lights.md)。

## 在哪些游戏里有效

- Forza Motorsport (2023) 和 Forza Horizon 4、5、6。按游戏单独开启，而且需要先把 Forza 的遥测数据指向插件（[怎么做](forza-setup.md)）。
- Farming Simulator 22 和 25，插件在这里用自己的力完全替换游戏的力反馈。它会自己启用。安装[我们的增强遥测模组](farming-sim.md)是可选的，但能加上地面质感、农具反应效果和腾空压低。

## 在 Forza 里打开之前

把那个游戏自己的力反馈和震动都设为 **0**，让插件成为方向盘上唯一的力。

> [!WARNING]
> 两路力互相打架，手感会又跳又嗡。FFB 页检测到打架时会警告你，但这个问题避免起来比诊断起来容易。

## 简单和高级

插件的**简单**和**高级**开关（[怎么用](tuning-effects.md)）在这里同样适用。简单模式会显示你的游戏里大多数人会改的设置。无论哪种模式，每个设置的说明都在它的提示里，而调节某个功能的滑块会在那个功能打开后出现。
