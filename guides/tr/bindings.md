---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Atamalar

Değiştirmek için bu paneli açacağınız şeylerin çoğu bunun yerine bir kontrole atanabilir ve sürüş sırasında değiştirilebilir. Atamalar **Kontroller** sekmesinde bulunur.

SimHub'ın görebildiği her şey çalışır: bir direksiyon düğmesi, bir buton kutusu, bir klavye tuşu, bir oyun kumandası, bir Stream Deck. O sekmede bir alana tıklayın, istediğiniz kontrole basın; atama yapılmış olur. Atamalar ön ayarınızda değil SimHub tarafından saklanır; bu yüzden siz farkında olmadan değişmez, araçlar ve oyunlar arasında sizinle birlikte gelir.

## Direksiyonun kendi döner düğmesinin artık ayarlamadığı güç

Eklenti direksiyonu yönetirken direksiyondaki Trueforce döner düğmesi hiçbir işe yaramaz; bu yüzden hareket hâlindeyken gücü **Ana kazancı artır** ve **Ana kazancı azalt** ile değiştirirsiniz. ([Döner düğme neden susar](weak-effects.md).)

**Basış başına adım**, her basışın ana kazancı ne kadar değiştireceğini belirler. Ana kazanç 0 ile 2 arasında sınırlanır.

## Işık kitaplığında gezinme

Direksiyonunuz beş desen tutar, kitaplık ise istediğiniz kadarını; bu yüzden oturumun ortasında geri kalanlar arasında **Devir deseni ileri** (ve geri) ile gezinirsiniz. Atama olmadan da deseni değiştirebilirsiniz, ama yalnızca bu panelden; önemli olduğu anda da burada olmazsınız. ([Kitaplık ve desenlerin nasıl değiştirildiği](light-patterns.md).)

## Listenin geri kalanı

- **Telemetri FFB'yi artır / azalt.** Eklentinin kendisinin oluşturduğu kuvvetin gücü, bunu yaptığı oyunlar için. ([Bu nedir](telemetry-ffb.md).)
- **Otomatik kuvvet.** Mevcut oyunun otomatik kuvvet kalibrasyonunu direksiyon simidinden çalıştırır: iRacing ve Le Mans Ultimate'ta öğrenilen tepe değerinden maksimum kuvveti ayarlar, RaceRoom'da aracın maksimum değerini o aracın ulaştığını gördüğü tepe değerinden ayarlar, Forza'da ise otomatik güç öğrenicisini sıfırlar ve güç araç için yeniden dengelenir. Tek basış, ayarlara gitmeye gerek yok.
- **Direksiyon OLED ileri / geri.** Direksiyon ekranının sayfaları arasında gezinir.
- **Gösterge paneli ileri / geri.** Telefondaki gösterge panelinin sekmeleri arasında gezinir; böylece ona uzanmak yerine bir düğmeyle kullanabilirsiniz.
- **Tepe kuvvetini artır / azalt.** iRacing ve Le Mans Ultimate'ta tam ölçek kuvveti: direksiyonda kırpılma varsa artırın, araç zayıf hissettiriyorsa azaltın. RaceRoom'da aynı çift aracın maksimum değerini değiştirir; bu değer ters yönde çalışır, bu yüzden artırmak aracın direksiyondaki yükünü ağırlaştırır, azaltmak ise hafifletir. ([iRacing kurulumu](iracing-setup.md), [Le Mans Ultimate kurulumu](lmu-setup.md), [RaceRoom kurulumu](raceroom-setup.md).)

Oradan atamayı tercih ederseniz, bunların her biri SimHub'ın kendi Controls and events listesinde, Trueforce For All altında da görünür.
