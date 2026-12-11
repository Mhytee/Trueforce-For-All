---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# RaceRoom

RaceRoom, hesapladığı direksiyon kuvvetini telemetrisinde paylaşır. Bu özellik açıkken eklenti bu kuvveti okur ve efektlerini de üstüne ekleyerek direksiyona kendisi taşır; devir ışıklarınız ve direksiyonun ekranı da artık onu kesintiye uğratmaz.

İki adım:

1. RaceRoom'da kuvvet geri bildirimini devre dışı bırakın. Yoğunluk kaydırıcısının önemi yoktur.
2. FFB sekmesinde **RaceRoom için kuvvet geri bildirimini devral** kutusunu işaretleyin. ([Ne işe yarar](force-handover.md).)

Devir ışıklarını ve ekranı serbest bırakan da 1. adımdır: kuvvet geri bildirimi kapalıyken RaceRoom direksiyonun ışıklarını kontrol etmeyi bırakır.

SimHub'ı RaceRoom'dan önce başlatın. Işıklar veya ekran hiçbir şey yapmıyorsa sebep genellikle budur.

## Gücü doğru ayarlama

Birkaç temiz tur atın. FFB sekmesinde **Araç maks.** yanındaki **Uygula** düğmesinde bir sayı göründüğünde ona basın. Her araç kendi sayısını saklar. Daha ağır bir his için **Araç maks.** değerini biraz düşürün, daha hafif bir his için biraz artırın.

Paneli açmadan değiştirmek için **Otomatik kuvvet**, **Tepe kuvvetini artır** ve **Tepe kuvvetini azalt** komutlarını Kontroller sekmesinde istediğiniz bir kontrole atayın. ([Neleri atayabilirsiniz](bindings.md).)

## Araç dururken direksiyon

Bu yöntem RaceRoom'un park direncini devre dışı bırakır, bu yüzden eklenti kendi direncini ekler: araç dururken sıkıdır, hız kazandıkça ortadan kalkar. Bunu FFB sekmesindeki **Durağan sürtünme** bölümünden ayarlayın; merkeze doğru bir çekiş de istiyorsanız aynı yerde **Durağan yay** kutusunu işaretleyin.

## Direksiyon yanlış yöne çekiyorsa

RaceRoom'un **Invert FFB** seçeneği eklentinin okuduğu kuvveti ters çevirir. Bu seçeneği açık tutun. Direksiyon merkeze dönmek yerine virajın içine doğru çekiyorsa sebep budur.

## Eski hâline döndürme

Kutunun işaretini kaldırın ve RaceRoom'un kuvvet geri bildirimini yeniden açın. RaceRoom eskisi gibi USB yakalamaya geri döner.
