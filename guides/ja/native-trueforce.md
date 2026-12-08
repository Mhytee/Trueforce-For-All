---
lang: ja
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Trueforceにネイティブ対応したゲーム

いくつかのゲームは、PC版で自らTrueforceを搭載しています。そうしたゲームでは、ホイール上の同じチャンネルをゲームと奪い合うのではなく、プラグインは初期状態で**Lightsyncのみ**になります。

ゲームが固定している感触を受け入れるより自分で調整したい場合は、ゲームから引き継ぐこともできます。ゲーム自身のTrueforceをオフにしてから、パネル上部のモードを**通常**にしてください。

> [!WARNING]
> スライダーを0にしてもオフにはなりません。こうしたゲームのいくつかは、0でもTrueforce APIを動かし続けます。プラグインはそのストリームをUSBキャプチャで確認できます。**通常**を選んだときにまだストリームがあれば、プラグインはそれと並んで異音を立てるのではなく、そのセッションの間「Lightsyncのみ」に戻り、ステータスパネルでそう知らせます。ホイールを引き渡せるのは、本物のスイッチか設定ファイルの設定だけです。

本物のオフスイッチがあるゲーム：

- iRacing：`app.ini`で`loadTrueForceAPI=0`（[セットアップ全体](iracing-setup.md)）
- Dirt Rally 2.0：ゲーム内のTrueforceオン/オフスイッチ
- GRID (2019)：ゲーム内のTrueforceオン/オフスイッチ
- Automobilista 2：Steamの起動オプション`disableTF`
- Le Mans Ultimate：Settings > Controls > Force Feedbackにある**Vendor Specific Force Feedback**をオフ（[セットアップ全体](lmu-setup.md)）

Assetto Corsa Competizione、EVO、Rallyにはスライダーしかなく、オフスイッチは今のところ誰も見つけていないため、プラグインはこれらのゲームでは邪魔をしません。無印のAssetto Corsaはそもそもこうしたゲームではありません。Trueforceを搭載していないので、プラグインは通常どおり動作し、テレメトリーを直接読み取ります。

まだ誰もテストしていないタイトルも含めた完全な表は、[GitHubのREADME](https://github.com/Mhytee/Trueforce-For-All#readme)にあります。
