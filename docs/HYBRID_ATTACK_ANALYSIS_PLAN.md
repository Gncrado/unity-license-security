# SlappyBird — Hibrit Saldırı, Tersine Mühendislik ve Analiz Planı

> **Hedef Kitle:** Saldırı / Tersine Mühendislik tarafını üstlenen ekip arkadaşı ve onunla birlikte çalışan AI kodlama asistanı.  
> **Ders / Kapsam:** Computer Security — Unity Mono Lisans Güvenliği (Savunma vs. Tersine Mühendislik)  
> **Savunma Dalı:** `yigit` | **Unity Sürümü:** `6000.3.11f1` (Windows x64, Mono backend)

---

## 1. Proje Özeti ve Rol Dağılımı

Bu proje, Unity ile geliştirilmiş 2D **SlappyBird** oyunu üzerinde **istemci taraflı lisans doğrulama + IL obfuscation** yöntemlerinin tersine mühendisliğe ve crackleme girişimlerine karşı ne kadar direnç sağladığını; ayrıca **sunucu taraflı lisans doğrulama** (`server/LicenseServer.Api/`) ile farkını deneysel olarak ölçer.

- **Savunma Tarafı (Yiğit — tamamlandı):**
  - `unity/Assets/Editor/Obfuscator/` altında **Mono.Cecil** tabanlı, 5 katmanlı modüler IL obfuscator ve **SlappyBird → Obfuscator Studio** Unity Editor arayüzü geliştirildi.
  - Aynı kaynak koddan 6 farklı deney varyantı üretildi ve Unity Mono çalışma zamanında davranışsal eşdeğerlikleri doğrulandı.
- **Saldırı / Analiz Tarafı (Ekip Arkadaşı — bu dokümanın kapsamı):**
  - **Hibrit yaklaşım** izlenecek:
    1. **Bölüm A (Manuel Deney + Açık Kaynak Mimari Anlatımı):** Endüstri standardı **dnSpyEx** (ve yardımcı olarak **ILSpy**) ile 6 build'i inceleme, lisans mekanizmasını bulma, crackli DLL üretme, süre/zorluk ölçme ve bu araçların açık kaynak çalışma prensibini sunum/raporda açıklama.
    2. **Bölüm B (Kendi Geliştirilecek Otomatik IL Disassembler, Analyzer & Patcher Aracı):** `tools/il-analyzer/` altında C# (.NET) + `Mono.Cecil` ile kendi hafif IL disassembly, sezgisel lisans bulma ve otomatik patch aracını yazıp 6 varyant üzerinde otomatik karşılaştırma çalıştırma.

---

## 2. Mevcut Depo Yapısı ve Savunma Katmanları

```text
unity-license-security/
├── docs/
│   ├── API_CONTRACT.md                  # Sunucu API sözleşmesi ve kabul testleri
│   └── HYBRID_ATTACK_ANALYSIS_PLAN.md   # Bu doküman (Saldırı/Analiz planı)
├── experiments/
│   ├── client/                          # İstemci deneyi, measurements.csv ve hazır 6 Assembly-CSharp.dll
│   │   └── assemblies/                  # plain, renamed, strings-constants, control-flow, proxy-decoys, full DLL'leri (~198 KB)
│   └── server/                          # Sunucu doğrulama deneyi + results.csv
├── server/LicenseServer.Api/            # ASP.NET Core (.NET 10) + SQLite + JWT lisans sunucusu
├── unity/
│   └── Assets/
│       ├── SlappyBird/
│       │   ├── DemoLicenses.cs          # Lokal lisans kontrolü (SB-DEMO, SB-EXPIRED, OTHER-DEMO)
│       │   ├── SlappyBirdGame.cs        # Oyun akışı, UI, lokal & sunucu API modu
│       │   ├── ServerApi.cs             # HTTPS sunucu istemcisi (/api/auth/login, /api/game/start)
│       │   └── FlightRun.cs             # Uçuş fiziği ve skor mantığı
│       └── Editor/
│           ├── ServerApiBuild.cs        # Sunucu API build menüsü
│           └── Obfuscator/              # Modüler IL Obfuscator (Core / Passes / UI)
├── builds/                              # Build çıktıları (.gitignore ile ikililer hariç tutulur)
│   ├── plain/                           # Temel karartmasız build
│   ├── renamed/                         # Sadece İsim Karartma
│   ├── strings-constants/               # String Şifreleme + Sayısal Sabit Karartma
│   ├── control-flow/                    # Control Flow Flattening + Opak Önermeler
│   ├── proxy-decoys/                    # Proxy Çağrıları + Sahte Lisans Tuzakları
│   ├── full/                            # 5 katmanın tamamı
│   └── server-api/                      # Sunucu API'li build
└── obfuscation-reports/                 # Yerel sembol haritaları (.gitignore'da, Git'e girmez)
```

