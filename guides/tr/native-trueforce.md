---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Yerleşik Trueforce destekli oyunlar

Birkaç oyun, PC'de Trueforce desteğini kendisi sunar. Eklenti bu oyunlarda, direksiyondaki aynı kanal için oyunla çekişmek yerine varsayılan olarak **Yalnızca Lightsync** modunda çalışır.

Oyunun sabit olarak sunduğu her şeyi kabul etmek yerine hissi kendiniz ayarlamayı tercih ederseniz kontrolü oyundan devralabilirsiniz: oyunun kendi Trueforce'unu kapatın, ardından panelin üstündeki modu **Normal** olarak ayarlayın.

> [!WARNING]
> 0'a getirilmiş bir kaydırıcı, kapalı anlamına gelmez. Bu oyunların birçoğu sıfırda bile Trueforce API'sini etkin tutar. Eklenti bu akışı USB yakalamada görebilir: **Normal** modunu seçtiğinizde akış hâlâ oradaysa eklenti, onun yanında uğultu çıkarmak yerine oturum boyunca Yalnızca Lightsync moduna geri döner ve durum paneli de bunu belirtir. Direksiyonun kontrolünü yalnızca gerçek bir anahtar veya bir yapılandırma ayarı devreder.

Gerçek bir kapatma anahtarının bulunduğu oyunlar:

- iRacing: `app.ini` içinde `loadTrueForceAPI=0` ([tam kurulum](iracing-setup.md))
- Dirt Rally 2.0: oyun içi bir Trueforce açma/kapama anahtarı
- GRID (2019): oyun içi bir Trueforce açma/kapama anahtarı
- Automobilista 2: `disableTF` Steam başlatma seçeneği
- Le Mans Ultimate: Settings > Controls > Force Feedback altında **Vendor Specific Force Feedback** kapalı ([tam kurulum](lmu-setup.md))

Assetto Corsa Competizione, EVO ve Rally bir kaydırıcı sunar ama kimsenin bulabildiği bir kapatma anahtarı sunmaz; bu yüzden eklenti bu oyunlarda karışmaz. Orijinal Assetto Corsa ise bu oyunlar arasında hiç yer almaz: Trueforce desteği içermez, bu nedenle eklenti orada normal şekilde çalışır ve telemetrisini doğrudan okur.

Henüz kimsenin test etmediği oyunlar dahil tam tablo, [GitHub'daki README dosyasında](https://github.com/Mhytee/Trueforce-For-All#readme) yer alır.
