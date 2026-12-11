---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Kuvvet geri bildirimi: gevşek, zayıf veya sessiz

İşe Ayarlar sekmesindeki **Öz testi çalıştır** düğmesiyle başlayın. Bu test bir deneme vızıltısı gönderir, direksiyona neyin ulaştığını bildirir ve sonunda en çok engel olan tek sorunu adıyla belirtir. O vızıltı sırasında hissettiğiniz şey, aşağıdaki durumlardan hangisinde olduğunuzu gösterir.

## Efektlerimizi hissediyorsunuz ama oyunda direksiyon gevşek

Bu durum [USBPcap](usbpcap.md) kaynaklı bir soruna işaret eder. USBPcap, oyunun kuvvet geri bildirimini USB veri yolundan yakalar. Yakalama yapmadığında oyunun kuvveti direksiyona hiç ulaşmaz, yalnızca efektlerimiz ulaşır.

1. SimHub'ı yönetici olarak çalıştırın: exe dosyasına sağ tıklamak yerine SimHub'ın kendi **Run as administrator** ayarını kullanın, ardından SimHub'ı yeniden başlatın.
2. USBPcap yeni kurulduysa bilgisayarı yeniden başlatın. Yakalama sürücüsü açılışta bağlanır.
3. G HUB'ı sistem tepsisinden kapatın. G HUB, direksiyonun kuvvet geri bildirimine araya girerek el koyabilir.
4. Oyunun kendi kuvvet geri bildiriminin açık olduğunu ve oyunda bu direksiyonun seçili olduğunu kontrol edin.
5. Direksiyonu çıkarıp yeniden takın ya da bir hub veya ön panel bağlantı noktası yerine anakartın arkasındaki bir USB 2.0 bağlantı noktasına takın.

Ayarlar sekmesi USBPcap'in tamamen eksik olduğunu gösteriyorsa, yanındaki **Yeniden kur** düğmesi eklentiyle birlikte gelen yükleyiciyi çalıştırır.

## Direksiyon gevşek ve bu oyun için [Telemetri Tabanlı FFB](telemetry-ffb.md) açık

Bu durumda kuvveti biz oluştururuz ve bunu telemetriden yaparız. Bu telemetri eklentiye ulaşmıyorsa gönderilecek bir şey yoktur ve direksiyon, efektlerle birlikte hafifler.

Telemetri eklentiye ulaşmayı bıraktığında FFB sekmesi bunu bildirir ve bir **Kur…** düğmesi sunar. Ya oyunun telemetrisini eklentiye yönlendirin ya da o oyun için Telemetri Tabanlı FFB'yi kapatıp oyunun kendi kuvvet geri bildiriminin geçmesine izin verin.

## Hiçbir şey hissetmiyorsunuz

Bu, eklentinin direksiyonu sürmediği anlamına gelir.

1. Panelin üstündeki modun Kapalı veya Yalnızca Lightsync değil, **Normal** olduğunu kontrol edin. Bir oyun kendi Trueforce akışını eklentiyle yan yana gönderdiğinde eklenti kendiliğinden Yalnızca Lightsync moduna geçer; bunu bir açılır pencere ve durum bilgisinin altındaki kehribar renkli satır bildirir, çözümü de [Yerleşik Trueforce destekli oyunlar](native-trueforce.md) rehberinde bulabilirsiniz.
2. G HUB'ı sistem tepsisinden tamamen kapatın. Açık kaldığı sürece direksiyonu devralır.
3. Direksiyonun kablosunu çıkarıp yeniden takın.
4. PlayStation G923'te direksiyonu yeniden PC moduna almak için G HUB'ı bir kez açın, sonra tekrar kapatın. Bu direksiyon, yeniden başlatma veya çıkarıp takma sonrasında PC modundan çıkabilir.
5. SimHub'ı yeniden başlatın, ardından Ayarlar sekmesindeki Tanılama bölümünün direksiyonun algılandığını gösterdiğini kontrol edin.

Direksiyon tepki veriyor ama her şey çok hafif hissediliyorsa bu farklı bir sorundur: [Efektler zayıf hissediliyor](weak-effects.md) rehberine bakın.
