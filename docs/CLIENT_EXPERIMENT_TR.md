# SlappyBird deney ve sunum notları

## 1. Karartma neyi değiştiriyor?

Aynı oyunun altı sürümünü karşılaştırıyoruz. plain başlangıç sürümü. renamed yalnızca adları değiştiriyor. strings-constants metin ve sayıların gösterimini, control-flow karar akışını, proxy-decoys çağrı yapısını değiştiriyor. full katmanları birlikte uyguluyor. Araştırma sorumuz şu: Aynı davranışı açıklamak için gereken süre ve doğru açıklanan koşul sayısı nasıl değişiyor?

## 2. Ölçüm öncesi

Depo kökünde Python 3.9 veya üzeri ile çalıştırın.

```powershell
python tools/analysis/build_inventory.py
```

Araç her çalıştırmada experiments/attack/build_inventory.csv dosyasını yeniler. Önceki kaydı karşılaştırma için ayrı saklayın. missing dosyanın bulunamadığını, unexpected_header ilk iki baytın MZ olmadığını gösterir. Bu iki durumda çıkış kodu 1 olur. present yalnızca başlık ön kontrolünü geçtiğini gösterir. SHA-256 ile aynı dosyanın kullanıldığını kontrol edebiliriz. Boyut veya özet farkından güvenlik düzeyi çıkaramayız.

Aynı kaynak commit'i ve Unity sürümüyle üretilen altı profilde aynı geçerli ve geçersiz girdilerin sonuçlarını karşılaştırın. Davranış farklıysa süreleri karşılaştırmadan önce farkı kaydedin.

[Mevcut deney](../experiments/client/README.md) plain ve renamed ile sınırlı. Mevcut CSV'de sıra 1–2 olarak kalmalı. Altı profilli ek deneyde aynı sütunlarla ayrı kayıt tutun. İnceleme sırasını katılımcılar arasında değiştirin. İlk incelemede öğrenilen kurallar sonraki süreleri kısaltabilir. Ürün ve süre için birer puan verin. Her profil için katılımcı sayısını, ortanca süreyi ve 2/2 alanların oranını birlikte sunun. Eksik ölçümü sıfır saymayın.

## 3. ILSpy ve dnSpyEx ekranda ne gösteriyor?

Derlenmiş .NET dosyasındaki metadata, türleri ve metot imzalarını tanımlar. Metot gövdesinde IL komutları bulunur. Çözücü, dallanmalardan hangi kod bloklarının birbirini izleyebileceğini gösteren bir kontrol akış grafiği (CFG) kurabilir. Üst düzey ifadeler sözdizimi ağacında (AST) temsil edilip C# olarak gösterilir. Bu, kavramsal bir özettir. Özgün yorumlar ve yerel adlar geri gelmeyebilir. Her profilde aynı araç sürümünü ve görünümü kullanıp ekran görüntüsünü profil adıyla saklayın.

## 4. Sunucu hangi kararı koruyor?

SlappyBird'de iki ayrı gözlem var. Oyuncu uçuş ekranını görüyor mu? Sunucu yeni bir oturum kaydetti mi? İlkini ekrandan, ikincisini sunucu kaydından doğrularız. Karartma inceleme maliyetini etkileyebilir. Sunucu ise kendi yönettiği oturumun açılmasına karar verir. Çevrimdışı oynanan bölümün tamamı bu kararla korunmaz.

[API sözleşmesine](API_CONTRACT.md) göre beklenen sonuçlar aşağıda. Unity uçtan uca ölçümleri bekliyor.

| Senaryo | Beklenen yanıt | Yeni oturum |
|---|---|---:|
| Aktif lisans ve geçerli JWT | 200 | 1 |
| Lisans yok, JWT geçerli | 403 | 0 |
| JWT süresi dolmuş | 401 | 0 |
| Sunucu kapalı | Bağlantı hatası | 0 |

Her denemede görülen yanıtı, varsa istek kimliğini ve oturum sayısındaki değişimi kaydedin. Sunucu kapalıyken kayıt sayısını yeniden erişim sağlandığında kontrol edin.
