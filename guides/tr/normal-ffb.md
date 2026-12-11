---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Bu, normal kuvvet geri bildirimimi değiştirir veya onun yerini alır mı?

Siz istemedikçe hayır. Varsayılan olarak direksiyonunuzun kendi kuvvet geri bildirimi, ayarlarınız korunarak tıpkı önceden olduğu gibi iletilir ve eklentinin efektleri onun üzerine katman olarak eklenir.

İstisna, oyunun kuvvetini doğrudan aktarmak yerine direksiyon kuvvetini bilinçli olarak telemetriden oluşturan **Telemetri Tabanlı FFB**'dir:

- **Forza** oyunlarında siz açana kadar kapalı kalır.
- **Farming Simulator**'da kendiliğinden çalışır, çünkü yerini aldığı merkezleme yayı oyunun sunduğu tek şeydir.

**iRacing**'de ve TF4ALL CSP Bridge ile **Assetto Corsa**'da kuvvet simülatörün kendi kuvvetidir; doğrudan eklentiye devredilir ve direksiyona taşınır, bu yüzden tam sizin ayarladığınız gibi hissedilir. **RaceRoom** ve **Le Mans Ultimate** da kuvvetlerini aynı şekilde devreder, ancak sundukları şey kendi güç ayarlarından önceki kuvvettir; bu yüzden ağırlık bunun yerine eklenti tarafında ayarlanır. ([Kuvvet devri nasıl çalışır](force-handover.md).)
