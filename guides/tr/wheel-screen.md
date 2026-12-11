---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Direksiyonun ekranı

Direksiyonun ortasındaki küçük ekran hızınızı, vitesinizi ve tur deltanızı gösterebilir; böylece gözünüzü yoldan ayırmadan okursunuz. G PRO ve RS50'de, LIGHTSYNC & OLED sekmesinde **Direksiyon ekranında telemetriyi göster** altında bulunur.

## Sürüş ekranınız

On bir hazır ekran yaygın kombinasyonları karşılar: üstte hız altta vites, üstte vites altta hız, ikisinden biri tek başına, etiketli ya da sade, ve tur deltası içeren sürümler. Hız km/h veya mph olarak gösterilir.

**Kendim oluşturayım** seçeneği ekranı tamamen size bırakır. Önce bir düzen seçin, çünkü her yuvanın ne kadar büyük çizileceğine ve nerede duracağına direksiyon karar verir: biri çok büyük yan yana iki alan, alt alta iki alan, dört satır ya da gösterge düzenleri. Ardından her yuvayı vites, hız, tur deltası, sıra, tur / toplam, son tur süresi ya da kendi metninizle doldurun. Bir gösterge yuvası gaz, fren, debriyaj, el freni, devir, kuvvet çıkışı, Trueforce dokusu, ön ya da arka tutuş veya direksiyon gösterebilir.

**Hiçbiri** seçeneği sürüş sırasında direksiyonun kendi ekranını korur ve aşağıda anlatılan her şey yine de ekranda kendi anını bulur.

## Anlar

Hangi ekran seçili olursa olsun, ekran kaçırılmaması gereken şeyler için kenara çekilir:

- **Vites geçişi**: taktığınız vites o anda yanıp söner; yanında hızla birlikte büyük ya da bir etiketle ortada.
- **Tamamlanan tur**, çizgiyi geçtiğiniz anda. Kişisel en iyi turda yalnızca süre görünür; diğer turlarda süre, altında deltayla görünür.
- **Karşılama mesajı**, kendi belirlediğiniz sözlerle, SimHub her çalıştığında ekran ilk açıldığında.

Üçü de başlangıçta açıktır. Gelişmiş görünümde her biri kapatılabilir ve karşılama mesajı yeniden yazılabilir.

Ekran eklentinin yaptıklarını da bildirir: yüklenen bir ön ayar, atanmış bir düğmeyle biraz değiştirilen bir kazanç, bir araç için yerine oturan otomatik güç. Her biri ekranı bir anlığına alır ve hemen geri verir.

**Direksiyon OLED ileri** ve **Direksiyon OLED geri**, onları atadığınız herhangi bir kontrolden sayfalar arasında gezinmenizi sağlar. ([Neleri atayabilirsiniz](bindings.md))

## Nerede çalışır

Ekran, devir ışıklarınızın çalıştığı her yerde ve aynı nedenle çalışır: ikisi de direksiyona, oyunun kuvvet geri bildiriminin kullandığı kanaldan ulaşır. [Neden ve bunlar hangi oyunlar](force-and-lights.md).
