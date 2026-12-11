---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Efektleri ayarlama

Her efekt ince ayarı yapılmış olarak gelir, bu yüzden değiştirmek isteyebileceğiniz tek şey kazançtır. Efektleri tek tek denemek, her birinin nasıl hissettirdiğini öğrenmenin ve değiştirmek istediğiniz birkaç tanesini bulmanın yoludur.

## Basit ve Gelişmiş

Tek bir anahtar, **Basit** ya da **Gelişmiş**, eklentinin ne kadarını göreceğinizi belirler; bu anahtar **Efektler**, **FFB** ve **LIGHTSYNC & OLED** sekmelerinin en üstünde yer alır. Basit görünüm çoğu kişinin değiştirdiği ayarları, Gelişmiş görünüm ise her şeyi gösterir. Yeni bir kurulum Basit görünümle başlar.

**Efektler** sekmesinde Basit görünüm, her efektin açma kapama ayarını ve kazancını gösterir; çoğu kişinin değiştirdiği de yalnızca bunlardır. Gelişmiş görünüm ise aşağıdaki tüm kontrolleri de gösterir.

Görünümü değiştirmek direksiyonun hissini asla değiştirmez. Göremediğiniz bir kontrol değerini korur ve uygulanmaya devam eder; bu yüzden Gelişmiş görünümde ayarlanan her şey tam olarak olduğu gibi kalır.

## Tek tek

1. **Efektler** sekmesinde, üzerinde çalıştığınız efekt dışındaki her şeyi kapatın.
2. Efekti tetikleyin. Çoğu efektin yanında bir **Test** düğmesi vardır; testi durdurmak için düğmeye yeniden basın. Çoğu test, pistte kaydedilmiş bir sürüş anını sizin ayarlarınızla efekt üzerinden yeniden oynatır, yani ayarlarınıza tepki verir. Yine de bir efekti hissetmenin en doğru yolu sürmektir.
3. Efektin **Kazanç** kaydırıcısını istediğiniz noktaya gelene kadar hareket ettirin.
4. O efekti kapatın, sıradakini açın ve aynı adımları tekrarlayın.

Sonunda hepsini yeniden açın.

## Diğer kontroller

Kazanç, bir efektin ne kadar güçlü olduğudur ve Basit görünümde yer alır. Geri kalanlar **Gelişmiş** görünümdedir:

- **Frekans** efektin perdesidir: düşük frekans ağırlık ve tok darbe gibi, yüksek frekans doku ve vızıltı gibi hissettirir. Bir efektin hissini en çok bu değiştirir, bu yüzden ilk denenecek ayar budur.
- **Dalga biçimi** efektin karakteridir ve çoğu efektte bulunur. Sinüs yuvarlak ve yumuşaktır, Kare ve Testere sert köşeli ve törpü gibi pürüzlüdür, Üçgen ikisinin arasında kalır, Gürültü ise hiçbir perdesi olmayan kaba bir çalkantıdır.
- **Alçak geçiren** yüksek frekansları keserek efektin gövdesini bırakır.
- **Yüksek geçiren** düşük frekansları keser.
- **Darbe hızı** darbenin ne kadar hızlı açılıp kapandığını, **Darbe uzunluğu** ise her darbenin ne kadarının dolu olduğunu belirler. Yavaş ve kısa ayar kesik kesik vuruşlar verir; hızlı ve dolu ayar ise vızıltıya dönüşür.
- **Süre** ve **Genlik**, bulundukları efektlerde tek seferlik bir darbenin ne kadar süreceğini ve ne kadar sert vuracağını belirler.

Tüm efektlerde birden ortaya çıkan bir tıkırtı veya vızıltının çözümü her efektte ayrı ayrı değil, tek bir yerdedir: [Trueforce EQ](trueforce-eq.md) rehberine bakın.

## Motor darbesi

Motor darbesi, aracın ateşleme sırasından oluşturulur. Her silindir motor çevriminde kendi noktasında ateşlenir; bu yüzden cross-plane bir V8 aksak bir ritimle gurlar, bir V-twin'in ateşlemeleri arasında boşluk kalır, bir rotary ise düz bir uğultu çıkarır.

Bu nedenle doğru ayarlanması gereken ilk şey motor düzenidir. Motor düzeni eklentinin en üstünde, etkin aracın **Araç Bilgileri** bölümünde ayarlanır; böylece aracı nereye götürürseniz götürün araçla birlikte gider. Çoğu araç zaten tanınmış olarak gelir. Liste tek silindirden başlayıp 180 ve 360 derecelik paralel çift silindirleri, sıralı altıları, cross-plane sıralı dörtleri, boxer motorları, eşit ve düzensiz ateşlemeli V6'ları, Panigale'nin Twin Pulse'ı dahil V4'leri, cross-plane ve düz krank V8'leri, V10'ları, V12'leri, W motorları, üç farklı açıdaki V-twin'leri ve dört rotora kadar rotary motorları kapsar.

Kazanç ve dalga biçimi dışındakilerin hepsi **Gelişmiş** görünümdedir:

- **Perde** silindir sayısından ve devirden hesaplanır, bu yüzden ayar gerektirmez. Motorun gerçekte olduğundan daha tiz ya da daha pes olmasını isterseniz kaydırıcı perdeyi yukarı veya aşağı kaydırır.
- **Alt frekans dolgunluğu**, alt frekanstaki gürlemenin yüksek RPM'de de belirgin kalmasına yardımcı olan bir katman ekler.
- **Yüksek RPM güçlendirmesi**, devir aralığının yarısından itibaren devir yükseldikçe kazancı artırır; böylece aralığın tepesi de dibi kadar sert vurur.
- **Elektrikli araçlar** ayarı, elektrikli araçlara kısık bir uğultu ya da sessizlik verir. Gerçek elektrikli araçlar sessiz değildir ve birçoğu yapay ses üretir; bu yüzden olağan seçim uğultudur.

## Kırmızı çizgi vızıltısı

Vızıltı kırmızı çizgiye girdiğinizde devreye girer, bu yüzden doğruluğu kırmızı çizginin doğruluğuna bağlıdır. Erken ya da geç geliyorsa aracın kırmızı çizgisi, motor düzeniyle aynı **Araç Bilgileri** bölümünde ayarlanır.

**Gelişmiş** görünümdeki **Kırmızı çizgi kaydırması** bunun üzerine eklenen kişisel tercihtir. Negatif değer vızıltıyı erken bir vites uyarısı olarak kırmızı çizgiden önce, pozitif değer ise sonra başlatır; 0 tam kırmızı çizgiye denk gelir.

## Ön ayarlar ve paylaşım

Panelin üstündeki **★ Kaydet** düğmesi ayarlarınızı etkin oyun ön ayarına yazar, **Yeni olarak kaydet…** düğmesi ise bunları kendi adını taşıyan ayrı bir ön ayar olarak saklar. Yanındaki araç satırı aynı işi içinde bulunduğunuz araç için yapar; böylece bir araç, oyun ön ayarını bozmadan kendine özgü bir hisse sahip olabilir.

Bunların yanındaki paylaş düğmesi bir ön ayarı topluluğa sunar; başkalarının paylaştıklarına ise **Ön Ayarlar** sekmesinden göz atabilirsiniz. Kendi ön ayarlarınız da oradadır; yeniden adlandırılmaya, çoğaltılmaya, bir oyunun varsayılanı yapılmaya ya da bir dosyaya dışa aktarılıp dosyadan içe aktarılmaya hazırdır.
