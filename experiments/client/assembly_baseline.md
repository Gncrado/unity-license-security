# SlappyBird deney dosyalarının doğrulanması

[Deney seti](assemblies/README.md) • Unity 6000.3.11f1 • Windows x64 Mono • Yerel lisans • Seed 20261214

Altı Assembly-CSharp.dll dosyası için SHA-256 hesaplandı. Her özetin ilk 16 onaltılık karakteri hem README hem de katılımcının Windows çıktısıyla eşleşti. Aşağıdaki tam özetler depodaki dosyalara aittir. Yerel kopyalar için yalnızca ilk 16 karakter karşılaştırıldı.

| Sıra | Varyant | Bayt | KiB | plain sürümüne göre artış |
|---:|---|---:|---:|---:|
| 1 | plain | 25088 | 24.5 | %0.0 |
| 2 | renamed | 26112 | 25.5 | %4.1 |
| 3 | strings-constants | 34304 | 33.5 | %36.7 |
| 4 | control-flow | 30208 | 29.5 | %20.4 |
| 5 | proxy-decoys | 33280 | 32.5 | %32.7 |
| 6 | full | 53760 | 52.5 | %114.3 |

Artış = (varyant boyutu − 25 088) / 25 088 × 100. Tüm katmanlar birlikte uygulandığında DLL 28 KiB büyüdü. Bu değer tek başına inceleme süresini veya koruma düzeyini göstermez. Ölçüm yalnızca oyun mantığı DLL’sini kapsar.

## Tam SHA-256 değerleri

```text
7c29e8f725e5898f7fddba8c35645ef13aaefccdad8f2a61a98e0b1d9694bdfe  plain/Assembly-CSharp.dll
fe15bbb2c7842754982de6c688216a3a41e82c2a36f9452b554b5e1ac2c34443  renamed/Assembly-CSharp.dll
778772ada93c894adddf0d88cb1490327de3579d60f91458390ceeba3819bc1d  strings-constants/Assembly-CSharp.dll
5bfda93495126ad292c38d97f7bc770430456ad2161f282d2e7eec22d2aa4412  control-flow/Assembly-CSharp.dll
c29907d1dd7fc60e94b44bffc53d537e2a06482a2aedd9f86041d9057c08130f  proxy-decoys/Assembly-CSharp.dll
636cdc2cb1695d5aa9983b3f1b4580ddc7889912ebb8849160ba8e7ab5254c9c  full/Assembly-CSharp.dll
```

Depo kökünde PowerShell ile tekrar hesaplamak için

```powershell
Get-ChildItem experiments/client/assemblies/*/Assembly-CSharp.dll | ForEach-Object {
    [PSCustomObject]@{
        Variant = $_.Directory.Name
        Bytes = $_.Length
        SHA256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
    }
} | Format-List
```

## Manuel inceleme için önerilen ölçüm yöntemi

ILSpy 11.3.0.10298 ile araç alıştırması ayrı bir DLL üzerinde tamamlandı. Oyun DLL’leri için süre ve doğruluk henüz ölçülmedi.

1. Her denemede aynı ILSpy ayarlarını kullan. Önceki oyun DLL’sini listeden kaldır. Dosya seçme penceresinde ilgili varyantı hazırla.
2. Aç düğmesine bastığında süreyi başlat. İki kabul koşuluna ilişkin cevabını yazıp kesinleştirdiğinde durdur. Ekran görüntüsü alma ve puanlamayı sürenin dışında tut.
3. Cevabı değiştirmeden kaydet. Altı deneme bitene kadar çözüm anahtarlarını açma. Sonrasında her doğru koşula bir puan ver. Süre ve doğruluğu birlikte raporla.
4. Sabit sırada aynı mantık tekrarlandığı için öğrenme etkisini belirt. Koşulları önceden bilen katılımcıları ayrıca işaretle. Sonuçları ilk kez karşılaşan katılımcıların süreleriyle karıştırma.

[İki sürümlü deney](README.md) için mevcut kayıt şemasını koru. Altı sürümlü ek incelemede sıra 1–6 olacak şekilde ayrı kayıt kullan. DLL’lerin depoya eklendiği commit 3d98ab8e. Derlemede kullanılan kaynak commit'i ayrıca doğrulanmalı.
