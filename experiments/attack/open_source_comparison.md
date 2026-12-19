# SlappyBird — Özel Obfuscator vs. Obfuscar vs. ConfuserEx 2 (3 × 6 Karşılaştırma)

Bu rapor, aynı temel Unity **6000.3.11f1** (Windows x64, Mono) `plain/Assembly-CSharp.dll` (`7c29e8f725e5898f`) dosyası üzerinde **3 farklı obfuscator aracının her biri için üretilen 6 aşamalı profilin** (toplam **18 build**) yapısal ölçümlerini, Unity Mono uyumluluğunu ve güvenlik gözlemlerini karşılaştırır.

- Ham 18 satırlık ölçüm verisi: [open_source_comparison.csv](open_source_comparison.csv)
- Assembly dosyaları ve yapılandırmalar: [experiments/client/assemblies/README.md](../client/assemblies/README.md)
- Tam çalışan oyun klasörleri: `builds/custom/`, `builds/obfuscar/`, `builds/confuserex/`

---

## 1. Üç Aracın `full` Profil Karşılaştırması

| Metrik | `plain` *(Temel)* | `custom/full` *(Bizim Araç)* | `obfuscar/full` (`2.2.40`) | `confuserex/full` (`v1.6.0`) |
| --- | ---: | ---: | ---: | ---: |
| **DLL Boyutu (KiB)** | 24.5 | 52.5 *(+%114,3)* | 24.0 *(−%2,0)* | **62.0** *(+%153,1)* |
| **Tür / Metot / Alan** | 19 / 74 / 87 | 26 / **211** / 92 | 21 / 150 / 90 | **30** / 131 / **128** |
| **Toplam IL Komutu** | 2.371 | 8.917 *(3,76x)* | 3.231 *(1,36x)* | **9.391** *(3,96x)* |
| **`switch` Sayısı (Control Flow)** | 1 | 37 | 1 *(CFG yok)* | **74** |
| **`ldstr` / Farklı Metin** | 92 / 74 | 13 / 1 *(sadece `""`)* | **0 / 0** | 13 / 1 *(sadece `""`)* |
| **`ldc.i4*` (Sabit İfadeleri)** | 263 | **2.639** | 564 | 2.147 |
| **Toplam `call + callvirt`** | 410 | **682** *(588 + 94)* | 579 *(377 + 202)* | 653 *(401 + 252)* |
| **`plain` ile Ortak Metot Adı** | 50 / 50 | 8 / 50 *(%16)* | **4 / 50** *(%8)* | 7 / 50 *(%14)* |
| **IL `ldstr` Lisans Kodları Görünür mü?** | Evet | **Hayır** | **Hayır** | **Hayır** |
| **Unity `MonoBehaviour` & Mono Runtime Testi** | Geçti | **Geçti** | **Geçti** | **Geçti** |

---

## 2. Araç Bazında 6 Profil İlerlemesi (18 Build)

### 2.1 `custom/` — SlappyBird Obfuscator Studio (`Mono.Cecil`, Unity Editor)

| Profil | KiB | Tür | Metot | IL | `switch` | `ldstr` | `ldc.i4*` | Ortak Metot Adı | `ldstr` Lisans Sızıntısı |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | :---: |
| `plain` | 24.5 | 19 | 74 | 2.371 | 1 | 92 | 263 | 50/50 | Evet |
| `renamed` | 25.5 | 19 | 74 | 2.371 | 1 | 92 | 263 | 8/50 | Evet |
| `strings-constants` | 33.5 | 21 | 76 | 5.619 | 1 | 13 | 1.734 | 50/50 | **Hayır** |
| `control-flow` | 29.5 | 20 | 75 | 3.683 | 22 | 92 | 619 | 50/50 | Evet |
| `proxy-decoys` | 32.5 | 23 | 208 | 3.141 | 1 | 95 | 385 | 50/50 | Evet |
| `full` | 52.5 | 26 | 211 | 8.917 | 37 | 13 | 2.639 | 8/50 | **Hayır** |

### 2.2 `obfuscar/` — Obfuscar `2.2.40` (MIT, `Mono.Cecil`)

| Profil | KiB | Tür | Metot | IL | `switch` | `ldstr` | `ldc.i4*` | Ortak Metot Adı | `ldstr` Lisans Sızıntısı |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | :---: |
| `plain` | 24.5 | 19 | 74 | 2.371 | 1 | 92 | 263 | 50/50 | Evet |
| `renamed` | 22.0 | 19 | 74 | 2.371 | 1 | 92 | 263 | 4/50 | Evet |
| `reuse-names` | 22.0 | 19 | 74 | 2.371 | 1 | 92 | 263 | 4/50 | Evet |
| `strings` | 30.0 | 21 | 150 | 3.231 | 1 | **0** | 564 | 50/50 | **Hayır** |
| `unicode-names` | 22.0 | 19 | 74 | 2.371 | 1 | 92 | 263 | 4/50 | Evet |
| `full` | 24.0 | 21 | 150 | 3.231 | 1 | **0** | 564 | 4/50 | **Hayır** |

