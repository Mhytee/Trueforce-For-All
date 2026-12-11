---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Le Mans Ultimate

Le Mans Ultimate, hesapladığı direksiyon torkunu paylaşılan belleğine yazar. Bu özellik açıkken eklenti bu torku okur ve efektlerini de üstüne ekleyerek direksiyona kendisi taşır; devir ışıklarınız ve direksiyonun ekranı da artık onu kesintiye uğratmaz.

Üç adım:

1. Oyunda **Settings > Controls > Force Feedback** bölümünde **Vendor Specific Force Feedback** ayarını Off yapın. Bu, oyunun kendi Trueforce'udur ve bu ayar açık olduğu sürece eklenti kenara çekilip Yalnızca Lightsync moduna geçer. Kuvvet geri bildirimi gücü ve efektleri olduğu gibi kalabilir.
2. **Settings > Wheel and Pedals > Calibration** bölümünde **Use LEDs** ayarını kapatın; böylece oyun direksiyonun ışıklarını kontrol etmeyi bırakır ve bu işi eklentinin devir ışıkları ile ekranı üstlenebilir.
3. FFB sekmesinde **Le Mans Ultimate için kuvvet geri bildirimini devral** kutusunu işaretleyin. ([Ne işe yarar](force-handover.md).)

SimHub'ı oyundan önce başlatın. Işıklar veya ekran hiçbir şey yapmıyorsa sebep genellikle budur.

SimHub'ın oyunu okuyor olması gerekir: SimHub'ın Games sayfasında Le Mans Ultimate yapılandırılmış olarak görünmelidir. SimHub oyunu, oyuna kurduğu bir eklenti üzerinden okur; o olmadan eklenti, oyun duraklatıldığında yaptığı gibi direksiyonu serbest bırakılmış hâlde tutar.

## Gücü doğru ayarlama

Birkaç temiz tur atın. FFB sekmesinde **Aracın tepe kuvveti** yanındaki **Otomatik** düğmesinde bir sayı göründüğünde ona basın. Bu, aracın ürettiği en yüksek kuvvetin Nm cinsinden değeridir ve her araç kendi değerini saklar. Aracı daha ağır hissettirmek için bu değeri biraz düşürün, daha hafif hissettirmek için biraz artırın.

Paneli açmadan değiştirmek için **Otomatik kuvvet**, **Tepe kuvvetini artır** ve **Tepe kuvvetini azalt** komutlarını Kontroller sekmesinde istediğiniz bir kontrole atayın. ([Neleri atayabilirsiniz](bindings.md).)

## Yumuşak kilit

Oyun direksiyonun dönüş açısını bildirmez; bu yüzden eklenti, her araçta dengeli viraj alışın ilk saniyelerinde aracın kilit noktasının direksiyonun dönüş aralığında nereye denk geldiğini ölçer. Bu ölçüm oturana kadar direksiyon kilit noktasını geçerek serbestçe döner.

## Araç dururken direksiyon

Bu yöntem oyunun park direncini devre dışı bırakır, bu yüzden eklenti kendi direncini ekler: araç dururken sıkıdır, hız kazandıkça ortadan kalkar. Bunu FFB sekmesindeki **Durağan sürtünme** bölümünden ayarlayın; merkeze doğru bir çekiş de istiyorsanız aynı yerde **Durağan yay** kutusunu işaretleyin.

## Eski hâline döndürme

Kutunun işaretini kaldırın. Vendor Specific Force Feedback hâlâ kapalıyken Le Mans Ultimate eskisi gibi USB yakalamaya geri döner.
