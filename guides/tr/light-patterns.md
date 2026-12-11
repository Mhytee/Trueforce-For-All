---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Işık desenleri

## Desen oluşturma ve değiştirme

**LIGHTSYNC & OLED** sekmesinde **Düzenle** ve **Yeni** düğmeleri desen seçicinin yanında durur. İkisi de hemen altında **Desen Düzenleyici** bölümünü açar; bölümün başlığını kapattığınızda yeniden gizlenir. Direksiyonun dört yerleşik taraması değiştirilemez, bu yüzden bunlardan birinde **Düzenle** düğmesi, aynı şekilde dolan ve size ait bir kopya açar.

## İlk beş deseniniz direksiyonun kendisine kaydedilir

Bir deseni ilk beşe taşıyın, sıralarını değiştirin veya zaten orada olan birini düzenleyin; direksiyon da buna göre güncellenir. Desenler, SimHub kapalıyken ve başka oyunlarda da direksiyonda kalır. Direksiyonda listenizde olmayan bir desen varsa (örneğin G HUB'da değiştirilmiş bir desen), üzerine yazılmaz, listenizdeki aynı sıraya eklenir.

## Kitaplığın geri kalanı için SimHub'ın açık olması gerekir

Direksiyon kendi başına yalnızca beş desen saklar. Genişletilmiş kitaplıkta desenler arasında geçiş yapmak için **Devir deseni ileri** komutunu SimHub'ın görebildiği herhangi bir kontrole atayın; bu atama Kontroller sekmesinde, [atamaya değer diğer her şeyle](bindings.md) birlikte bulunur. Atama yapmasanız da kitaplık çalışır. Desenleri o zaman panelden değiştirirsiniz.

## Direksiyon, sürdüğünüz araçla otomatik olarak eşleşebilir

**Direksiyonumu sürdüğüm araçla eşleştir** seçeneğini işaretleyin; verisi olan araçlarda, araca bindiğinizde direksiyonunuz gerçek aracın renklerini ve dolum yönünü alır. Kaydı olmayan bir araç, seçtiğiniz deseni korur. [Verilerin nereden geldiği ve başka neleri ayarladığı](lovely-car-data.md).

## Renkleri direksiyon simidinde doğru göstermek

Bir LED'in içindeki üç renk eşit parlaklıkta değildir; bu yüzden ekranda doğru görünen bir renk, simitte başka bir renk gibi görünebilir. Eklenti bunu Gelişmiş görünümdeki Renk Dengesi bölümüyle düzeltir. Önceden ayarlanmış olarak gelir, ancak direksiyonunuza göre elle ayarlanabilir. Renk kanallarını güçlendirmek yerine kısarak çalışır, bu yüzden bu doğruluğun bedeli biraz parlaklıktır.

## Direksiyonunuza göre ayarlama

Renk Dengesi bölümünde **Sarı göster** ve **Beyaz göster** düğmeleri bulunur; bunlar on LED'in tümünü, renk sapmasını en çabuk ele veren iki renkte yakar. Kararı ekrana değil simide bakarak verin ve kaydırıcıları her seferinde yüzde birkaç oynatın.

1. **Sarı göster** düğmesine basın. Yeşil ya da limon yeşili gibi mi görünüyor? Sarı görünene kadar **Yeşil** kaydırıcısını düşürün.
2. **Beyaz göster** düğmesine basın. Simidin yanına bir sayfa kağıt tutun ve karşılaştırın.
3. Beyaz, mavi ya da camgöbeği gibi mi görünüyor? **Mavi** kaydırıcısını düşürün.
4. Beyaz, pembe ya da sıcak tonlu mu görünüyor? **Kırmızı** kaydırıcısını düşürün. Bunun ardından en yüksekte başka bir kanal kalırsa sorun değil; bu yalnızca düzeltmenin bedelini hangi renklerin ödeyeceğini değiştirir.
5. Her değişiklikten sonra yeniden kontrol edin. Yalnızca biraz fazla güçlü olan bir kanal küçük bir değişiklik ister ve fazla düşürüp ters renk tonuna kaçmak kolaydır.

Düzeltmeyi kapatmak için üç kaydırıcıyı da eşitleyin. Eklentinin fabrika çıkış ayarına dönmek için kaydırıcıları %100'e sürüklemek yerine **Sıfırla** düğmesini kullanın: elle ayarladığınız bir değer bilinçli tercihiniz olarak hatırlanır ve %100 de diğerleri gibi bir tercihtir.

## Ayarın uygulanıp uygulanmayacağını her desen kendisi seçer

- **Açık.** Ekranda seçtiğiniz renkler için; böylece direksiyona burada göründükleri gibi ulaşırlar.
- **Kapalı.** Direksiyondan aldığınız veya simitte göz kararı ayarladığınız bir desen için. Bunlar direksiyonun renk dengesini zaten hesaba katar; ikinci kez ayarlanırlarsa değişirler.
