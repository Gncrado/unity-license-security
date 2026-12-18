# İstemci deneyi

Aynı Git commit'inden karartmasız (`plain`) ve yalnızca isim karartması uygulanmış (`renamed`) iki Unity Mono build'i hazırla. Her iki sürümde de aynı lisans girdilerinin aynı sonucu verdiğini doğrula.

Her denemede katılımcıya oyunun lisansı hangi koşullarda kabul ettiğini sor. Doğru açıklanan her koşula bir puan ver. Doğru ürün ve geçerli süre koşullarından toplam 0–2 puan alınabilir.

Her inceleme için [measurements.csv](measurements.csv) dosyasına bir satır yaz. Anonim katılımcı kimliğini, kaynak commit'i, Unity sürümünü, build türünü, inceleme sırasını (1 veya 2), puanı ve geçen süreyi saniye olarak kaydet.

## Çevrimdışı ölçüm aracı

Python 3.9 veya üzeri yeterli. Depo kökünde çalıştırın. Tek seferde bir kayıt aracı açık tutun. P01 yerine her katılımcı için ayrı bir anonim kod kullanın.

**Altı sürümlü ek deney** için aşağıdaki komut `measurements_six.csv` oluşturur. Sıra plain, renamed, strings-constants, control-flow, proxy-decoys ve full şeklindedir.

```cmd
python experiments\client\review_timer.py P01
```

**İki sürümlü özgün deney** için aşağıdaki komut mevcut `measurements.csv` dosyasına kayıt ekler.

```cmd
python experiments\client\review_timer.py P02 --mode pair
```

1. Ön incelemeye katılmamış kişiye yalnızca görev sorusunu ve DLL’leri verin. Bu sayfada puanlama anahtarı yer aldığı için katılımcıya göstermeyin. Daha önce sürümleri görmüş kişilerle yapılan denemeleri ayrı bir pilot çalışmada tutun.
2. Araç dosya yolunu yazdırınca ILSpy’da dosya seçme penceresini hazırlayın. Konsolda Enter’a basıp hemen dosyayı açın. Yanıtı ayrı bir yere kaydedin. Kesinleştirdiğinizde konsolda tekrar Enter’a basın. Pencereler arası geçiş süreye dahildir.
3. Her tamamlanan süre hemen kaydedilir. Ctrl+C ile durdurup aynı komutla devam edebilirsiniz. Yarım kalan denemeyi ilk karşılaşma olarak değerlendirmeyin. Önceki kayıtları yeniden başlatmak için silmeyin.
4. Son sürümden sonra değerlendiren kişi her yanıta 0–2 puan verir. Enter puanlamayı erteler. Boş puan sıfır değildir. Sabit sıra nedeniyle öğrenme etkisi mümkündür.
5. Unity projesinin derlendiği commit doğrulanmışsa komuta ilk çalıştırmadan itibaren `--source` ve ardından commit kimliğini ekleyin. Bilinmiyorsa alan boş kalır. DLL yükleme commit’i otomatik olarak kaynak commit sayılmaz. Unity sürümü bu deney seti için 6000.3.11f1 olarak kaydedilir.

Kronometre DLL’leri çalıştırmaz. Eski ekran görüntülerinden süre veya puan türetmez. Kayıtlar katılımcı kodu ve deney sırasına göre tutulur. Katılımcı adını, hesap bilgisini veya parolayı kaydetmeyin.

[Testler](test_review_timer.py) geçici klasörde yapay saatle çalışır. Gerçek ölçüm dosyalarına dokunmaz.

```cmd
python -B -m unittest discover -s experiments\client -p test_review_timer.py
```

[Araç mimarisi ve sunum anlatımı](../../docs/ILSPY_DNSPY_TR.md) · [Yapısal karşılaştırma](../attack/structural_comparison.md)
