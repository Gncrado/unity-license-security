# SlappyBird | Altı sürümün statik karşılaştırması

**Full sürümünde 8.917 IL komutu ve 682 çağrı komutu var.** Plain sürümünde bu değerler 2.371 ve 410. IL komutu sayısı yaklaşık 3,76 katına, çağrı komutu sayısı 1,66 katına çıktı. Ölçümler dosya yapısını gösteriyor. Oyun çalıştırılmadı.

![Altı sürümde dosya boyutu, IL, metot, çağrı, switch ve ldstr karşılaştırması](comparison.svg)

[Komutlar ve grafiği yeniden üretme](../../tools/il-analyzer/README.md)

## Ölçümler

| Sürüm | KiB | Tip | Metot | IL | switch | ldstr | Farklı metin | Çağrı |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| plain | 24.5 | 19 | 74 | 2371 | 1 | 92 | 74 | 410 |
| renamed | 25.5 | 19 | 74 | 2371 | 1 | 92 | 74 | 410 |
| strings-constants | 33.5 | 21 | 76 | 5619 | 1 | 13 | 1 | 492 |
| control-flow | 29.5 | 20 | 75 | 3683 | 22 | 92 | 74 | 411 |
| proxy-decoys | 32.5 | 23 | 208 | 3141 | 1 | 95 | 77 | 596 |
| full | 52.5 | 26 | 211 | 8917 | 37 | 13 | 1 | 682 |

Tip sayısı iç tipleri kapsar. Her switch tek komut sayılır. Farklı metin sütunu ldstr ile yüklenen benzersiz değerleri sayar. strings-constants ve full sürümlerinde tek değer boş metindir.

## Çağrı komutları

| Sürüm | call | callvirt | calli | Toplam | newobj (ayrı) |
|---|---:|---:|---:|---:|---:|
| plain | 209 | 201 | 0 | 410 | 52 |
| renamed | 209 | 201 | 0 | 410 | 52 |
| strings-constants | 290 | 202 | 0 | 492 | 52 |
| control-flow | 210 | 201 | 0 | 411 | 52 |
| proxy-decoys | 503 | 93 | 0 | 596 | 52 |
| full | 588 | 94 | 0 | 682 | 52 |

Toplam = call + callvirt + calli. Her komut dosyada bulunduğu yerde bir kez sayıldı. Aynı metodu çağıran iki komut iki kez sayılır. Döngüdeki bir komut kaç kez yürütülürse yürütülsün tabloda bir kez yer alır. newobj ayrı sayıldı. callvirt sayısı tek başına sanal metot sayısını vermez.

## Bulgular ve sınırlar

- **Renamed** ile plain tablodaki komut sayılarında aynı sonucu verdi. Ön incelemede adların değiştiği görülmüştü. Sayaçlar okunabilirlikteki bu farkı yakalamıyor.
- **Control-flow** sürümünde switch sayısı 1’den 22’ye çıkarken toplam çağrı yalnızca bir arttı.
- **Proxy-decoys** sürümünde metot sayısı %181,1, çağrı sayısı %45,4 arttı. Bu fark iki ölçümün birbirinin yerine kullanılamayacağını gösteriyor.
- **Full** sürümünde dosya boyutu %114,3 arttı. Bu verilerden performans, güvenlik puanı veya insan inceleme süresi çıkarılamaz.

Bu çalışma toplu statik sayımla sınırlıdır. Metotlar arası çağrı grafiği ve süreli kullanıcı deneyi bu sonuçlara dahil değildir. Ön inceleme yapan katılımcılar sonraki deneylerde ayrıca belirtilmelidir.

## Yerel lisans ve sunucu oturumu

**Oyun ekranının açılması ile sunucuda yeni bir oturum oluşması iki ayrı gözlemdir.** Altı DLL aynı yerel lisans modunda üretildi. Full sürümünde IL komut sayısının 3,76 katına çıkması, sunucunun erişim kararını veya kararın ne kadar güvenli olduğunu ölçmez.

| Soru | Yerel lisans modu | Sunucu modu |
|---|---|---|
| Karar nerede veriliyor? | Unity istemcisi girilen kodu ve yerel UTC saatini kullanır. | API, doğrulanmış kullanıcıya ait lisansı veritabanından okur. |
| Yeni tur için ne gerekir? | Yerel oyunun erişim koşulları sağlanır. | İstemci oyun başlatma isteği gönderir. API her istekte lisans durumunu yeniden denetler. |
| Başarı nasıl doğrulanır? | İstemcideki durum geçişi gözlemlenir. | Yanıttaki oturum ve istek kimlikleri yeni veritabanı kaydıyla eşleştirilir. |
| Bağlantı kesilirse ne olur? | Yerel denetim bağlantı gerektirmez. | İstek sunucuya ulaşmazsa yeni sunucu oturumu açılamaz. |

### Sunucu hangi kararı koruyor?

