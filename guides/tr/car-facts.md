---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Araç bilgileri

Araç bilgileri, sürdüğünüz araç hakkında doğru olan şeylerdir: adı, motor tipi ve kırmızı çizgisinin nerede başladığı. Bir ön ayara değil araca aittir ve eklentinin en üstünde yer alır.

Bu bilgileri üç şey okur. **Motor darbesi** ateşleme düzenini motor tipinden oluşturur, **kırmızı çizgi vızıltısı** kırmızı çizgiye ulaştığınız anda devreye girer ve **devir ışıkları** da ona göre yanar.

## Değerler nereden gelir

Bazı oyunlar bu bilgileri eklentiye kendileri bildirir. Bildirmeyen oyunlar için eklentinin kendi araç listesi vardır. Hâlâ eksik kalanlar başkalarının doldurduğu bilgilerden gelebilir; hiçbir yerde bir cevap yoksa eklenti, aracın kullandığını gördüğü devirlerden bir tahmin yapar.

Bir değerin yanındaki yazı, o değerin nereden geldiğini belirtir: oyundan, topluluktan ya da tahmini bir değer olarak. Kendi ayarladığınız bir değerin yanında etiket olmaz, çünkü bunu zaten biliyorsunuz.

## Neleri ayarlayabilirsiniz

- **Araç adı.** Oyunun kötü adlandırdığı ya da hiç adlandırmadığı araçlar için.
- **Motor.** Tek silindirliden dört rotorluya kadar motor tipi. Otomatik seçeneği, silindir sayısına uygun olağan tipi seçer.
- **Kırmızı çizgi.** Devir göstergesinin kırmızıya döndüğü ve vites yükselteceğiniz nokta. **Ayarla** düğmesi bunu kaydeder.
- **Vitese Göre Kırmızı Çizgi.** Belirli viteslerde vites uyarısının farklı bir noktada gelmesi gereken araçlar için. Düzenleyici, eklenti **Gelişmiş** görünüme ayarlandığında gösterilir; görünüm anahtarı **Efektler** sekmesinin en üstündedir ([nasıl çalışır](tuning-effects.md)). Vitese göre değerleri önceden kaydedilmiş bir araçta düzenleyici Basit görünümde de gösterilir.

Önce aracı kısa bir süre sürün. Eklenti motoru telemetriden tanır ve girdiğiniz değeri o motora bağlar; böylece birden fazla motor ayarıyla gelen bir araç, her biri için kendi bilgilerini korur.

## Bilgileri doldurmak herkese yardımcı olur

Bir değer ayarladığınızda bu değer topluluğa sunulur ve o aracı süren bir sonraki kişi hiç uğraşmadan bu değeri alır. Topluluğun cevapları da en başta böyle oluştu. Topluluk özellikleri kapalıyken değer bilgisayarınızda kalır.
