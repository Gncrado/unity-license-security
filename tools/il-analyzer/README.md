# IL Analyzer kullanım kılavuzu

Bu araç Unity Mono DLL dosyalarını çalıştırmadan inceler. [Altı sürümün sonuçlarını ve grafiklerini açın.](../../experiments/attack/structural_comparison.md)

## Kurulum

Windows CMD’de depo kökünden çalışın. .NET 10 SDK gerekir. İlk derlemede Mono.Cecil 0.11.6 paketi yerel önbellekte yoksa NuGet erişimi gerekir. Hazır DLL dosyaları için Unity kurulumu gerekmez.

```cmd
dotnet build tools\il-analyzer
```

## Tek dosya

### inspect

Assembly adı, sürümü, modülü, tip ve metot sayıları ile bağımlılıklarını gösterir. Dosya boyutunu bayt olarak, alan sayısını ve ldstr, ldc.i4, switch, call, callvirt komutlarının sayısını verir. ldc.i4 sayımına kısa ve sabit değerli biçimler de dahildir. İç tipler sayılır. `<Module>` hariç tutulur.

```cmd
dotnet run --project tools\il-analyzer -- inspect experiments\client\assemblies\plain\Assembly-CSharp.dll
```

Aynı modüldeki kalıtım zincirini izleyerek UnityEngine.MonoBehaviour türevlerini bulur. Bildirilen yaygın Unity yaşam döngüsü metotlarını ad ve imzaya göre listeler. Harici DLL’lerdeki ara sınıfları çözmez. Çalışma sıklığı ölçülmez. [Altı sürümün sonuçları](../../experiments/attack/inspect_metrics.csv) her sürümde SlappyBirdGame için Awake ve Update gösteriyor.

### strings

Metinleri göstermeden yükleme sayısını, farklı değer sayısını, yükleme başına ortalama ve en yüksek UTF-16 uzunluğunu ve birden fazla kez yüklenen farklı değer sayısını verir. Büyük ve küçük harfler ayrıdır. Boş metin bir değerdir. Plain için beklenen satır `92,74,13.82,46,6`.

```cmd
dotnet run --project tools\il-analyzer -- strings experiments\client\assemblies\plain\Assembly-CSharp.dll
```

## Altı sürüm

Aşağıdaki komutlar klasör yolu alır. Her sürümde önce doğrudan Assembly-CSharp.dll, ardından SlappyBird_Data/Managed altındaki kopya aranır. Altı sürümün tamamı gereklidir.

### benchmark

```cmd
dotnet run --project tools\il-analyzer -- benchmark experiments\client\assemblies
```

**Bu komut üç dosyayı yeniler.** Elle yazdığınız notları ayrı tutun.

- `assembly_metrics.csv` çalışma dizininde oluşur. Depodaki `experiments/client/assembly_metrics.csv` ayrı bir referans kopyasıdır.
- `experiments/attack/automated_benchmark.csv` ve `experiments/attack/automated_benchmark.md` temel yapısal sonuçları içerir.

### il-stats

```cmd
dotnet run --project tools\il-analyzer -- il-stats experiments\client\assemblies
```

Toplam IL komutunu, koşullu ve koşulsuz dallanmaları, switch ve ldstr sayılarını konsola yazar. switch ayrı sayılır. Plain için beklenen satır `plain,2371,81,30,1,92`.

### call-stats

```cmd
dotnet run --project tools\il-analyzer -- call-stats experiments\client\assemblies
```

Toplam çağrı sayısı call, callvirt ve calli komutlarının toplamıdır. newobj ayrı gösterilir. Plain için beklenen satır `plain,209,201,0,410,52`. Bu ölçüm çalışma zamanındaki çağrı sıklığını veya metotlar arası bağlantıları göstermez.

## Grafiği yeniden üretme

Grafik, depodaki [metadata](../../experiments/client/assembly_metrics.csv), [IL](../../experiments/attack/il_stats.csv), [metin](../../experiments/attack/string_metrics.csv) ve [çağrı](../../experiments/attack/call_stats.csv) tablolarından üretilir. Yukarıdaki komutlar bu dört referans tablosunu otomatik güncellemez. Yeni deneylerde önce tabloların aynı sürüm setinden geldiğini doğrulayın. Python 3.9 veya üzeri yeterlidir.

```cmd
python experiments\attack\plot_metrics.py
```

Çıktı `experiments/attack/comparison.svg` dosyasıdır. Eksik veya yinelenen sürüm, tutarsız ldstr sayısı ya da hatalı çağrı toplamı varsa betik durur.
