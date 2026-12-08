---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# SimHub 需要付费吗？

不需要。SimHub 是免费的，插件不需要授权也能工作。

授权改变的是**遥测频率**。对于插件不直接读取的游戏，数据经由 SimHub 到达，没有授权时这路数据以 10 Hz 运行。每个效果都是用这些数据构建的，所以在 10 Hz 时数据是一级一级跳着到达的，手感就会显得粗糙。授权会把它提到 60 Hz，这是很大的提升。

Assetto Corsa、Forza 系列和 Farming Simulator 则可以由插件按它们自己的频率直接读取，授权对它们没有影响。其中两个需要先设置：

- Forza 只有在 [Data Out 打开并指向插件](forza-setup.md)之后才会发送遥测数据。在那之前，插件会退回使用 SimHub 的数据，频率也受授权限制。
- Farming Simulator 出于同样的原因，需要安装 [TF4ALL Enhanced Telemetry 模组](farming-sim.md)。

Assetto Corsa 为此什么都不需要：游戏一启动就会被直接读取。

iRacing 介于两者之间。它交出的转向力来自模拟器自己发布的扭矩，直接到达插件，所以交接和叠加在上面的效果无论如何都能工作。它的其余数据仍然经由 SimHub 到达，所以授权对这些数据的提升和别处完全一样。RaceRoom 和 Le Mans Ultimate 也是如此。
