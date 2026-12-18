# ILSpy ve dnSpyEx ile .NET kodunun okunması

**Sunum sorusu** — Aynı DLL'de ILSpy neden hem IL hem C# gösterebiliyor?

DLL, çalıştırılacak ara dil komutlarıyla bu komutların başvurduğu tip ve üye kayıtlarını içerir. Araç bunlardan C# ifadeleri türetir. Kaynak dosyadaki yorumlar, biçimlendirme ve tüm yerel değişken adları geri gelmeyebilir. Hata ayıklama bilgisi (PDB) bazı adları ve kaynak konumlarını sağlayabilir.

## Beş aşama

| Aşama | İşlem | Deneydeki karşılığı |
|---|---|---|
| 1. PE ve CLI metadata | Okuyucu tipleri, metotları ve imzaları çözümler. #Strings adları, #US kullanıcı metinlerini taşır. | renamed sürümünde adlar değişirken metot sayısı 74 kaldı. |
| 2. IL çözümleme | Metot gövdesindeki baytlar komutlara ve komutların kullandığı değerlere ayrılır. | strings-constants sürümünde ldstr sayısı 92’den 13’e indi. |
| 3. Kontrol akışı grafiği (CFG) | Aynı metot içindeki temel bloklar ve olası geçişler belirlenir. | control-flow sürümünde switch sayısı 1’den 22’ye çıktı. Bu sayı grafiğin kenar sayısını vermez. |
| 4. C# üretimi | Araç, yığın işlemlerinden ifadeler ve koşullar oluşturur. Sözdizimi ağacı (AST) C# olarak yazdırılır. | Aynı işlem farklı C# ifadeleriyle gösterilebilir. |
| 5. Düzenleme ve yeniden yazma | dnSpyEx ayrıca derleme düzenleme özellikleri sunar. Yeni çıktı üretilirse bunun bütünlüğü ve davranışı ayrıca doğrulanmalıdır. | Bu çalışmanın yapısal ölçümleri orijinal dosyalardan alındı. Değiştirilmiş DLL testi raporlanmadı. |

Bu tablo kavramsal bir özettir. Son aşama isteğe bağlıdır. ILSpy'da kodu görüntülemek DLL'yi değiştirmez.

## Kendi programımızdan örnek

IlAnalyzer, bir dosya bulunamadığında kullanıcıya ileti gösterir. C# görünümündeki `!File.Exists(path)` koşulu, incelenen Debug çıktısında File.Exists sonucunun sıfırla karşılaştırılmasıyla temsil ediliyor. ILSpy bu düşük seviyeli ifadeyi yeniden mantıksal olumsuzlama olarak gösterebiliyor.

**CFG ile çağrı grafiği arasındaki fark** — CFG tek metodun içindeki olası yolları gösterir. Çağrı grafiği metotlar arasındaki ilişkileri gösterir. Örneğin iki ayrı yerde aynı metot çağrılırsa iki çağrı komutu, tek bir çağıran–çağrılan çifti olabilir. Bizim call-stats komutumuz ilkini ölçer.

## Sunumda kullanılabilecek kısa anlatım

“Altı sürümü aynı ölçülerle karşılaştırdık. Sadece adları değiştirdiğimizde IL komutu sayısı 2.371’de kaldı. Tüm katmanlar birlikte uygulanınca 8.917’ye çıktı. Birinci sonuç, sayımların isimlerdeki anlam kaybını yakalamadığını gösteriyor. İkinci sonuç, dosyadaki kod miktarının arttığını gösteriyor. Bir kişinin kodu kaç saniyede anlayacağını ölçmek için ise ayrıca süreli deney gerekiyor.”

[ILSpy kaynak kodu](https://github.com/icsharpcode/ILSpy) · [dnSpyEx kaynak kodu](https://github.com/dnSpyEx/dnSpy) · [Deney sonuçları](../experiments/attack/structural_comparison.md)
