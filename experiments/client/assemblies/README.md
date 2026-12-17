# Deney Assembly Çıktıları (`Assembly-CSharp.dll`)

Bu klasör, Unity **6000.3.11f1** (Windows x64, Mono) ile aynı kaynak koddan (`Seed = 20261214`, Lokal Lisans modu) üretilen 6 deney varyantının yalnızca oyun mantığını içeren `Assembly-CSharp.dll` dosyalarını (toplam ~198 KB) barındırır.

| Varyant | Uygulanan Katmanlar | Boyut (KB) | SHA-256 (ilk 16) |
| --- | --- | ---: | --- |
| `plain/Assembly-CSharp.dll` | Yok (Temel) | 24.5 | `7c29e8f725e5898f` |
| `renamed/Assembly-CSharp.dll` | `symbol-renaming` | 25.5 | `fe15bbb2c7842754` |
| `strings-constants/Assembly-CSharp.dll` | `string-encryption`, `constant-encoding` | 33.5 | `778772ada93c894a` |
| `control-flow/Assembly-CSharp.dll` | `control-flow` | 29.5 | `5bfda93495126ad2` |
| `proxy-decoys/Assembly-CSharp.dll` | `proxy-decoys` | 32.5 | `c29907d1dd7fc60e` |
| `full/Assembly-CSharp.dll` | 5 katmanın tamamı | 52.5 | `636cdc2cb1695d5a` |

## Kullanım
- **Statik analiz / tersine mühendislik:** İlgili `Assembly-CSharp.dll` dosyasını doğrudan **dnSpyEx**, **ILSpy** veya `tools/il-analyzer` ile açabilirsin; Unity kurulumu gerekmez.
- **Patch'lenen DLL'yi oyunda çalıştırma:** Tam Windows build klasöründeki (`builds/plain/SlappyBird_Data/Managed/Assembly-CSharp.dll`) dosyanın yedeğini alıp patch'lenmiş DLL'yi onun yerine koyarak `SlappyBird.exe` üzerinden test edebilirsin.
- **Kural:** Bu klasördeki orijinal DLL dosyalarının üzerine yazma; patch çıktılarını ayrı bir geçici klasöre kaydet.
