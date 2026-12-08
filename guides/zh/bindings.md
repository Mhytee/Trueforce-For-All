---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 按键绑定

你会为了改动而打开这个面板的大多数东西，都可以改成放到一个控件上，边开边改。绑定都在**控制**页上。

SimHub 能识别的任何东西都可以：方向盘按键、按键盒、键盘按键、手柄、Stream Deck。在那一页上点一个栏位，按下你想用的控件，绑定就完成了。绑定由 SimHub 保存，而不是存在你的预设里，所以它们会跟着你换车换游戏，不会在你手底下变来变去。

## 强度，方向盘自己的旋钮不再管它

插件驱动方向盘时，方向盘上的 Trueforce 旋钮就不再起作用，所以开起来之后要改强度，就用**主增益增大**和**主增益减小**。（[旋钮为什么不响应](weak-effects.md)。）

**每按一次的步长**设置每按一下移动多少。主增益限制在 0 到 2 之间。

## 切换灯光库

你的方向盘能存五个方案，而库里想存多少就存多少，所以在比赛中轮换其余方案靠的就是**下一个转速灯方案**（以及上一个）。没有绑定也能换方案，但只能在这个面板里换，而关键时刻你并不在这里。（[库以及它是怎么换进去的](light-patterns.md)。）

## 列表里的其余项目

- **遥测 FFB 增大／减小。** 在插件自己构建力的游戏里，那个力的强度。（[那是什么](telemetry-ffb.md)。）
- **自动力度。** 从盘圈上运行当前游戏的自动力度校准：在 iRacing 和 Le Mans Ultimate 里，它根据学到的峰值设置最大力；在 RaceRoom 里，它根据观察到这辆车推出的峰值设置车辆上限；在 Forza 里，它会重置自动强度的学习，让强度按这辆车重新找平。按一下就好，不用去设置里转一圈。
- **方向盘 OLED 下一屏／上一屏。** 翻看方向盘屏幕的各页。
- **下一个／上一个 Dash 标签。** 翻看手机 Dash 的各个标签，这样可以用按键操作，不用伸手去够。
- **峰值力增大／减小。** iRacing 和 Le Mans Ultimate 里的满量程力：方向盘削波时调高，车感觉太弱时调低。在 RaceRoom 里，同一对按键调的是车辆上限，方向正好相反，所以增大会让车对方向盘压得更重，减小会让它更轻。（[iRacing 设置](iracing-setup.md)、[Le Mans Ultimate 设置](lmu-setup.md)、[RaceRoom 设置](raceroom-setup.md)。）

这些每一项也都会出现在 SimHub 自己的 Controls and events 列表里的 Trueforce For All 下面，如果你更想从那里绑定也可以。
