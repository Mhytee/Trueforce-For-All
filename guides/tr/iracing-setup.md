---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# iRacing

Bu kurulum, iRacing'de eklentinin efektlerini, devir ışıklarını ve direksiyon ekranını açar. Kuvvet iRacing'in kendi kuvveti olarak kalır: simülatör onu hesaplamaya devam eder, eklenti de onu direksiyona iletir.

Kurulum yapılana kadar eklenti iRacing'de **Yalnızca Lightsync** modunda kalır ve simülatöre dokunmaz. Işıkları desen alabilen bir direksiyonda yine de o deseni sürdüğünüz araca göre ayarlar. Tek seferlik dört adım:

1. iRacing kapalıyken `Documents\iRacing\app.ini` dosyasını açın ve `loadTrueForceAPI=0` olarak ayarlayın.
2. iRacing'i başlatın ve seçeneklerden kuvvet geri bildirimini **kapatın**. Güç değerini olduğu gibi bırakın: eklenti bu değeri okur ve simülatörün kuvvetlerini ona göre ölçekler, bu yüzden orada 0 olursa direksiyon hiç kuvvet vermez.
3. Panelin üst kısmındaki modu **Normal** olarak ayarlayın.
4. FFB sekmesinde **iRacing için kuvvet geri bildirimini devral** kutusunu işaretleyin. ([Ne işe yarar](force-handover.md).)

Sonrasında direksiyon tepki vermezse iRacing'deki iki anahtardan biri (1. ve 2. adım) hâlâ açıktır.

Aynı sekmede iRacing için ayrıca aracın direksiyon dönüş sınırında devreye giren bir yumuşak kilit ve kerb darbesi yumuşatma bulunur; ikisi de varsayılan olarak açıktır ve her birinin kendi gücü vardır.

## MAIRA'yı çalıştırma

MAIRA ile TF4ALL'u aynı anda çalıştırmak desteklenmez. MAIRA'yı kapatın, ardından hazır olduğunuzda modu **Normal** olarak ayarlayın.

İkisinin birlikte çalışabilmesi için MAIRA tarafında değişiklikler gerekiyor. Bu değişiklikleri MAIRA'nın geliştiricisine önerdik ve yanıt bekliyoruz.