### 2.3 `confuserex/` — ConfuserEx 2 `v1.6.0` (MIT, `dnlib`)

| Profil | KiB | Tür | Metot | IL | `switch` | `ldstr` | `ldc.i4*` | Ortak Metot Adı | `ldstr` Lisans Sızıntısı |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | :---: |
| `plain` | 24.5 | 19 | 74 | 2.371 | 1 | 92 | 263 | 50/50 | Evet |
| `renamed` | 27.0 | 20 | 76 | 2.375 | 1 | 92 | 263 | 7/50 | Evet |
| `constants` | 44.0 | 30 | 131 | 5.348 | 1 | 13 | 805 | 50/50 | **Hayır** |
| `control-flow` | 31.0 | 20 | 76 | 4.109 | 36 | 92 | 822 | 50/50 | Evet |
| `constants-control-flow` | 59.0 | 30 | 131 | 9.222 | 68 | 13 | 2.094 | 50/50 | **Hayır** |
| `full` | 62.0 | 30 | 131 | 9.391 | **74** | 13 | 2.147 | 7/50 | **Hayır** |

---

## 3. Öne Çıkan Mühendislik ve Güvenlik Bulguları

1. **Unity 6 (`.NET Standard 2.1`) Uyumluluğu:**
   - **ConfuserEx 2 (`v1.6.0`)** eski .NET Framework 4.8 üzerinde çalıştığı için Unity 6'nın `.NET Standard 2.1` çağrısı olan `System.String::TrimEnd(char)` üzerinde `ref proxy` aşamasında hata (`MemberRefResolveException`) verdi; bu nedenle `ref proxy` ve `anti-tamper/debug/dump` korumaları devre dışı bırakıldı.
   - ConfuserEx 2'de varsayılan `rename` ayarı `public` sınıfları (`DemoLicenses`) gizlemediği için `renPublic="true"` eklendi; `SlappyBirdGame`, `Awake`, `Update` ve `UnitySourceGenerated*` için manuel `.crproj` istisnaları yazıldı.
   - **Obfuscar (`2.2.40`)** ise `SkipType`/`SkipMethod` XML kurallarıyla Unity 6 Mono'da sorunsuz çalıştı, fakat **kontrol akışı karartması ve sayısal sabit karartması desteklemiyor**.
   - **Bizim Unity Editor aracımız (`custom`)** doğrudan Unity 6000.3.11f1 içinde çalışarak [UnityPreservationAnalyzer.cs](../../unity/Assets/Editor/Obfuscator/Core/UnityPreservationAnalyzer.cs) ile tüm Unity bağlarını otomatik korudu ve **5/5 katmanın tamamını (proxy + decoy dahil)** tek tıkla uyguladı.
2. **Kontrol Akışı vs. Çağrı/Sabit Yoğunluğu:**
   - **ConfuserEx 2 (`control-flow` = `36 switch`, `full` = `74 switch`)** kontrol akışı karmaşıklığında en güçlü sonucu verdi.
   - **Bizim aracımız (`custom/full`)** sayısal sabit karartmada (`2.639 ldc.i4*`), çağrı yönlendirmede (`682` çağrı, `211` metot) ve sahte lisans tuzak sınıflarında (`DecoyAndProxyPass`) en yüksek yoğunluğu üretti.
   - **Obfuscar (`full`)** ise en küçük dosya boyutuyla (`24.0 KiB`, hatta `plain`'den küçük!) `0 ldstr` ve `4/50` ortak metot adına ulaştı (`ReuseNames` sayesinde farklı tür/imzalarda aynı `A`/`a` adları yeniden kullanılıyor).
3. **Her 3 Araçta Ortak Keşfedilen `.NET Constant` Metadata Sızıntısı:**
   - Her üç aracın string/sabit korumalı profilleri IL gövdelerindeki `ldstr` lisans kodlarını (`"SB-DEMO"`, `"SB-EXPIRED"`, `"OTHER-DEMO"`, `"SLAPPYBIRD"`) başarıyla gizledi; **ancak üçü de** C# `private const string` alanlarının (`GameProduct = "SLAPPYBIRD"`, `DefaultUrl = "https://localhost:7210"`) çalışma zamanında kullanılmayan `.NET Constant` metadata kayıtlarını DLL içinde bıraktı. Hassas sabitlerde `const string` yerine `static readonly string` kullanmak bu sızıntıyı önler.
4. **Çalışma Zamanı Doğrulaması:**
   - 18/18 profilin tamamında `SlappyBird.SlappyBirdGame` + `Awake` + `Update` bağları korundu ve Unity Mono (`mono-bdwgc.exe`) üzerinde `DemoLicenses.Validate` dört test girdisinde (`"" → 0`, `"SB-DEMO" → 2`, `"SB-EXPIRED" → 1`, `"OTHER-DEMO" → 1`) birebir eşdeğer sonuç verdi.
