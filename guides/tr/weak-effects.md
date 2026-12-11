---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Efektler zayıf hissediliyor

Eklenti Trueforce'u sürerken direksiyonun üzerindeki döner düğme hiçbir işe yaramaz. Bu akışı devraldığımız anda direksiyonun kendi yoğunluk ölçeklemesi devreden çıkar; bu yüzden düğmeyi açmak hiçbir şeyi değiştirmez, kısmak da değiştirmez.

Yoğunluğun tamamı bunun yerine eklentide ayarlanır ve herhangi bir kontrole atanabilir, böylece bunun için paneli hiç açmanız gerekmez: [neleri atayabileceğinize](bindings.md) bakın.

Panelde ise:

- Önce **Ana kazanç**, çünkü her şeyi aynı anda yükseltir.
- Ardından daha fazlasını istediğiniz **her efektin kendi kazancı**.

G923 dişli tahriklidir ve doğası gereği G PRO ile RS50'den daha sessizdir, bu yüzden genellikle onlardan daha fazla kazanç ister.

Ana kazanç yüksekken hâlâ cansız hissediliyorsa sorun hiç kazançla ilgili olmayabilir: oyunun kendi kuvvetinin zayıf değil de hiç gelmediği durum için [Kuvvet geri bildirimi: gevşek, zayıf veya sessiz](ffb-not-working.md) rehberine bakın.
