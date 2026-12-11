---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# SimHub için ödeme yapmam gerekir mi?

Hayır. SimHub ücretsizdir ve eklenti lisans olmadan da çalışır.

Lisansın değiştirdiği şey **telemetri hızıdır**. Eklentinin doğrudan okumadığı oyunlarda veriler SimHub üzerinden gelir ve lisans olmadan bu veri akışı 10 Hz'de çalışır. Her efekt bu verilerden oluşturulur; bu yüzden 10 Hz'de veriler belirgin basamaklar halinde gelir ve his kaba olur. Lisans bunu 60 Hz'e çıkarır, bu da büyük bir sıçramadır.

Assetto Corsa, Forza oyunları ve Farming Simulator ise eklenti tarafından kendi hızlarında doğrudan okunabilir ve bunlarda lisansın hiçbir etkisi yoktur. Bunlardan ikisi önce kurulum gerektirir:

- Forza, telemetrisini ancak [Data Out açılıp eklentiye yönlendirildiğinde](forza-setup.md) gönderir. O zamana kadar eklenti, lisansa bağlı hızıyla birlikte SimHub'ın veri akışına geri döner.
- Farming Simulator için de aynı nedenle [TF4ALL Enhanced Telemetry modunun](farming-sim.md) kurulu olması gerekir.

Assetto Corsa bunun için hiçbir şey gerektirmez: oyun başlar başlamaz doğrudan okunur.

iRacing ikisinin arasında kalır. Devrettiği direksiyon kuvveti eklentiye simülatörün kendi yayımladığı tork verisinden ulaşır; bu yüzden kuvvet devri ve onun üzerine eklenen efektler lisanslı ya da lisanssız çalışır. Diğer verileri ise yine SimHub üzerinden gelir, bu yüzden lisans bunların hızını da başka her yerde olduğu gibi artırır. Aynı durum RaceRoom ve Le Mans Ultimate için de geçerlidir.
