---
lang: tr
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Neden USBPcap gerekiyor ve bu güvenli mi?

USBPcap, yükleyicimizle birlikte gelen açık kaynaklı bir USB yakalama sürücüsüdür.

Eklenti onu, direksiyonunuzun kendi kuvvet geri bildirimi trafiğini USB veri yolundan okumak için kullanır; böylece bu kuvveti Trueforce akışına taşıyabilir. Eklenti direksiyonu kontrol ederken normal kuvvet geri bildiriminizin çalışmaya devam etmesini sağlayan budur. USBPcap olmadan direksiyon oyunda gevşer ve geriye yalnızca Trueforce efektleri kalır.

Bazı simülatörler kuvvetlerini eklentiye doğrudan verir ve bunun için yakalamaya ihtiyaç duymaz: iRacing, RaceRoom, Le Mans Ultimate ve TF4ALL CSP Bridge ile Assetto Corsa.

Yakalama, direksiyonda ikinci bir Trueforce akışı olup olmadığını da izler; eklenti, [bir oyunun kendi Trueforce'una](native-trueforce.md) yol vermek için kenara çekilmesi gerektiğini bu sayede anlar.

USBPcap bu bilgisayardaki USB trafiğini okur ve yakaladığı hiçbir şey bilgisayarın dışına çıkmaz. Normalde yalnızca direksiyonunuzun trafiğini yakalar. Bazı direksiyonlarda eklentinin yakalamayı tüm USB denetleyicisine genişletmesi ve direksiyonun trafiğini kendisinin ayıklaması gerekir. Eklenti bunu yaptığında FFB geçişi durum satırında **(whole-bus)** yazar. USBPcap bu projenin dışında da yaygın olarak kullanılır ve istediğiniz zaman ayrı olarak kaldırabilirsiniz.

Direksiyonunuz oyunda gevşek kaldıysa sebep genellikle USBPcap'tir: [Kuvvet geri bildirimi: gevşek, zayıf veya sessiz](ffb-not-working.md) rehberi bunu adım adım anlatır.
