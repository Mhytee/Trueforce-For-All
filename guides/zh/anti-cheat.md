---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 这对反作弊安全吗？

是的。对于 TF4ALL 支持的每一款模拟器，插件都完全在游戏之外运行。它**从不**注入代码、读写游戏内存，也不以任何方式挂钩游戏。

它做的是这些：

- 通过 USB 和你的方向盘通信。
- 通过 SimHub、共享内存或 UDP，读取游戏本来就在广播的遥测数据。
- 通过 Windows 自带的环回采集游戏音频。

如果你选择关掉游戏自带的 Trueforce，那也是在启动前编辑配置文件或切换一个设置来完成的，绝不会去碰正在运行的游戏。

Assetto Corsa 桥接是一个 Custom Shaders Patch 脚本，由 CSP 加载，方式和它自己的 FFB 调整一样。插件从不碰游戏进程，而且 Assetto Corsa 没有反作弊。

Farming Simulator 的遥测模组也是同样的方式：它是一个你在游戏自己的模组列表里勾选的普通模组，发送游戏本来不公开的物理数据。两者都不是插件注入的：模组由游戏从模组列表加载，脚本由 CSP 加载，没有任何东西伸进正在运行的进程。
