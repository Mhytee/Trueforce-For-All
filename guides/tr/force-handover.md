---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Kuvvet devri

Bazı simülatörler hesapladıkları direksiyon kuvvetini dışarıya sunar. Bunu yapanlarda eklenti, kuvveti USB bağlantısından yakalamak yerine okur ve Trueforce üzerinden direksiyona taşır. His simülatörün kendi hissi olarak kalır, eklentinin efektleri de üstüne eklenir.

Bu, eklentinin direksiyon kuvvetini kendisinin oluşturduğu [Telemetri Tabanlı FFB](telemetry-ffb.md) özelliğinin tersidir. İkisi de FFB sekmesinde yer alır ve sekme, ifadelerini bulunduğunuz oyuna göre değiştirir.

## Nerede çalışır

- **iRacing**: kendi kuvvet geri bildirimi kapalıyken bile direksiyon torkunu sunmaya devam eder. [Kurulum](iracing-setup.md).
- **RaceRoom**: direksiyon kuvvetini telemetride sunar. [Kurulum](raceroom-setup.md).
- **Le Mans Ultimate**: direksiyon mili torkunu paylaşımlı belleğinde sunar. [Kurulum](lmu-setup.md).
- **Assetto Corsa**: [TF4ALL CSP Bridge](csp-bridge.md) üzerinden. Köprü, oyunun kuvvetini oyun içi kazancınız ve tüm CSP ince ayarları uygulandıktan sonraki son hâliyle devreder. [Kurulum](assetto-corsa-setup.md).

## Neden devredilir

Bu sayede direksiyonun diğer yüzeylerini de kontrol edebiliriz. Devir ışıkları ve Dinamik OLED, oyunun kuvvetiyle aynı kanalı paylaşır; bu yüzden onları kullanmak normalde kuvveti keser. Kuvveti eklenti taşıdığında kesilecek bir şey kalmaz. [Neden](force-and-lights.md).

## Kurulum her simülatörde farklıdır ve birinden diğerine taşınmaz

iRacing'de güç ayarını 0 **yapmayın**: eklenti bu sayıyı okur ve 0 değeri sizi cansız bir direksiyonla bırakır. Kuvvet geri bildirimini kapatın ve sayıya dokunmayın.

RaceRoom'da kuvvet geri bildirimini devre dışı bırakın. Yoğunluk kaydırıcısı olduğu yerde kalabilir.

Le Mans Ultimate'ta Vendor Specific Force Feedback ayarını Off yapın ve gücü olduğu gibi bırakın.

Başka bir simülatörün ayarlarını yeniden kullanmak yerine o simülatörün kendi kurulum rehberini izleyin.
