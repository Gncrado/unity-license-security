# Altı sürümün yapısal karşılaştırması

| Varyant | KiB | Tip | Metot | switch | ldstr |
|---|---:|---:|---:|---:|---:|
| plain | 24.5 | 19 | 74 | 1 | 92 |
| renamed | 25.5 | 19 | 74 | 1 | 92 |
| strings-constants | 33.5 | 21 | 76 | 1 | 13 |
| control-flow | 29.5 | 20 | 75 | 22 | 92 |
| proxy-decoys | 32.5 | 23 | 208 | 1 | 95 |
| full | 52.5 | 26 | 211 | 37 | 13 |

Tip sayısı iç tipleri içerir. <Module> sayılmaz. Her switch komutu bir kez sayılır.
ldstr sütunu IL içindeki metin yükleme komutlarını sayar. Aynı metin birden çok kez yüklenebilir.
Bu sayılar çalışma sıklığını veya güvenlik düzeyini ölçmez.

Kapsam dışında kalan ölçümler: lisans tespit stratejileri, yama sonuçları ve manuel süreler.