[Unity istemcisi](../../unity/Assets/SlappyBird/SlappyBirdGame.cs) sunucu modunda her tur için `POST /api/game/start` isteği gönderir. [JWT yapılandırması](../../server/LicenseServer.Api/Program.cs) imzayı, belirteci vereni, hedef kitleyi ve geçerlilik süresini denetler. Geçerli bir JWT kullanıcının kimliğini doğrular. Hesabın oyun başlatma yetkisi ayrıca değerlendirilir.

[LicenseService](../../server/LicenseServer.Api/Services/LicenseService.cs) lisans kaydının varlığını, etkinliğini ve varsa bitiş tarihini denetler. [GameController](../../server/LicenseServer.Api/Controllers/GameController.cs) kabul durumunda oturumu veritabanına kaydeder ve işlemi tamamladıktan sonra oturum kimliğini döndürür. Unity geçerli, boş olmayan bir oturum kimliği bekler. Bu kontrol sunucudaki oturum kaydını korur. Çevrimdışı oyun mantığının tamamı sunucuda çalışmaz.

### API ve SQLite kabul deneyi

[Ölçüm kayıtları](../server/results.csv) · [API sözleşmesi](../../docs/API_CONTRACT.md) · Kaynak commit `cea2407`

Dört senaryonun dördü de beklenen HTTP kararı ve veritabanı değişimiyle eşleşti. Test istemcisi Python ile yerel HTTPS üzerinden gerçek ASP.NET Core API’sine bağlandı. Unity ekranı ve uçtan uca oyun davranışı henüz doğrulanmadı.

| Senaryo | Beklenen | Gözlenen | Yeni oturum | Süre (ms) |
|---|---|---|---:|---:|
| Geçerli JWT, etkin lisans | 200 | 200 | 1 | 236,10 |
| Geçerli JWT, lisans yok | 403 | 403 | 0 | 10,47 |
| Süresi dolmuş JWT | 401 | 401 | 0 | 15,31 |
| İstekten önce sunucu kapalı | Bağlantı hatası | Bağlantı reddedildi | 0 | 0,25 |

Linux üzerinde .NET 10 SDK 10.0.100 ve Development ayarları kullanıldı. Projenin EF Core migration işlemi boş bir geçici SQLite veritabanına uygulandı. SeedDemo ile iki test hesabı oluşturuldu. İstemci geçici TLS sertifikasını doğruladı. JWT ömrü test için 5 saniyeye ayarlandı. Süre aşımı denemesinde girişten sonra 6 saniye beklendi. Son denemeden önce sunucu süreci durduruldu.

Her istekte GameSessions satır sayısının farkı ölçüldü. HTTP 200 ve 403 yanıtlarında başlıktaki istek kimliği JSON ile eşleşti. HTTP 200 için veritabanındaki istek ve oturum kimlikleri de yanıtla eşleşti. Bağlantı reddedildiğinde sunucu istek kimliği üretmedi.

Süreler tek denemelik istemci ölçümleridir. Yeni bağlantı kurma ve yanıtı okuma süresi dahildir. Son satır hata alınana kadar geçen süredir. İlk istek başlangıç maliyetlerini içerebilir. Bu sayılardan performans sıralaması çıkarılamaz.

### Unity ile tekrarlama

1. [Sunucu deneyi](../server/README.md) için çalışan Unity sunucu sürümünü ve test veritabanını kullanın. Her denemede kaynak commit’ini ve başlangıçtaki oturum sayısını kaydedin.
2. Tek bir tur başlatma isteği gönderin. İstemci kararını, varsa HTTP durumunu, yanıt süresini ve `X-Request-Id` değerini kaydedin. Parola veya JWT kaydetmeyin.
3. Oturum sayısındaki değişimi ölçün. Başarılı istekte veritabanındaki `RequestId` ile yanıttaki `requestId` ve oturum kimliklerini eşleştirin. Sonuçları her deneme için ayrı satıra yazın.
4. Sunucu kapalıyken üretilmeyen istek kimliğini boş bırakın. Bağlantı geri geldiğinde kayıt sayısını doğrulayın. İstek gönderildikten sonra yanıtın kaybolduğu durum ayrı değerlendirilmelidir. Sunucu işlemi tamamlamış olabilir.

**Sunum için sonuç.** Karartma, istemci kodunun incelenme biçimini değiştiriyor. Sunucu tarafında ise oturum açma yetkisi her turda denetleniyor. Örneğin kullanıcı giriş yaptıktan sonra lisansı sona ererse JWT hâlâ geçerli olsa bile yeni tur isteğinde 403 beklenir. Bu senaryo da ayrıca ölçülmelidir.

## Tekrar üretme

Depo kökünde .NET 10 ile çalıştırın. Sonuç konsola CSV biçiminde yazılır.

```cmd
dotnet run --project tools/il-analyzer -- call-stats experiments/client/assemblies
```

[Dosya ve metadata ölçümleri](../client/assembly_metrics.csv) · [IL sayımları](il_stats.csv) · [Metin ölçümleri](string_metrics.csv) · [Çağrı sayımları](call_stats.csv)
