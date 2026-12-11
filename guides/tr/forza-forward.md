---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Forza telemetrisini SimHub'a iletme

## SimHub'ı da çalışır durumda tutmak

Forza yalnızca tek bir yere gönderdiği için onu eklentiye yönlendirdiğinizde telemetri artık SimHub'a ulaşmaz. Gösterge panelleri, ShakeIt bass shaker'lar ve SimHub'ın Forza telemetrisiyle çalıştırdığı her şey susar.

Bunu geri getiren, iletme özelliğidir. Eklenti aldığı her paketi doğrudan SimHub'a aktarır; böylece hem doğrudan veri akışına **hem de** SimHub'ın önceden yaptığı her şeye sahip olursunuz.

Bir şey birebir kopyalanmaz. Forza, tekrarlar, geri sarmalar ve kısa menü geçişleri sırasında paketlerini boş gönderir, SimHub da bunu oyunun bağlantısının kesilmesi olarak algılar: gösterge panelleri sıfırlanır ve ShakeIt oturumun ortasında kendini yeniden kurar. Bu yüzden on beş saniyeden kısa boşluklarda eklenti, iletilen kopyada bilinen son araç ve motor bilgilerini yerinde tutar ve SimHub hiçbir şey olmamış gibi devam eder.

1. SimHub'da sol kenar çubuğunun en üstündeki **Home** öğesine tıklayın. Burada etkin oyun olarak Forza görünmelidir; görünmüyorsa **Change game** düğmesine tıklayın. **Game config** bölümünü açın ve gösterilen UDP bağlantı noktasını not edin, genellikle `8000`. Yalnızca okuyun, hiçbir şeyi değiştirmeyin.
2. Eklentinin UDP telemetri ayarlarında **SimHub'a da ilet** kutusunu işaretleyin, hedef ana bilgisayarı `127.0.0.1` olarak, iletme bağlantı noktasını da o sayı olarak ayarlayın.
3. Kısa bir süre sürün ve **İletilen** satırını izleyin. Paketleri saymaya başladığında SimHub'ın gösterge panelleri ve shaker'ları geri gelir.

Forza'da SimHub'ı hiçbir şey için kullanmıyorsanız iletmeyi kapalı bırakın.
