---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Devir ışıklarınızın ve ekranınızın çalıştığı yerler

Direksiyonunuzun devir ışıkları ve ekranı bazı oyunlarda çalışır, bazılarında çalışmaz; eklenti de bazen onlara hiç dokunmaz. Bunu belirleyen şey şudur.

## Direksiyonu oyunla paylaşmak

Direksiyonunuz iki ayrı yerden dinler. Kuvvet geri bildirimi, ışık şeridi ve ekran aynı bağlantı üzerinden gelir. Trueforce ise kendi bağlantısından gelir.

Trueforce bağlantısında bir kuvvet değeri olduğunda direksiyon onu tercih eder ve diğer kanaldan gönderilen her türlü kuvveti yok sayar. Oyun kendi FFB'sini göndermeye devam eder ve direksiyon da onu almaya devam eder; yalnızca Trueforce sinyali lehine onu yok sayar.

Bütün püf noktası bu. Eklenti oyunun gönderdiğini okur, Trueforce'un içine katar, üzerine kendi efektlerini ekler ve direksiyon için oyunla hiç çekişmek zorunda kalmaz.

Bu yöntem, kendileri Trueforce sinyali göndermedikleri sürece tüm oyunlarda çalışır.

## Işıklar neden işin zor kısmı

Oyunun kuvveti yok sayılsa da direksiyona ulaşmaya devam eder. Direksiyona kuvvet gelirken bir ışık veya ekran komutu gönderirsek kuvvet geri bildirimi yaklaşık bir buçuk saniye kesilir.

Direksiyonun tercih ettiği kuvvetin Trueforce olması burada işe yaramaz. Önemli olan, oyunun kuvvetinin hâlâ geliyor olmasıdır.

Yani mesele bizim kuvvetimizin baskın gelip gelmediği değil. Mesele, o bağlantının sessiz olup olmadığıdır.

## Işıklarınızın çalışacağı yerler

O bağlantıyı iki durum sessizleştirir ve eklentinin ışıklarınızı yöneteceği iki durum da bunlardır:

- **[Telemetri Tabanlı FFB](telemetry-ffb.md)**: kuvveti eklenti oluşturur ve oyun hiç kuvvet göndermez.
- **[Kuvvet devri](force-handover.md)**: simülatör kuvvetini direksiyon yerine eklentiye devreder. iRacing, RaceRoom, Le Mans Ultimate ve CSP Bridge üzerinden Assetto Corsa.

Diğer her yerde eklenti, size aracın hissini kaybettirmek yerine ışıklarınızı olduğu gibi bırakır. Tek bir desen ayarlamak ise farklıdır: bu sürekli bir akış değil, tek bir yazma işlemidir; bu yüzden devir ışıklarının karanlık kaldığı bir oyunda bile bir aracın renkleri direksiyona ulaşabilir. Desenler, şeridi programlanabilir bir direksiyon gerektirir: G PRO ve RS50'de böyle bir şerit vardır, G923'ün şeridinin görünümü ise sabittir.

## Neleri araştırıyoruz

Işıklara ve ekrana o yoğun bağlantıdan hiç geçmeden ulaşmanın yolları; özel bir USB yönlendirme sürücüsü ve bir proxy direksiyon aygıtı da bunlara dahil. Henüz duyurmaya hazır bir şey yok.
