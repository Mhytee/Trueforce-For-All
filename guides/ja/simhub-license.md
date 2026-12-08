---
lang: ja
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# SimHubにお金を払う必要がありますか？

いいえ。SimHubは無料で、プラグインはライセンスなしで動作します。

ライセンスで変わるのは**テレメトリーのレート**です。プラグインが直接読まないゲームでは数値がSimHub経由で届き、ライセンスがないとそのフィードは10 Hzで動きます。すべてのエフェクトはその数値から組み立てられるので、10 Hzでは数値が目に見える段差で届き、感触が粗くなります。ライセンスがあれば60 Hzに上がり、大きな向上です。

Assetto Corsa、Forzaの各タイトル、Farming Simulatorは、代わりにプラグインがそれぞれのレートで直接読むことができ、ライセンスは関係ありません。そのうち2つは先にセットアップが必要です。

- Forzaは、[Data Outをオンにしてプラグインに向けた](forza-setup.md)ときに初めてテレメトリーを送ります。それまでプラグインはSimHubのフィードに頼り、レートもライセンスどおりになります。
- Farming Simulatorも同じ理由で、[TF4ALL Enhanced Telemetryモッド](farming-sim.md)のインストールが必要です。

Assetto Corsaはこのために何も必要ありません。ゲームが起動するとすぐに直接読み取られます。

iRacingはその中間です。iRacingが渡すステアリングのフォースは、シム自身が公開するトルクからプラグインに届くので、引き継ぎとその上のエフェクトはどちらの場合も動きます。それ以外の数値は引き続きSimHub経由で届くので、ほかのゲームとまったく同じようにライセンスでレートが上がります。RaceRoomとLe Mans Ultimateも同様です。
