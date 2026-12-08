---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# iRacing

这会在 iRacing 里打开插件的效果、转速灯和方向盘屏幕。力仍然是 iRacing 自己的：由模拟器继续计算，插件把它送到方向盘。

在设置好之前，插件在 iRacing 里保持**仅 Lightsync**，不去碰模拟器。如果方向盘的灯能接受方案，它仍会把方案设成和你所开的车匹配。四步，一次就好：

1. 在 iRacing 关闭的状态下，打开 `Documents\iRacing\app.ini`，设置 `loadTrueForceAPI=0`。
2. 启动 iRacing，在选项里把它的力反馈设为**关**。强度数值保持原样：插件会读取这个数值并按它缩放模拟器的力，所以设成 0 会让方向盘完全没力。
3. 把面板顶部的模式设为**正常**。
4. 在 FFB 页上勾选**接管 iRacing 的力反馈**。（[它的作用](force-handover.md)。）

如果之后方向盘还是没动静，说明 iRacing 的两个开关（第 1 和第 2 步）里还有一个开着。

同一页上还有 iRacing 专用的、在车辆转向极限处的软限位，以及路肩冲击缓和，两者默认都开启，各有自己的强度。

## 同时运行 MAIRA

不支持同时运行 MAIRA 和 TF4ALL。关闭 MAIRA，准备好后再把模式设为**正常**。

让两者一起工作需要 MAIRA 那边做改动。我们已经把改动提供给 MAIRA 的作者，正在等回音。
