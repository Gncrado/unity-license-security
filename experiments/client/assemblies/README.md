# Deney Assembly Çıktıları (`Assembly-CSharp.dll`) — 3 Araç × 6 Profil

Bu klasör, aynı temel Unity **6000.3.11f1** (Windows x64, Mono, Lokal Lisans modu) `plain/Assembly-CSharp.dll` (`7c29e8f725e5898f`) dosyasından **3 farklı obfuscator aracı** ile üretilen toplam **18 deney DLL'sini** araç bazında ayrılmış klasörlerde barındırır.

```text
experiments/client/assemblies/
├── custom/       # Kendi 5 katmanlı Mono.Cecil Unity Editor obfuscator'ımız (6 profil)
├── obfuscar/     # Açık kaynak Obfuscar 2.2.40 (MIT) + XML yapılandırmaları (6 profil)
└── confuserex/   # Açık kaynak ConfuserEx 2 v1.6.0 (MIT) + .crproj yapılandırmaları (6 profil)
```

*(Tam çalışan Windows x64 oyun build'leri de aynı 3'lü klasör düzeniyle yerel `builds/custom/`, `builds/obfuscar/` ve `builds/confuserex/` altında tutulur.)*

---

## 1. `custom/` — SlappyBird Obfuscator Studio (Seed `20261214`)

| Profil | Uygulanan Katmanlar | KiB | IL | `switch` | `ldstr` | SHA-256 (ilk 16) |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| `custom/plain` | Yok (Temel) | 24.5 | 2.371 | 1 | 92 | `7c29e8f725e5898f` |
| `custom/renamed` | `symbol-renaming` | 25.5 | 2.371 | 1 | 92 | `fe15bbb2c7842754` |
| `custom/strings-constants` | `string-encryption`, `constant-encoding` | 33.5 | 5.619 | 1 | 13 | `778772ada93c894a` |
| `custom/control-flow` | `control-flow` | 29.5 | 3.683 | 22 | 92 | `5bfda93495126ad2` |
| `custom/proxy-decoys` | `proxy-decoys` | 32.5 | 3.141 | 1 | 95 | `c29907d1dd7fc60e` |
| `custom/full` | 5 katmanın tamamı | 52.5 | 8.917 | 37 | 13 | `636cdc2cb1695d5a` |

## 2. `obfuscar/` — Obfuscar `2.2.40` (MIT)

Yapılandırmalar: `obfuscar/configs/*.xml`

| Profil | Uygulanan Korumalar | KiB | IL | `switch` | `ldstr` | SHA-256 (ilk 16) |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| `obfuscar/plain` | Yok (Temel) | 24.5 | 2.371 | 1 | 92 | `7c29e8f725e5898f` |
| `obfuscar/renamed` | Temel isim karartma (`ReuseNames=false`) | 22.0 | 2.371 | 1 | 92 | `689bd9b1eb1fdbbc` |
| `obfuscar/reuse-names` | İsim yeniden kullanımı / overloading (`ReuseNames=true`) | 22.0 | 2.371 | 1 | 92 | `47684703a45d6891` |
| `obfuscar/strings` | Yalnızca string gizleme (`HideStrings=true`, isimler açık) | 30.0 | 3.231 | 1 | 0 | `8b9fc8a84bc9237c` |
| `obfuscar/unicode-names` | Unicode isim karartma (`UseUnicodeNames=true`, `ReuseNames=true`) | 22.0 | 2.371 | 1 | 92 | `653e1b9d2d5a6d55` |
| `obfuscar/full` | `HideStrings` + `ReuseNames` + `OptimizeMethods` + tüm adlandırma | 24.0 | 3.231 | 1 | 0 | `f253cdaf1e5b8244` |

## 3. `confuserex/` — ConfuserEx 2 `v1.6.0` (MIT)

Yapılandırmalar: `confuserex/configs/*.crproj` *(Unity 6 `.NET Standard 2.1` uyumu için `ref proxy` ve `anti-tamper/debug/dump` hariç tutuldu.)*

| Profil | Uygulanan Korumalar | KiB | IL | `switch` | `ldstr` | SHA-256 (ilk 16) |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| `confuserex/plain` | Yok (Temel) | 24.5 | 2.371 | 1 | 92 | `7c29e8f725e5898f` |
| `confuserex/renamed` | `rename` (`letters`, `flatten`, `renPublic`, `renEnum`) | 27.0 | 2.375 | 1 | 92 | `a3750405c49c87fd` |
| `confuserex/constants` | `constants` (LZMA + şifreli sabit/string havuzu) | 44.0 | 5.348 | 1 | 13 | `808de7035dc8fd97` |
| `confuserex/control-flow` | `ctrl flow` (CFG düzleştirme) | 31.0 | 4.109 | 36 | 92 | `65fc81372ca08729` |
| `confuserex/constants-control-flow` | `constants` + `ctrl flow` | 59.0 | 9.222 | 68 | 13 | `46a9eb2150fa4bcd` |
| `confuserex/full` | `rename` + `constants` + `ctrl flow` + `anti ildasm` | 62.0 | 9.391 | 74 | 13 | `0219adbf01bc36a5` |

---

## Kullanım
- **ILSpy ile inceleme:** Herhangi bir `<araç>/<profil>/Assembly-CSharp.dll` dosyasını açabilirsin (veya Unity tipleri tam çözülsün istersen `builds/<araç>/<profil>/SlappyBird_Data/Managed/Assembly-CSharp.dll` yolunu aç).
- **Statik ölçüm (`IlAnalyzer`):**
  ```powershell
  dotnet run --project tools/il-analyzer -- il-stats experiments/client/assemblies/custom
  ```
- **Süreli inceleme kronometresi:**
  ```powershell
  python experiments\client\review_timer.py P01 --tool custom --source 321c15c
  python experiments\client\review_timer.py P01 --tool obfuscar --source 321c15c
  python experiments\client\review_timer.py P01 --tool confuserex --source 321c15c
  ```
- Detaylı 3'lü karşılaştırma raporu: [open_source_comparison.md](../../attack/open_source_comparison.md).
