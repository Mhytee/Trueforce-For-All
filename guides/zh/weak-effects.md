---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 效果感觉太弱

插件在驱动 Trueforce 时，方向盘上的旋钮就不再起作用了。一旦我们接管了那路数据流，方向盘自己的强度缩放就不在链路里了，所以调高没变化，调低也没变化。

所有强度都改在插件里设置，而且可以绑定到任何控件上，这样你根本不用为此打开面板：见[可以绑定什么](bindings.md)。

在面板里：

- 先调**主增益**，因为它一次把所有东西都抬高。
- 然后调你想加强的那些**单个效果的增益**。

G923 是齿轮传动，天生比 G PRO 和 RS50 安静，所以它通常需要比它们更高的增益。

如果主增益已经很高，感觉还是平淡，问题可能根本不在增益：游戏自己的力不是太小而是缺失的情况，见[力反馈：发软、太弱，或者完全没有](ffb-not-working.md)。
