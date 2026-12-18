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

## Tekrar üretme

Depo kökünde .NET 10 ile çalıştırın. Sonuç konsola CSV biçiminde yazılır.

```cmd
dotnet run --project tools/il-analyzer -- call-stats experiments/client/assemblies
```

[Dosya ve metadata ölçümleri](../client/assembly_metrics.csv) · [IL sayımları](il_stats.csv) · [Metin ölçümleri](string_metrics.csv) · [Çağrı sayımları](call_stats.csv)
