---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 自带 Trueforce 的游戏

有几款游戏在 PC 上自己就带了 Trueforce。在这些游戏里，插件默认是**仅 Lightsync**，而不是和游戏争抢方向盘上的同一个通道。

如果你宁愿自己调手感，而不是接受游戏写死的那一套，也可以从游戏手里接管：先关掉游戏自己的 Trueforce，再把面板顶部的模式设为**正常**。

> [!WARNING]
> 滑块拉到 0 并不等于关闭。这些游戏里有几款即使在 0 时也让 Trueforce API 保持运行。插件能在 USB 采集里看到那路数据流：如果你选**正常**时它还在，插件会在本次会话里退回“仅 Lightsync”，而不是在旁边一起发出啸叫，状态面板也会说明这一点。只有真正的开关或配置项才会把方向盘交出来。

有真正关闭开关的游戏：

- iRacing：在 `app.ini` 里设 `loadTrueForceAPI=0`（[完整设置](iracing-setup.md)）
- Dirt Rally 2.0：游戏内的 Trueforce 开/关开关
- GRID (2019)：游戏内的 Trueforce 开/关开关
- Automobilista 2：Steam 启动选项 `disableTF`
- Le Mans Ultimate：在 Settings > Controls > Force Feedback 下把 **Vendor Specific Force Feedback** 关掉（[完整设置](lmu-setup.md)）

Assetto Corsa Competizione、EVO 和 Rally 只有滑块，目前还没人找到关闭开关，所以插件在这些游戏里不插手。普通的 Assetto Corsa 根本不属于这类游戏：它没有 Trueforce，所以插件在里面照常运行，并直接读取它的遥测数据。

完整的表格，包括还没人测试过的游戏，在 [GitHub 上的 README](https://github.com/Mhytee/Trueforce-For-All#readme) 里。
