---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Le Mans Ultimate

Le Mans Ultimate 会在共享内存里发布它算出来的转向扭矩。打开这个之后，插件会读取这个扭矩，自己把它送到方向盘，并在上面叠加效果，你的转速灯和方向盘屏幕也不会再打断它。

三步：

1. 在游戏里，**Settings > Controls > Force Feedback**：把 **Vendor Specific Force Feedback** 设为 Off。那是游戏自带的 Trueforce，它开着时插件会退到“仅 Lightsync”。力反馈强度和各项效果可以保持原样。
2. **Settings > Wheel and Pedals > Calibration**：把 **Use LEDs** 关掉，这样游戏就不再驱动方向盘的灯光，插件的转速灯和屏幕才能接手。
3. 在 FFB 页上勾选**接管 Le Mans Ultimate 的力反馈**。（[它的作用](force-handover.md)。）

先启动 SimHub，再启动游戏。如果灯光或屏幕没反应，通常就是这个原因。

SimHub 必须在读取这个游戏：在 SimHub 的 Games 页面上，Le Mans Ultimate 必须显示为已配置。SimHub 通过它装进游戏里的一个插件来读取游戏，没有它的话，插件会像暂停时一样让方向盘保持松开。

## 把力度调对

干净地跑几圈。当 FFB 页上**车辆峰值力**旁边的**自动**按钮显示出一个数字时，按下它。那是这辆车推出的峰值，单位 Nm，每辆车各自保存。调低让车感觉更重，调高让它更轻。

不想打开面板也能改：在控制页上把**自动力度**和**峰值力增大**、**峰值力减小**绑定到任意控件。（[可以绑定什么](bindings.md)。）

## 软限位

游戏不报告方向盘的转角，所以插件会在每辆车稳定过弯的头几秒里，测量车辆的打满位置落在方向盘行程的哪里。在那之前，方向盘可以越过打满位置自由转动。

## 停着的方向盘

这种方式会丢掉游戏的驻车阻力，所以插件会加上自己的：停车时扎实，随着车速增加而消失。在 FFB 页的**静止摩擦**里调节它，如果还想要回中的拉力，在那里勾选**静止弹簧**。

## 恢复原样

取消勾选。只要 Vendor Specific Force Feedback 仍然是关的，Le Mans Ultimate 就会像以前一样回到 USB 采集。
