---
lang: ja
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Forza

Forzaはテレメトリーを**1か所にしか**送りません。プラグインが最大限に働くには、その送り先をSimHubではなくプラグインにする必要があります。

プラグインに直接向けると、テレメトリーにはより細かい路面の質感や空中の感覚が含まれ、[テレメトリーベースFFB](telemetry-ffb.md)を動かすのに十分な情報が届きます。SimHub経由でもプラグインは動きますが、組み立てに使える材料は少なくなります。

## Forzaの送り先をプラグインにする

1. Forzaで**Settings**を開き、**HUD and Gameplay**に進んで**UDP Race Telemetry**を探します。
2. **Data Out**をONにします。
3. **DATA OUT IP ADDRESS**を`127.0.0.1`にします。
4. **DATA OUT IP PORT**を、「設定」タブにあるプラグインのUDPテレメトリー設定の**ポート**欄と同じ値にします。変更していなければ`5300`です。

動作すると、**状態**の行でパケット数が数え始めます。ゼロのままなら、「**パケットが届きませんか？**」を開くと、順番に対処法が書かれています。
