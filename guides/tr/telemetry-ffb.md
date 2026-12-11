---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Telemetri Tabanlı FFB

Eklenti, oyunun kendi kuvvet geri bildirimini doğrudan aktarmak yerine direksiyon kuvvetini telemetriden kendisi oluşturabilir. Bunda gerçek bir tutuş hissi vardır: ön taraf kaydığında direksiyon hafifler, arka taraf savrulduğunda ise kontra direksiyon yönüne doğru çeker.

Ayrıca direksiyonunuzun devir ışıklarını ve ekranını da serbest bırakır. [Neden](force-and-lights.md).

## Nerede çalışır

- Forza Motorsport (2023) ile Forza Horizon 4, 5 ve 6. Her oyun için ayrı olarak siz açarsınız ve önce Forza'nın telemetrisinin eklentiye yönlendirilmesi gerekir ([nasıl](forza-setup.md)).
- Farming Simulator 22 ve 25: burada eklenti, oyunun kuvvet geri bildirimini tamamen kendi kuvvet geri bildirimiyle değiştirir. Kendiliğinden devreye girer. [Enhanced Telemetry modumuzu](farming-sim.md) kurmak isteğe bağlıdır, ancak zemin dokusu, ekipmana tepki veren efektler ve havada kısma ekler.

## Forza'da açmadan önce

O oyunun kendi kuvvet geri bildirimini ve titreşimini **0** yapın; böylece direksiyondaki tek kuvvet eklentiden gelir.

> [!WARNING]
> Birbiriyle çekişen iki kuvvet akışı sarsak ve vızıltılı hissettirir. FFB sekmesi bu çekişmeyi algıladığında sizi uyarır, ancak sorundan kaçınmak onu teşhis etmekten daha kolaydır.

## Basit ve Gelişmiş

Eklentideki **Basit** ve **Gelişmiş** görünüm seçimi ([nasıl çalışır](tuning-effects.md)) burada da geçerlidir. Basit görünüm, oyununuzda çoğu kişinin değiştirdiği ayarları gösterir. Her iki görünümde de her ayarın açıklaması araç ipucunda yer alır ve bir özelliği ayarlayan kaydırıcı, o özellik açıldığında görünür.
