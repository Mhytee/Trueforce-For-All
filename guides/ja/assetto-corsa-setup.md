---
lang: ja
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Assetto Corsa

Assetto Corsaは、自身のフォースフィードバックをプラグインに渡すことができます。ホイールは調整したとおりの感触になり、動的OLEDディスプレイやLIGHTSYNCパターンの変更もフォースを途切れさせずに動き続けます。これにはCustom Shaders Patch（CSP）と、プラグインが代わりにインストールする小さなスクリプト、TF4ALL CSP Bridgeが必要です。（[ブリッジとは](csp-bridge.md)）

## インストール

「設定」を開き、**ゲームのmod**のセクションでTF4ALL CSP Bridgeの**インストール**をクリックします。プラグインはAssetto Corsaを初めて検出したときにもインストールを提案し、ヘルプのガイドにも同じボタンがあります。どれも同じことをします。

1. Assetto Corsaのインストール先を見つけます。
2. ブリッジのスクリプトを`Assetto Corsa\extension\lua\ffb-postprocess\tf4all`にコピーします。
3. CSPのFFB Tweaksでそれを選択します。

先にContent Managerを閉じてください。Content ManagerはFFB Tweaksページの独自のコピーを持っていて、外部からの変更をそれで上書きしてしまうため、Content Managerが開いている間、プラグインはスクリプトのインストールや削除を拒否します。閉じてから**再試行**をクリックしてください。

そのあとAssetto Corsaを一度再起動してください。CSPはスクリプトを起動時にしか読み込みません。以降は自動です。スクリプトがインストールされていればプラグインはゲーム自身のフォースを使い、なければUSBキャプチャに切り替えます。

ゲーム内のフォースフィードバックのゲインは好みの位置のままにしてください。プラグインはゲームが仕上げたフォース（ゲインとすべてのCSPのFFB調整を経たもの）を読むので、調整がそのまま伝わります。FFBClipを使うか自分の判断で、クリッピングせずに範囲を使い切るゲインを設定してください。

## 「スクリプトがすでに選択されている」と表示された場合

CSPで同時に使えるFFBポストプロセス用スクリプトは1つだけです。FFB Tweaksですでに別のスクリプトを選択してオンにしている場合、インストールは中止され、設定はそのまま残ります（選択されていてもオフになっているスクリプトは数えません）。選択肢は2つです。

- **自分のスクリプトを残す。** プラグインは通常のUSB経由で引き続き動作するので、フォースフィードバックは問題ありません。Assetto CorsaでOLEDとパターン変更の利点が得られないだけです。
- **ブリッジに切り替える。** Content ManagerでSettings、Custom Shaders Patch、FFB Tweaksを開き、追加のポストプロセス用スクリプトとして`tf4all`を選びます（または既存のものをオフにします）。そのあと、もう一度**インストール**をクリックします。

CSPのFFB調整そのもの（アンダーステア効果、ダンパー、縁石など）はポストプロセス用スクリプトではありません。プラグインはそれらが適用されたあとのフォースを読むので、どちらの場合も動き続けます。

## 削除する

ゲームのmodセクションの**削除**は、Assetto Corsaからスクリプトを削除し、CSPのFFB Tweaksでの選択を外します。フォースフィードバックはUSBキャプチャで引き続き動作します。スクリプトは次にゲームを起動したときから読み込まれなくなります。

## 手動インストール

プラグインがAssetto Corsaのインストール先を見つけられない場合（たとえばSteam版以外）は、スクリプトを手動でインストールします。

1. [GitHubのプロジェクト](https://github.com/Mhytee/Trueforce-For-All)の`gamemods/AssettoCorsaCsp`から`tf4all`フォルダーをダウンロードし、`Assetto Corsa\extension\lua\ffb-postprocess`にコピーします。
2. Content ManagerでSettings、Custom Shaders Patch、FFB Tweaksを開き、追加のポストプロセス用スクリプトとして`tf4all`を選択します。
3. セッションを開始して走ります。
