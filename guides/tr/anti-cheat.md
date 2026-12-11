---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Hile korumaları açısından güvenli mi?

Evet. TF4ALL'un desteklediği her simülatörde eklenti tamamen oyunun dışında çalışır. **Asla** kod enjekte etmez, oyun belleğini okumaz ya da belleğe yazmaz ve oyuna hiçbir şekilde kanca (hook) takmaz.

Bunun yerine yaptıkları:

- Direksiyonunuzla USB üzerinden iletişim kurar.
- Oyunun zaten yayınladığı telemetriyi SimHub, paylaşılan bellek ya da UDP üzerinden okur.
- Oyun sesini Windows'un kendi loopback özelliği üzerinden yakalar.

Bir oyunun yerleşik Trueforce desteğini kapatmak isterseniz, bu işlem oyun başlamadan önce bir yapılandırma dosyası düzenlenerek ya da bir ayar değiştirilerek yapılır. Asla çalışan oyuna dokunarak yapılmaz.

Assetto Corsa köprüsü bir Custom Shaders Patch betiğidir ve CSP tarafından, CSP'nin kendi FFB ince ayarlarıyla aynı şekilde yüklenir. Eklenti oyun işlemine asla dokunmaz ve Assetto Corsa'da hile koruması yoktur.

Farming Simulator telemetri modu da aynı şekilde çalışır: oyunun kendi mod listesinde işaretlediğiniz normal bir moddur ve oyunun başka türlü yayımlamadığı fizik verilerini gönderir. İkisi de eklenti tarafından enjekte edilmez: oyun modu kendi mod listesinden yükler, CSP betiği yükler ve hiçbir şey çalışan bir işlemin içine uzanmaz.
