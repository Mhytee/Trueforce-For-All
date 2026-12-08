---
lang: ja
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# なぜUSBPcapが必要で、それは安全ですか？

USBPcapはオープンソースのUSBキャプチャドライバーで、インストーラーに同梱されています。

プラグインはこれを使ってホイール自身のフォースフィードバックの通信をUSBバスから読み取り、そのフォースをTrueforceストリームに載せます。プラグインがホイールを動かしている間も通常のフォースフィードバックが生きているのは、このおかげです。これがないとゲーム中のホイールは手ごたえを失い、Trueforceのエフェクトだけが残ります。

一部のシムはフォースをプラグインに直接渡すので、そのためのキャプチャは不要です。iRacing、RaceRoom、Le Mans Ultimate、そしてTF4ALL CSP Bridgeを使ったAssetto Corsaです。

キャプチャはホイール上の2本目のTrueforceストリームも見張っています。プラグインが[ゲーム自身のTrueforce](native-trueforce.md)に道を譲るべきときがわかるのは、このためです。

USBPcapが読むのはこのPC上のUSB通信だけで、キャプチャしたものがPCの外に出ることはありません。通常はホイールの通信だけを聞いています。一部のホイールでは、プラグインがキャプチャをUSBコントローラー全体に広げ、その中からホイールの通信を自分で選び出す必要があります。そうしたときは、FFBパススルーのステータス行に「**(whole-bus)**」と表示されます。USBPcapはこのプロジェクト以外でも広く使われており、いつでも単独でアンインストールできます。

ゲーム中にホイールの手ごたえがなくなった場合、たいていの原因はUSBPcapです。[フォースフィードバック：弱い、手応えがない、または無反応](ffb-not-working.md)で手順を説明しています。
