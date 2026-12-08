# Sunucu deneyi

Test hesabı ve lisans durumuna göre sunucunun oyun oturumu oluşturup oluşturmadığını kontrol et. Her denemede ilgili isteği veritabanındaki oturum kaydıyla eşleştir.

| Senaryo | Beklenen karar | Beklenen yeni oturum |
| --- | --- | --- |
| Geçerli hesap oturumu ve etkin lisans | Kabul | 1 |
| Geçerli hesap oturumu ve etkin lisans yok | Ret | 0 |
| Hesap oturumunun süresi dolmuş | Yeniden giriş | 0 |
| Sunucuya ulaşılamıyor | İstemcide bağlantı hatası | 0 |

Her deneme için [results.csv](results.csv) dosyasına bir satır yaz. İstek kimliği ve yanıt süresi kaydedilebildiyse ilgili alanları doldur.
