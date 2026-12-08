---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 把 Forza 遥测数据转发给 SimHub

## 让 SimHub 也继续工作

因为 Forza 只发到一个地方，把它指向插件就意味着遥测数据不再到达 SimHub。仪表盘、ShakeIt 低音震动器，凡是 SimHub 靠 Forza 遥测驱动的东西都会安静下来。

转发就是把这些找回来的办法。插件会把收到的每个数据包直接转给 SimHub，这样你既有直连的数据，**又**保留 SimHub 之前做的一切。

有一点不是原样复制。Forza 在回放、倒带和菜单闪过时会把数据包清空，SimHub 会把这理解为游戏断开：仪表盘重置，ShakeIt 在会话中途自己重建。所以对于短于十五秒的空档，插件会在转发的副本里保留最后已知的车辆和发动机信息，SimHub 就会像什么都没发生一样继续工作。

1. 在 SimHub 里，点左侧边栏顶部的 **Home**。它应该显示 Forza 是当前游戏；如果不是，点 **Change game**。打开 **Game config**，记下它显示的 UDP 端口，通常是 `8000`。只看，别改任何东西。
2. 在插件的 UDP 遥测设置里勾选**同时转发给 SimHub**，把转发主机设为 `127.0.0.1`，把转发端口设为那个数字。
3. 开一会儿车，看着**已转发**这一行。一旦它开始计数数据包，SimHub 的仪表盘和震动器就回来了。

如果你在 Forza 里不用 SimHub 做任何事，就让转发保持关闭。
