# unity-license-security

Unity'de lisans doğrulama ve isim karartma etkisini inceleyen SlappyBird projesi.

| Klasör | İçerik |
| --- | --- |
| [unity/](unity/) | SlappyBird Unity projesi ve modüler IL obfuscator (`Assets/Editor/Obfuscator/`) |
| [server/](server/) | Lisans servisi ve test ortamı |
| [docs/](docs/) | [API sözleşmesi](docs/API_CONTRACT.md) ve [hibrit saldırı/analiz planı](docs/HYBRID_ATTACK_ANALYSIS_PLAN.md) |
| [experiments/client/](experiments/client/) | İstemci deneyi ve ölçüm tablosu |
| [experiments/server/](experiments/server/) | Sunucu deneyi ve sonuç tablosu |
| [builds/plain/](builds/plain/) | Karartmasız Unity Mono build çıktısı |
| [builds/renamed/](builds/renamed/) | Yalnızca isim karartması uygulanan Unity Mono build çıktısı |
| [builds/server-api/](builds/server-api/) | Sunucu API'sine bağlanan Windows x64 Mono build çıktısı |

Unity Hub'da proje klasörü olarak `unity/` dizinini seç. Proje Unity **6000.3.11f1** kullanıyor. `Assets/Scenes/SampleScene.unity` sahnesini açıp **Play** düğmesine bas. Lisans ekranında `SB-DEMO` koduyla uçuş ekranına geçebilirsin.

## Modüler Obfuscator (Savunma)

Unity üst menüsünden **SlappyBird → Obfuscator Studio** penceresini açarak 5 katmanı (`proxy-decoys`, `string-encryption`, `constant-encoding`, `control-flow`, `symbol-renaming`) tek tek veya hazır deney profilleriyle (`plain`, `renamed`, `strings-constants`, `control-flow`, `proxy-decoys`, `full`) uygulayabilirsin. Arayüz hem lokal lisanslı hem sunucu API'li build üretir; sembol haritaları Git dışı tutulan `obfuscation-reports/` klasörüne kaydedilir.

Saldırı ve tersine mühendislik deneyi için [Hibrit Saldırı ve Analiz Planı](docs/HYBRID_ATTACK_ANALYSIS_PLAN.md) dokümanını takip et.

## Sunucu API'li sürüm

Sunucuyu [API sözleşmesindeki yerel kurulum adımlarıyla](docs/API_CONTRACT.md#1-local-development-setup) başlat. Unity'de **SlappyBird → Build Server API (Windows x64)** menüsü `builds/server-api/SlappyBird.exe` çıktısını üretir. Editörde denemek için `SampleScene` içindeki **Main Camera → Slappy Bird Game → Use Server Api In Editor** ayarını etkinleştir.

İstemci varsayılan olarak `https://localhost:7210` adresine bağlanır ve işletim sisteminin HTTPS sertifika doğrulamasını kullanır. Başka bir güvenilir HTTPS adresi kullanacaksan oyunu başlatmadan önce `SLAPPYBIRD_API_URL` ortam değişkenini ayarla. Hesabınla giriş yaptıktan sonra **Oyunu başlat** düğmesine bas. Her tur için sunucu yeni bir oyun oturumu açar ve kimliği uçuş ekranında görünür.
