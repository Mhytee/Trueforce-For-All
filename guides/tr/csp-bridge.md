---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# TF4ALL CSP Bridge

TF4ALL CSP Bridge, Assetto Corsa'nın içinde çalışan ve oyunun kuvvet geri bildirimini doğrudan eklentiye aktaran küçük bir betiktir. [Kurulumu](assetto-corsa-setup.md) tek tıkla yapılır.

## Betik neden gerekli

Assetto Corsa, nihai direksiyon kuvvetini eklentinin okuyabileceği hiçbir yerde yayımlamaz. Custom Shaders Patch'te bu sayının bulunduğu tek bir yer vardır: CSP'nin, kuvveti direksiyona giderken şekillendirmek isteyen betiklere sunduğu FFB son işleme yuvası.

Köprü bu yuvaya yerleşir. Hiçbir şeyi şekillendirmez. Kuvveti, oyunun onunla işinin bittiği anda okur ve eklentiye aktarır.

## Size kazandırdıkları

- **Direksiyon tam olarak ayarladığınız gibi hissedilir.** Köprünün aktardığı kuvvet, oyun içi kazancınız ve CSP'nin her FFB ince ayarı uygulandıktan sonraki nihai kuvvettir; böylece ayarınız hiç değişmeden yansır.
- **Dinamik OLED ve LED desen değişiklikleri artık kuvvet kaybına yol açmaz.** Kuvveti eklenti taşıdığında, LED'lere veya Dinamik OLED'e yazdığımızda direksiyonun FFB'si kesilmez. [Neden](force-and-lights.md).
- **Işıklarınız araçla eşleşir.** Köprü, aracın vites ışığı verilerini de aracın kendi dosyalarından okur: her ışığın hangi devirde yandığını, hangi renkleri kullandığını ve kırmızı çizgide ne kadar hızlı yanıp söndüğünü.

## Yapmadıkları

Oyununuzun kuvvet geri bildirimi ayarlarını ne oyunda ne de CSP'de değiştirir; kaldırdığınızda Assetto Corsa tam olarak eski haline döner.

## Güncel tutma

Betik eklentiyle birlikte gelir ve eklenti kurulu kopyayı kendiliğinden günceller. Bir CSP Bridge güncellemesinden sonra Assetto Corsa'ya ilk girişinizde Assetto Corsa'nın yeniden başlatılması gerekir, çünkü CSP betiklerini yalnızca açılışta okur.
