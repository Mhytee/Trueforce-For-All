---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Forza

Forza telemetrisini **yalnızca tek bir yere** gönderir. Eklentinin en iyi şekilde çalışabilmesi için bu yerin SimHub değil, eklenti olması gerekir.

Doğrudan eklentiye yönlendirildiğinde telemetri daha ince bir yol dokusu, havada olma hissi ve [Telemetri Tabanlı FFB](telemetry-ffb.md) özelliğinin çalışması için yeterli veri taşır. Eklenti SimHub üzerinden de çalışır, ancak yararlanabileceği veri daha azdır.

## Forza'yı eklentiye yönlendirin

1. Forza'da **Settings** menüsünü, ardından **HUD and Gameplay** bölümünü açın ve **UDP Race Telemetry** ayarlarını bulun.
2. **Data Out** ayarını ON yapın.
3. **DATA OUT IP ADDRESS** değerini `127.0.0.1` olarak ayarlayın.
4. **DATA OUT IP PORT** değerini eklentinin Ayarlar sekmesindeki UDP telemetri ayarlarında yer alan **Bağlantı noktası** kutusundaki değerle aynı olacak şekilde ayarlayın. Değiştirmediyseniz bu değer `5300` olur.

Çalıştığında **Durum** satırı paketleri saymaya başlar. Sıfırda kalırsa, sırayla uygulanacak çözümler için **Paket alınmıyor mu?** bölümünü açın.
