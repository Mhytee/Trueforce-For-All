---
lang: zh
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Assetto Corsa

Assetto Corsa 可以把它自己的力反馈交给插件。方向盘的手感和你调的完全一样，动态 OLED 显示和 LIGHTSYNC 方案的切换也能继续工作，不会打断力。这需要 Custom Shaders Patch（CSP）和一个小脚本，也就是插件会替你安装的 TF4ALL CSP 桥接。（[桥接是什么](csp-bridge.md)。）

## 安装

打开“设置”，找到**游戏模组**部分，在 TF4ALL CSP 桥接上点**安装**。插件第一次发现 Assetto Corsa 时也会提议安装，帮助指南里也有同样的按钮。它们做的事情都一样：

1. 找到你的 Assetto Corsa 安装位置。
2. 把桥接脚本复制到 `Assetto Corsa\extension\lua\ffb-postprocess\tf4all`。
3. 在 CSP 的 FFB Tweaks 下选中它。

先关闭 Content Manager。它会保留一份自己的 FFB Tweaks 页面副本，并用它覆盖外部的改动，所以 Content Manager 开着时插件会拒绝安装或移除脚本；关掉它，再点**重试**。

然后重启一次 Assetto Corsa，因为 CSP 只在启动时读取脚本。从那以后一切都是自动的：只要脚本装着，插件就使用游戏自己的力；没装时，插件就退回到 USB 采集。

游戏内的力反馈增益保持在你喜欢的位置。插件读取的是游戏最终的力（经过你的增益和所有 CSP FFB 调整之后），所以你的调校会原样传过来。用 FFBClip 或你自己的判断，设一个能用满范围又不削波的增益。

## 如果安装时提示已经选中了一个脚本

CSP 一次只允许一个 FFB 后处理脚本。如果你已经在 FFB Tweaks 下选中并打开了一个，安装就会停下，你的设置保持不动（选中了但关着的脚本不算）。你有两个选择：

- **保留你的脚本。** 插件仍然通过它平常的 USB 路径工作，所以你的力反馈没问题。只是在 Assetto Corsa 里得不到 OLED 和方案切换方面的好处。
- **换成桥接。** 在 Content Manager 里打开 Settings、Custom Shaders Patch、FFB Tweaks，把 `tf4all` 选为附加的后处理脚本（或者把现有的那个关掉），然后再点一次**安装**。

CSP 的 FFB 调整本身（转向不足效果、阻尼、路肩等等）并不是后处理脚本。无论哪种情况它们都继续工作，因为插件读取的是它们生效之后的力。

## 移除

游戏模组部分里的**移除**会把脚本从 Assetto Corsa 里删掉，并在 CSP 的 FFB Tweaks 里取消选中。你的力反馈会通过 USB 采集继续工作。脚本会在下次游戏启动时停止加载。

## 手动安装

如果插件找不到你的 Assetto Corsa 安装位置（比如非 Steam 版），就手动安装脚本：

1. 从 [GitHub 上的项目](https://github.com/Mhytee/Trueforce-For-All) 的 `gamemods/AssettoCorsaCsp` 下载 `tf4all` 文件夹，复制到 `Assetto Corsa\extension\lua\ffb-postprocess`。
2. 在 Content Manager 里打开 Settings、Custom Shaders Patch、FFB Tweaks，把 `tf4all` 选为附加的后处理脚本。
3. 开始一个赛段，开起来。
