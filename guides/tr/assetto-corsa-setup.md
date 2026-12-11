---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Assetto Corsa

Assetto Corsa, kendi kuvvet geri bildirimini eklentiye aktarabilir. Direksiyon tam olarak sizin ayarladığınız gibi hissedilir; Dinamik OLED ekranı ve LIGHTSYNC desen değişiklikleri de kuvveti kesmeden çalışmaya devam eder. Bunun için Custom Shaders Patch (CSP) ve eklentinin sizin için kurduğu küçük bir betik olan TF4ALL CSP Bridge gerekir. ([Köprü nedir](csp-bridge.md).)

## Kurulum

Ayarlar sekmesini açın, **Oyun Modları** bölümünü bulun ve TF4ALL CSP Bridge'in yanındaki **Kur** düğmesine tıklayın. Eklenti, Assetto Corsa'yı ilk kez gördüğünde de kurulumu önerir; Yardım içindeki rehberde de aynı düğme bulunur. Hepsi aynı işi yapar:

1. Assetto Corsa kurulumunuzu bulur.
2. Köprü betiğini `Assetto Corsa\extension\lua\ffb-postprocess\tf4all` klasörüne kopyalar.
3. Betiği CSP'nin FFB Tweaks bölümünde seçer.

Önce Content Manager'ı kapatın. Content Manager, FFB Tweaks sayfasının kendi kopyasını tutar ve dışarıdan yapılan değişikliklerin üzerine bu kopyayı geri yazar; bu yüzden eklenti, Content Manager açıkken betiği kurmayı veya kaldırmayı reddeder. Programı kapatın ve **Yeniden dene** düğmesine tıklayın.

Ardından Assetto Corsa'yı bir kez yeniden başlatın, çünkü CSP betiklerini yalnızca açılışta okur. Bundan sonrası otomatiktir: betik kurulu olduğu sürece eklenti oyunun kendi kuvvetini kullanır, kurulu olmadığında ise USB yakalamaya geri döner.

Oyun içi kuvvet geri bildirimi kazancınızı beğendiğiniz seviyede bırakın. Eklenti oyunun nihai kuvvetini okur (kazancınız ve CSP'nin her FFB ince ayarı uygulandıktan sonra), böylece ayarınız olduğu gibi yansır. Aralığı kırpılma olmadan dolduran bir kazanç belirlemek için FFBClip'i ya da kendi değerlendirmenizi kullanın.

## Kurulum zaten bir betiğin seçili olduğunu bildirirse

CSP aynı anda yalnızca bir FFB son işleme betiğine izin verir. FFB Tweaks altında zaten seçili ve açık bir betiğiniz varsa kurulum durur ve mevcut ayarlarınıza dokunmaz (seçili olup kapalı olan bir betik sayılmaz). İki seçeneğiniz var:

- **Betiğinizi koruyun.** Eklenti normal USB yolu üzerinden çalışmaya devam eder, yani kuvvet geri bildiriminizde sorun olmaz. Yalnızca Assetto Corsa'da OLED ve desen değişikliği avantajlarından yararlanamazsınız.
- **Köprüye geçin.** Content Manager'da sırasıyla Settings, Custom Shaders Patch, FFB Tweaks'i açın ve ek son işleme betiği olarak `tf4all` seçeneğini seçin (veya mevcut betiği kapatın), ardından **Kur** düğmesine tekrar tıklayın.

CSP'nin FFB ince ayarlarının kendisi (önden kayma efekti, sönümleme, kerbler ve diğerleri) birer son işleme betiği değildir. Eklenti kuvveti bunlar uygulandıktan sonra okuduğu için her iki durumda da çalışmaya devam ederler.

## Kaldırma

Oyun Modları bölümündeki **Kaldır** düğmesi betiği Assetto Corsa'dan siler ve CSP'nin FFB Tweaks bölümündeki seçimini kaldırır. Kuvvet geri bildiriminiz USB yakalama üzerinden çalışmaya devam eder. Betik, oyun bir sonraki başlatıldığında artık yüklenmez.

## Elle kurulum

Eklenti Assetto Corsa kurulumunuzu bulamazsa (örneğin Steam dışı bir kopyada), betiği elle kurun:

1. `tf4all` klasörünü [GitHub'daki projeden](https://github.com/Mhytee/Trueforce-For-All) `gamemods/AssettoCorsaCsp` altından indirin ve `Assetto Corsa\extension\lua\ffb-postprocess` klasörüne kopyalayın.
2. Content Manager'da sırasıyla Settings, Custom Shaders Patch, FFB Tweaks'i açın ve ek son işleme betiği olarak `tf4all` seçeneğini seçin.
3. Bir oturum başlatın ve sürün.
