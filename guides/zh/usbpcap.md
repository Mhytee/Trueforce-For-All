---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 为什么它需要 USBPcap，那安全吗？

USBPcap 是一个开源的 USB 采集驱动，随我们的安装程序附带。

插件用它从 USB 总线上读取方向盘自己的力反馈通信，这样就能把那份力带进 Trueforce 数据流。正是它让插件驱动方向盘时你平常的力反馈依然存在。没有它，游戏里方向盘会变得软绵绵的，只剩下 Trueforce 效果。

有些模拟器会把力直接交给插件，不需要为此采集：iRacing、RaceRoom、Le Mans Ultimate，以及装了 TF4ALL CSP Bridge 的 Assetto Corsa。

采集也会留意方向盘上的第二路 Trueforce 数据流，插件就是靠这个知道何时该给[游戏自带的 Trueforce](native-trueforce.md) 让路。

它读取的是这台电脑上的 USB 通信，采集到的任何东西都不会离开这台机器。平时它只监听你的方向盘。在某些方向盘上，插件需要把采集范围扩大到整个 USB 控制器，再自己从中挑出方向盘的通信。这时 FFB 直通的状态行会显示 **(whole-bus)**。USBPcap 在这个项目之外也被广泛使用，你随时可以单独卸载它。

如果游戏里方向盘变得软绵绵的，通常原因就是 USBPcap：[力反馈：发软、太弱，或者完全没有](ffb-not-working.md)会一步步带你排查。