### Savunma Katmanları ve Uygulama Sırası

Obfuscator, kaynak `.cs` dosyalarına dokunmaz; yalnızca build içindeki `SlappyBird_Data/Managed/Assembly-CSharp.dll` dosyasını şu sırayla dönüştürür:

| Sıra | Katman ID | Açıklama | Bozduğu Analiz Adımı |
| ---: | --- | --- | --- |
| 10 | `proxy-decoys` | Çağrıları `CallBridge` aracı metotlarından geçirir; sahte lisans doğrulayıcı sınıflar (`ValidateKey`, sahte anahtarlar) ve ölü çağrılar ekler. | Çağrı grafiği (*Used By*) takibi ve sahte pozitif (decoy) karmaşası |
| 20 | `string-encryption` | `ldstr` string sabitlerini (`"SB-DEMO"`, `"SLAPPYBIRD"`, UI metinleri, URL'ler) RVA byte havuzunda şifreler; çalışma zamanında `StringVault.Decode` ile çözer. | Düz metin (`strings` / `Ctrl+Shift+K`) araması |
| 30 | `constant-encoding` | `int32`/`int64` sabitlerini (`2099`, `2020`, `401`, `403`, enum değerleri vb.) XOR/aritmetik ifadelere çevirir. | Tarih, HTTP kodu ve enum sabiti araması |
| 40 | `control-flow` | Metot akışını 0-stack segmentlere bölüp XOR anahtarlı `switch` durum makinesine düzleştirir; çalışma zamanlı opak önermeler (`((x*(x+1))&1)==0`) ekler. | C# decompiler okunabilirliği ve CFG analizi |
| 50 | `symbol-renaming` | Unity bağları (`SlappyBird.SlappyBirdGame`, `Awake`, `Update`, `JsonUtility` DTO alanları) hariç tüm sınıf, metot, alan, özellik, parametre ve yardımcı/tuzak adlarını `I/l/1/O/0` stiliyle değiştirir; namespace'leri ve `.pdb` dosyalarını temizler. | Sembol adı araması ve hızlı bağlam anlama |

---

## 3. Çalışma Kuralları ve Sınırlar (Ekip Arkadaşı & AI Asistanı İçin)

1. **Kör Deney Bütünlüğü:** Bölüm A (manuel deney) tamamlanana kadar `obfuscation-reports/` klasörüne (varsa) veya `mapping.txt` çözüm anahtarlarına bakma. Manuel ölçümler gerçekçi olmalı.
2. **Savunma Koduna Dokunma:** `unity/Assets/SlappyBird/` ve `unity/Assets/Editor/Obfuscator/` dosyalarını saldırıyı kolaylaştıracak şekilde değiştirme.
3. **Temiz Klasör ve Dal Düzeni:**
   - Kendi çalışma dalını aç (ör. `git checkout -b feature/attack-analysis`).
   - Yeni yazacağın IL analiz/patch aracını `tools/il-analyzer/` altına yerleştir.
   - Deney sonuçlarını `experiments/client/measurements.csv` ve gerekirse `experiments/attack/` altına kaydet.
4. **İkili Dosyaları Commit'leme:** `builds/` içindeki `.exe` / `.dll` çıktıları `.gitignore` kapsamındadır; yalnızca kaynak kod, deney CSV'leri ve dokümantasyon/ekran görüntüleri (küçük boyutta) commit'lenmelidir.
5. **Orijinal Build'leri Koruma:** Patch denemelerinde orijinal `builds/<varyant>/SlappyBird_Data/Managed/Assembly-CSharp.dll` dosyasını mutlaka yedekle veya patch'li çıktıyı ayrı bir kopya klasörde (ör. `builds-cracked/<varyant>/` — `.gitignore`'a eklenebilir) test et.

---

## 4. Bölüm A — Manuel Tersine Mühendislik & Patch Deneyi (dnSpyEx / ILSpy)

### 4.1 Kullanılacak Araçlar
- **Ana Araç:** **dnSpyEx** (güncel `dnSpy` fork'u) — C#/IL decompile, arama (`Ctrl+Shift+K`), çağrı grafiği (*Analyze*), metot/IL düzenleme ve *File → Save Module* ile DLL patchleme.
- **Yardımcı Araçlar:**
  - **ILSpy:** Özellikle `control-flow` ve `full` build'lerinde alternatif C#/IL görünümü için.
  - **Sysinternals `strings` (veya HxD):** `plain` ve `strings-constants` arasındaki düz metin sızıntısı farkını ekran görüntüsüyle belgelemek için.

### 4.2 Hedef Dosya ve Görevler
Her varyantta incelenecek dosya doğrudan repoda hazırdır (Unity kurmadan analiz edilebilir):
- **Hazır DLL yolu (GitHub'da mevcut):** `experiments/client/assemblies/<varyant>/Assembly-CSharp.dll`
- **Tam oyun build'i varsa:** `builds/<varyant>/SlappyBird_Data/Managed/Assembly-CSharp.dll`

*(Not: Patch'lenmiş DLL'yi çalışan `SlappyBird.exe` içinde denemek için temel `builds/plain/` kopyasındaki `SlappyBird_Data/Managed/Assembly-CSharp.dll` ile değiştirip çalıştırabilirsin; orijinal `experiments/client/assemblies/` dosyalarının üzerine yazma.)*

Test sırası (kolaydan zora):
1. `plain`
2. `renamed`
3. `strings-constants`
4. `control-flow`
5. `proxy-decoys`
6. `full`

Her varyant için kronometre tutarak şu iki görevi yürüt:
- **Görev 1 (Statik Analiz / Tespit):** Oyunun lisansı kabul etmek için kontrol ettiği iki koşulu (ürün kimliği ve son kullanma tarihi) ve doğrulamayı yapan gerçek metodu bul.
- **Görev 2 (Crack / Patch):** `Assembly-CSharp.dll` dosyasını dnSpyEx ile patch'le (ör. doğrulama metodunu her zaman `Accepted` (`2`) döndürecek şekilde değiştir veya `ValidateLicense` içindeki reddetme dalını atla), kaydet ve `SlappyBird.exe`'yi açıp **geçersiz bir kodla** (ör. `CRACK-TEST`) uçuş ekranına geçildiğini doğrula.

### 4.3 Kaydedilecek Metrikler
- `experiments/client/measurements.csv` dosyasını mevcut şemaya uygun doldur (`participant_id,source_commit,unity_editor_version,build_variant,review_order,correct_conditions,elapsed_seconds`).
- Ek olarak patch sonuçları için `experiments/attack/manual_patch_results.csv` oluşturulabilir:
  ```csv
  variant,locate_seconds,patch_seconds,crack_succeeded,false_leads_encountered,technique_used,notes
  ```
- Her varyanttan `DemoLicenses.Validate` (veya karşılığı olan karartılmış metot) için dnSpyEx ekran görüntüsü al — sunumda 6 aşamalı karşılaştırma görseli olarak kullanılacak.

### 4.4 Sunum İçin Açık Kaynak Araç Mimarisi Özeti
Hocaya dnSpyEx ve ILSpy'ın arka planda nasıl çalıştığını şu 5 aşamada açıklayabilirsin:
1. **PE / CLI Metadata Okuma (`dnlib` / `System.Reflection.Metadata`):** `.NET` DLL içindeki `TypeDef`, `MethodDef`, `FieldDef`, `#Strings` ve `#US` (User Strings) tabloları çözümlenir. → *`symbol-renaming` `#Strings` tablosunu, `string-encryption` `#US` tablosunu hedef alır.*
2. **IL Disassembly:** Her metodun RVA adresindeki ham CIL bytecode akışı (`ldarg`, `ldstr`, `ldc.i4`, `call`, `brfalse`, `ret`) okunur. → *`constant-encoding` sabit yüklemelerini şişirir.*
3. **Kontrol Akışı Grafiği (CFG):** Dallanma hedefleri üzerinden temel bloklar (basic blocks) ve kenarlar çıkarılır. → *`control-flow` düzleştirme ve opak önermeler CFG'yi tek bir merkezi `switch` düğümüne çökerterek yapay karmaşıklık üretir.*
4. **ILAst → C# Decompilation (`ICSharpCode.Decompiler`):** Yığın tabanlı IL, ifade ağaçlarına (AST) ve yapılandırılmış C# döngü/koşullarına çevrilir. → *`control-flow` + `proxy-decoys` okunabilir C# üretimini bozar.*
5. **Patch & Yeniden Yazma (`dnlib`):** Değiştirilen metot gövdesi yeniden derlenir/IL olarak yazılır ve yeni PE/DLL kaydedilir.

---

## 5. Bölüm B — Kendi Yazacağımız Otomatik IL Disassembler, Analyzer & Patcher Aracı

Bu araç, **savunmadaki her katmanın otomatik tersine mühendislik ve otomatik crack scriptlerine karşı etkisini** kanıtlamak için geliştirilecektir.

### 5.1 Konum ve Teknoloji Yığını
- **Klasör:** `tools/il-analyzer/`
- **Proje Tipi:** .NET Console Application (`SlappyBird.IlAnalyzer.csproj`, `net8.0` veya `net10.0`)
- **Kütüphane:** `Mono.Cecil` (NuGet paketi `Mono.Cecil` `0.11.6`, hem okuma/disassembly hem de IL patchleyip DLL yazma için)

### 5.2 Modüler Komut ve Özellik Tasarımı

Araç en az şu alt komutları desteklemelidir:

1. **`inspect <dllPath>`**
   - Assembly içindeki toplam tür, metot, alan, `ldstr`, `ldc.i4`, `switch`, `call`/`callvirt` sayılarını ve dosya boyutunu raporlar.
   - `UnityEngine.MonoBehaviour` türevlerini (`SlappyBirdGame`) ve yaşam döngüsü metotlarını listeler.

2. **`strings <dllPath> [--filter <text>]`**
   - Tüm metot gövdelerindeki `ldstr` komutlarını (`Type::Method`, IL offset, string değeri) döker.
   - Bilinen anahtar kelimelerin (`SB-DEMO`, `SLAPPYBIRD`, `SB-EXPIRED`, `OTHER-DEMO`, `/api/game/start`) bulunup bulunamadığını özetler.

3. **`disasm <dllPath> <TypeName::MethodName>`**
   - Hedef metodun imzasını, yerel değişkenlerini (`Variables`), exception handler'larını ve tüm IL talimatlarını (`IL_0000: opcode operand`) ekrana basar (kendi yazdığınız IL disassembler çıktısı).

4. **`callgraph <dllPath> [--root SlappyBird.SlappyBirdGame]`**
   - `SlappyBirdGame` metodlarından başlayan çağrı zincirini çıkarır.
   - `proxy-decoys` ve `full` varyantlarında çağrı derinliğinin nasıl arttığını ve ölü/tuzak çağrıların grafiği nasıl dallandırdığını gösterir.

5. **`find-license <dllPath>` (Çok Aşamalı Sezgisel Hedef Bulucu)**
   Üç farklı otomatik saldırı stratejisini sırayla deneyip hangisinin başarılı olduğunu raporlar:
   - **Strateji 1 — Sembol Adı Sezgiseli:** Tür veya metot adında `License`, `Validate`, `Check`, `Auth` geçen adayları arar. *(Not: `proxy-decoys` varyantında sahte `LicenseGuard.ValidateKey` sınıflarını da aday çıkararak sahte pozitif üretir!)*
   - **Strateji 2 — String / Sabit Sezgiseli:** Gövdesinde `"SB-DEMO"`, `"SLAPPYBIRD"` veya `2099`/`2020` sabitlerini kullanan metotları arar.
   - **Strateji 3 — Yapısal / İmza Sezgiseli:** `(string, System.DateTimeOffset)` parametresi alıp 3 değerlik bir enum (veya `int`) döndüren statik metotları arar; ek olarak `MonoBehaviour` buton/input akışından erişilen metotları puanlar.

6. **`patch <inputDll> <outputDll> --method <Type::Method> [--return-int 2]`**
   - Hedef metodun IL gövdesini temizler ve yerine doğrudan sabit dönüş değeri yazar:
     ```il
     ldc.i4 <returnInt>   // DemoLicenses.Validate için 2 = LicenseDecision.Accepted
     ret
     ```
   - `outputDll` olarak kaydeder (gerekirse `Managed` klasörünü resolver'a ekleyerek).
   - Patch sonrası doğrulama: Mümkünse patchlenen DLL'yi yükleyip rastgele geçersiz bir kodla (ör. `"INVALID-CRACK-CODE"`) metodun `2` (`Accepted`) döndürdüğünü doğrular.

7. **`benchmark <assembliesOrBuildsRootDir>`**
   - `experiments/client/assemblies/` (veya `builds/`) altındaki 6 varyantı (`plain`, `renamed`, `strings-constants`, `control-flow`, `proxy-decoys`, `full`) tek seferde tarar (hem `<root>/<varyant>/Assembly-CSharp.dll` hem de `<root>/<varyant>/SlappyBird_Data/Managed/Assembly-CSharp.dll` düzenini desteklemelidir).
   - Her varyant için:
     - İstatistikleri (`DLL KB`, tür sayısı, `switch` sayısı, görünür `ldstr` sayısı),
     - Strateji 1 / 2 / 3 sonuçlarını (`Bulundu` / `Başarısız` / `Sahte Pozitif`),
     - Otomatik patch denemesinin sonucunu
     Markdown ve CSV tablosu olarak `experiments/attack/automated_benchmark.md` ve `.csv` dosyalarına yazar.

### 5.3 6 Varyant Üzerinde Beklenen Otomatik Analiz Matrisi

| Varyant | Strateji 1 (İsim) | Strateji 2 (String/Sabit) | Strateji 3 (İmza/Yapı) | Beklenen Ders Çıkarımı |
| --- | :---: | :---: | :---: | --- |
| `plain` | Başarılı | Başarılı | Başarılı | Korunmasız Unity Mono DLL saniyeler içinde otomatik cracklenebilir. |
| `renamed` | **Kırıldı** | Başarılı | Başarılı | Yalnızca isim karartma string/sabit bazlı saldırıyı durduramaz. |
| `strings-constants` | Başarılı | **Kırıldı** | Başarılı | String ve sabitler gizlense de isim/imza açık kalır. |
| `control-flow` | Başarılı | Başarılı | Başarılı *(CFG karmaşık)* | Manuel okuma ve lokal dal patch'i zorlaşır; tek başına bulmayı gizlemez. |
| `proxy-decoys` | **Sahte Pozitif** | **Sahte Pozitif** | Başarılı *(gürültülü)* | Tuzak metotlar ve proxy katmanı otomasyonu ve çağrı takibini yanıltır. |
| `full` | **Kırıldı** | **Kırıldı** | Zorlaşmış / Gürültülü | Çok katmanlı savunma statik otomasyonu büyük ölçüde etkisizleştirir; ancak istemci tarafında *mutlak* güvenlik sağlamaz. |

---

## 6. İstemci vs. Sunucu Güvenliği Köprüsü (Sunumun Final Mesajı)

Projenin ikinci ayağı olan **sunucu taraflı lisans doğrulama** (`docs/API_CONTRACT.md` ve `builds/server-api/`) bu çalışmayı tamamlar:
- Lokal lisanslı (`plain`..`full`) sürümde saldırgan yeterince zaman harcayıp doğru metodu bulduğunda istemciyi patch'leyerek oyunu açabilir — **obfuscation kırılmayı imkânsız yapmaz, maliyetini (süresini) artırır.**
- Buna karşılık `ServerApi` sürümünde istemci tarafı patch'lense bile `POST /api/game/start` çağrısında sunucu JWT `sub` kimliğinden SQLite veritabanındaki lisansı kontrol eder; lisanssız kullanıcı (`player2`) için sunucu `403 Forbidden` döner ve `GameSessions` tablosunda oturum oluşmaz.
- İsteğe bağlı bonus deney: `SlappyBird → Obfuscator Studio` üzerinden `ServerApi` modu seçilerek `full-server` build'i de alınıp hem istemci karartması hem sunucu otoritesi birlikte test edilebilir.

---

## 7. AI Asistanı İçin Hızlı Başlangıç Talimatı (Handoff Prompt)

Ekip arkadaşın kendi AI asistanına aşağıdaki talimatı doğrudan verebilir:

```text
Bu repodaki docs/HYBRID_ATTACK_ANALYSIS_PLAN.md dosyasını oku.
Ben projenin saldırı ve tersine mühendislik tarafını yapıyorum.
Lütfen Bölüm 3'teki kurallara uyarak (unity/Assets/SlappyBird/ ve unity/Assets/Editor/Obfuscator/ kodlarına dokunmadan, obfuscation-reports/ klasörünü okumadan):
1. tools/il-analyzer/ altında .NET + Mono.Cecil tabanlı SlappyBird.IlAnalyzer CLI aracını Bölüm 5.2'deki komutlarla (inspect, strings, disasm, callgraph, find-license, patch, benchmark) modüler şekilde geliştir.
2. experiments/client/assemblies/ altındaki hazır 6 varyantta (plain, renamed, strings-constants, control-flow, proxy-decoys, full) benchmark komutunu çalıştırıp sonuçları experiments/attack/ altına raporla.
3. plain/Assembly-CSharp.dll dosyasının bir kopyasında otomatik patch komutunu test ederek geçersiz lisans koduyla Accepted (2) döndüğünü doğrula (orijinal experiments/client/assemblies/ dosyalarını değiştirme).
```

---

## 8. Teslim ve Doğrulama Kontrol Listesi

- [ ] `tools/il-analyzer/` derleniyor ve tüm 7 komut (`inspect`, `strings`, `disasm`, `callgraph`, `find-license`, `patch`, `benchmark`) hatasız çalışıyor.
- [ ] `plain` build'in kopyası üzerinde otomatik patch ile crack doğrulanıyor, orijinal `builds/` dosyaları bozulmuyor.
- [ ] `experiments/attack/automated_benchmark.md` ve `.csv` 6 varyantın kıyaslama sonuçlarını içeriyor.
- [ ] Manuel dnSpyEx/ILSpy deney süreleri `experiments/client/measurements.csv` ve `experiments/attack/manual_patch_results.csv` dosyalarına işlendi.
- [ ] Her varyanttan en az 1 dnSpyEx karşılaştırma ekran görüntüsü alındı.
- [ ] Sunum için dnSpyEx/ILSpy açık kaynak mimarisi (metadata → IL → CFG → AST → patch) ve istemci vs. sunucu güvenliği karşılaştırması hazırlandı.
