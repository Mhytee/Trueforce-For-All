---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Forza

Forza 只会把遥测数据发到**一个地方**。要让插件发挥最大作用，这个地方必须是插件，而不是 SimHub。

直接指向插件时，遥测数据会带来更细的路面质感、腾空的感觉，并且足够让[遥测驱动的 FFB](telemetry-ffb.md)运行。经过 SimHub 时插件也能工作，只是可用的材料更少。

## 把 Forza 指向插件

1. 在 Forza 里打开 **Settings**，再进入 **HUD and Gameplay**，找到 **UDP Race Telemetry**。
2. 把 **Data Out** 设为 ON。
3. 把 **DATA OUT IP ADDRESS** 设为 `127.0.0.1`。
4. 把 **DATA OUT IP PORT** 设成和“设置”页上插件 UDP 遥测设置里的**端口**框一致。如果你没改过，就是 `5300`。

一旦生效，**状态**这一行就会开始计数数据包。如果一直是零，打开**收不到数据包？**，按顺序看解决办法。
