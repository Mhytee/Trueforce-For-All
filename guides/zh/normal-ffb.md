---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 这会改变或替换我平时的力反馈吗？

除非你主动要求，否则不会。默认情况下，你方向盘本来的力反馈会原样传过来，你的设置也都不变，插件的效果是叠加在它上面的。

例外是**遥测驱动的 FFB**，它会特意用遥测数据来构建转向力，而不是把游戏的力直接传过去：

- 在 **Forza** 系列里，它在你打开之前一直是关的。
- 在 **Farming Simulator** 里，它会自己运行，因为它替换掉的那个回中弹簧就是这个游戏能给的全部。

在 **iRacing** 里，以及装了 TF4ALL CSP Bridge 的 **Assetto Corsa** 里，力是模拟器自己的，直接交给插件再送到方向盘，所以手感和你调的完全一样。**RaceRoom** 和 **Le Mans Ultimate** 也用同样的方式交出力，但它们发布的是在自身强度设置之前的力，所以分量要在插件这边设置。（见[交接是怎么工作的](force-handover.md)。）
