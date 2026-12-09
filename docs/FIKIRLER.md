# Kiyan · fikir ve iyileştirme analizi (9 Aralık 2026)

Geliştirmeden önce karar vermek için. Her fikirde üç ölçü var, hepsi 1–3 arası:

- **D (Değer):** senin günlük kullanımına katkısı
- **E (Emek)**
- **R (Risk)**

**Puan = D × 2 − E − R.** Fizibilite notları bu bilgisayarda kontrol edildi: Windows 11 26H2 Insider, build 26320.

## 1. Araştırmanın özeti

- **iOS Live Activities:** Dynamic Island'ın gücü, başı ve sonu olan işlerden geliyor (zamanlayıcı, teslimat, maç skoru). Üç görünümü var: kompakt, minimal (aynı anda iki etkinlik) ve genişletilmiş. Kiyan'da bugün tek bir “etkinlik” var: medya ya da zamanlayıcı. **En büyük yapısal fark bu.**
- **Dynamic Edge (referans):** Ayarların çoğu karşılandı. Kalanlar: müzik çalarken de kapsülde modüler bileşenler (pil, Bluetooth, CPU, “gözler”), görselden metin okuma (OCR), “Sessiz Uyku Modu”.
- **macOS'teki benzerleri:**
  - NotchNook / NotchNest: Dosya Tepsisi, AirDrop alanı, takvim, kamera aynası, kısayollar, Pomodoro
  - Alcove: görsel ve animasyon odaklı
  - boring.notch: açık kaynak, müzik ve görselleştirici odaklı
  - Atoll: pil / odak / ekran kaydı etkinlikleri, CPU / GPU / ağ izleme
- **Windows'taki benzerleri:**
  - Atoll (Windows): şarkı sözü, canlı etkinlikler, ekran görüntüsü + OCR, hava durumu, yapay zekâ sohbeti
  - DynamicWin: bileşenler ve dosya tepsisi
- **Kullanılabilir Windows arabirimleri:**
  - **Uygulama bildirimlerini okuma** (`UserNotificationListener`): izin ve paket kimliği ister; Kiyan paketsiz olduğu için önce MSIX gerekir.
  - **Odak oturumu** (`FocusSessionManager`): Windows 11'de var. Genel “rahatsız etme” durumu için de belgelenmiş `SHQueryUserNotificationState` var.
  - **Sanal masaüstü olayları:** belgelenmemiş COM; kütüphaneler 22631 ve 26100 sürümlerini destekliyor, bu bilgisayardaki **26320 desteklenmiyor**. Ayrıca yalnızca 1 masaüstün var. Değeri düşük.
  - **Discord:** yerel RPC sunucusu üzerinden ses kanalı, konuşan kişi ve sessiz durumu okunabiliyor (`GET_SELECTED_VOICE_CHANNEL`, `SPEAKING_START/STOP`). Bunun için bir Discord geliştirici uygulaması ve yetkilendirme gerekiyor.
  - **OBS:** obs-websocket 5, OBS 28 ve üstünde içinde geliyor. Kayıt / yayın durumu ve olayları; .NET istemcisi `obs-websocket-dotnet` 5.7.
- **Bu bilgisayarda bulunanlar:**
  - OBS, Steam, EA, Discord (şu an açık), Spotify, LocalSend kurulu.
  - Mikrofon / kamera kullanım kaydı (`CapabilityAccessManager`) mevcut.
  - `Windows.Media.Ocr` mevcut.
  - Kiyan'ın günlük (log) klasörü yok.

## 2. Bütün fikirler · puana göre

| # | Fikir | Grup | D | E | R | Puan |
|---|---|---|---|---|---|---|
| A1 | Windows'ta otomatik derleme + öz test (GitHub Actions) | Zemin | 3 | 1 | 1 | **4** |
| A2 | Yerel hata günlüğü ve çökme kaydı | Zemin | 3 | 1 | 1 | **4** |
| D1 | Görselden metin (OCR) | Pano | 3 | 1 | 1 | **4** |
| B2 | Mikrofon / kamera kullanımda göstergesi | Etkinlik | 3 | 1 | 1 | **4** |
| G2 | Ekran görüntüsü etkinliği (önizleme → kopyala / OCR / kaydet) | Windows | 3 | 2 | 1 | **3** |
| B3 | Ağ kesintisi / gecikme etkinliği | Etkinlik | 3 | 2 | 1 | **3** |
| D2 | Dosya Tepsisi (tut, başka yere sürükle) | Pano | 3 | 2 | 1 | **3** |
| H3 | Claude / Codex kullanım limiti bileşeni | Kişisel | 3 | 2 | 1 | **3** |
| B1 | **Etkinlik altyapısı + iki etkinlik yan yana** | Etkinlik | 3 | 2 | 2 | **2** |
| B4 | Raspberry Pi / servis sağlığı (Super Pi, bot, NetBird) | Etkinlik | 3 | 2 | 2 | **2** |
| C1 | Ses çıkışı seçici (hoparlör ↔ kulaklık) | Medya | 3 | 2 | 2 | **2** |
| E1 | Müzik çalarken de kapsülde bileşenler (pil, BT, CPU) | Bileşen | 2 | 1 | 1 | **2** |
| D4 | Bağlantı kartında QR kodu | Pano | 2 | 1 | 1 | **2** |
| C4 | Zaman çizgisinde tekerlekle sarma | Medya | 2 | 1 | 1 | **2** |
| C3 | Mikrofonu sessize al düğmesi | Medya | 2 | 1 | 1 | **2** |
| J2 | Ayarları dışa / içe aktar (yedek) | Kalite | 2 | 1 | 1 | **2** |
| A4 | EQ opaklık kademesi + panel kapanış eğrisi (sleepytoken önerisi) | Zemin | 2 | 1 | 1 | **2** |
| A3 | Tek oturumda kaynak rozeti tıklanabilir görünmesin (2.1 borcu) | Zemin | 2 | 1 | 1 | **2** |
| F2 | OBS kayıt / yayın göstergesi + başlat / durdur | Oyun-yayın | 2 | 1 | 1 | **2** |
| G3 | Klavye düzeni (TR-Q / EN) ve Caps Lock göstergesi | Windows | 2 | 1 | 1 | **2** |
| B5 | Şarj başladı / düşük pil etkinliği | Etkinlik | 2 | 1 | 1 | **2** |
| D3 | LocalSend ile telefona gönder | Pano | 3 | 3 | 2 | **1** |
| J4 | Görsel regresyon (öz test PNG'leri ile karşılaştırma) | Kalite | 2 | 2 | 1 | **1** |
| I1 | Daha “sıvı”, yaylı biçim geçişleri | Görünüm | 2 | 2 | 1 | **1** |
| G1 | Odak oturumu / Rahatsız Etme göstergesi | Windows | 2 | 2 | 1 | **1** |
| C2 | Uygulama başına ses karıştırıcı | Medya | 2 | 2 | 1 | **1** |
| H4 | sleepytoken gece özeti sabah adada | Kişisel | 2 | 2 | 1 | **1** |
| G4 | USB takıldı / çıkarıldı + güvenli çıkar | Windows | 2 | 2 | 1 | **1** |
| F3 | Steam / EA indirme ve güncelleme ilerlemesi | Oyun-yayın | 2 | 2 | 1 | **1** |
| C5 | Genişletilmiş adada 3 satır akan söz | Medya | 2 | 2 | 1 | **1** |
| F1 | Discord ses kanalı: kim konuşuyor, sessiz, süre | Oyun-yayın | 3 | 3 | 3 | **0** |
| B8 | Uygulama bildirimlerini adada gösterme | Etkinlik | 3 | 3 | 3 | **0** |
| E2 | Pomodoro + Windows Odak eşleme | Bileşen | 2 | 2 | 2 | **0** |
| G8 | Harici monitör parlaklığı (DDC/CI) | Windows | 2 | 2 | 2 | **0** |
| A6 | Kendini güncelleme | Zemin | 2 | 2 | 2 | **0** |
| B6 | Tarayıcı indirme ilerlemesi | Etkinlik | 2 | 2 | 2 | **0** |
| C6 | Kapak rengini ilerleme çubuğu / EQ'ya da uygula | Medya | 1 | 1 | 1 | **0** |
| C7 | Müzik Radarı geçmişi + “Sanatçı – Parça” kopyala | Medya | 1 | 1 | 1 | **0** |
| D5 | Renk kartında HEX / RGB / HSL dönüşümü | Pano | 1 | 1 | 1 | **0** |
| J1 | Hakkında'da Kiyan'ın kendi CPU / RAM kullanımı | Kalite | 1 | 1 | 1 | **0** |
| E4 | Takvim / yaklaşan toplantı | Bileşen | 2 | 3 | 2 | **-1** |
| E3 | Hava durumu (Open-Meteo) | Bileşen | 1 | 1 | 2 | **-1** |
| E6 | Sistem sekmesi (CPU / RAM / ağ grafikleri) | Bileşen | 1 | 2 | 1 | **-1** |
| B7 | Sıcaklık uyarısı (yönetici izni gerekir) | Etkinlik | 2 | 3 | 3 | **-2** |
| E5 | Kamera aynası | Bileşen | 1 | 2 | 2 | **-2** |
| A5 | Paket boyutunu küçültme (185 MB) | Zemin | 1 | 2 | 2 | **-2** |
| G7 | Sanal masaüstü adı (1 masaüstü, build desteklenmiyor) | Windows | 1 | 2 | 3 | **-3** |

## 3. Ayrıntılar

### A · Zemin ve kalite
- **A1 Actions:** sleepytoken yamasındaki `accent is X or Y ? [...]` derleme hatası ancak bu bilgisayarda yakalandı. `windows-latest` üzerinde `dotnet publish` ve `Kiyan.exe --self-test` çalıştırılır. Her push'ta ve sleepytoken dalında kırmızı / yeşil sonuç alınır.
- **A2 Günlük:** `%LOCALAPPDATA%\Kiyan\logs`, son 5 dosya tutulur. Yakalanmamış istisnalar, dağıtıcı (dispatcher) hataları ve kapanış nedeni yazılır. Dün Kiyan iz bırakmadan kapanmıştı.
- **A3:** 2.1'de rozeti hep etkin yaptım; tek oturumda tıklama hiçbir şey yapmıyor. Görünüm `Sources > 1` olmalı, ad yine görünmeli.
- **A4:** EQ çubuklarında yüksekliğe göre %60→%100 opaklık; panel kapanışına `CubicEase EaseIn`.
- **J2:** Ayar yedeği tek JSON dosyası. Yeniden kurulumda ve Mac mini'deki deneme kopyasında işe yarar.
- **J4:** Öz testin ürettiği PNG'ler bir referans setiyle karşılaştırılır; görünüm bozulursa test kırmızı olur.

### B · Canlı etkinlikler (en büyük adım)
- **B1 Altyapı:** Bugünkü `countdownHeader`, `noticeText` ve medya mantığı tek bir **öncelik kuyruğuna** taşınır. Her etkinlikte: kompakt görünüm, genişletilmiş görünüm, öncelik, bitiş zamanı, ekran okuyucu duyurusu. Kompakt kapsül iki etkinliği yan yana gösterebilir (ör. müzik + geri sayım, kayıt + mikrofon). Aşağıdaki B, F, G ve H fikirleri bu altyapıyla ucuzlar.
- **B2 Mikrofon / kamera:** `HKCU\…\CapabilityAccessManager\ConsentStore\{microphone,webcam}` altında `LastUsedTimeStop = 0` ise cihaz kullanımda demektir. Hangi uygulamanın kullandığı da okunabilir. Turuncu / yeşil nokta. Yönetici izni gerekmez.
- **B3 Ağ:** 1.1.1.1 ve modeme hafif ping; kesinti ya da > 100 ms gecikmede uyarı ve son 10 dakikanın grafiği. AX201 kartındaki dönemsel gecikmeyi ve DNS'in Yandex'e yönlendirilmesini o anda görünür yapar.
- **B4 Pi sağlığı:** NetBird üzerinden Super Pi ve Telegram botunun sağlık uç noktası; düşerse kırmızı nokta, genişletince servis listesi.
- **B5 Şarj:** Monster dizüstüde şarj takılınca / çıkarılınca ve %20 altında.
- **B8 Bildirimler:** Değeri yüksek ama önce imzalı MSIX gerekiyor. A6 ile birlikte düşünülmeli.

### C · Medya
- **C1 Ses çıkışı seçici:** belgelenmemiş `IPolicyConfig`; ROG PELTA ↔ hoparlör tek tıkla.
- **C3 Mikrofon düğmesi:** B2 ile birlikte; toplantı ve Discord için.
- **C4 Tekerlekle sarma:** zaman çizgisi üzerinde ±5 sn.
- **C5** Dynamic Edge'deki “Genişletilmiş Adada Göster” (3 satır söz).
- **C6, C7:** küçük cila.

### D · Pano ve dosya
- **D1 OCR:** Görsel kartında “Metni kopyala”. Türkçe tanıma için Türkçe OCR dil paketi gerekebilir; Kiyan çalışırken `OcrEngine.AvailableRecognizerLanguages` ile kontrol edilir.
- **D2 Dosya Tepsisi:** adaya bırakılan dosya kopyalanmadan tutulur, oradan başka uygulamaya sürüklenir. Bugün yalnız klasöre kopyalanıyor.
- **D3 LocalSend:** tepsideki dosyayı yerel ağdaki telefona gönderir (AirDrop alanı benzeri).
- **D4 QR:** bağlantıyı telefona aktarmanın en kısa yolu; çevrimdışı üretilir.

### F · Oyun ve yayın (bilgisayardaki uygulamalara göre)
- **F1 Discord:** ses kanalındayken kompakt kapsülde konuşan kişinin avatarı, mikrofon / kulaklık sessiz simgesi, kanal süresi; genişletince sessize al / ayrıl. Discord RPC bir geliştirici uygulaması ve yetkilendirme istiyor, eski belgeler bunun sınırlı olduğunu söylüyor. **Önce küçük bir deneme gerekir.**
- **F2 OBS:** kayıt / yayın sırasında kırmızı nokta ve süre; adadan başlat / durdur. obs-websocket yerel, parola korumalı.
- **F3 Steam / EA:** `steamapps\appmanifest_*.acf` içindeki indirilen / toplam baytlardan gerçek ilerleme yüzdesi. FC26 güncellemesini adadan izlemek için.
- Tam ekran oyunda Kiyan zaten gizleniyor; bu etkinlikler oyundan çıkınca görünür.

### G · Windows entegrasyonları
- **G1 Odak:** `FocusSessionManager` ile odak oturumu, `SHQueryUserNotificationState` ile genel “rahatsız etme” durumu; kapsülde küçük ay simgesi.
- **G2 Ekran görüntüsü:** Win+Shift+S sonrası panodaki görsel ya da Ekran görüntüleri klasörü izlenir. Kapsülde küçük önizleme; tıklayınca kopyala / OCR / kaydet / LocalSend. macOS'taki ekran görüntüsü önizlemesine benzer. D1 ile birlikte yapılır.
- **G3 Klavye düzeni:** Türkçe-Q ↔ İngilizce geçişinde ve Caps Lock / Num Lock'ta kısa bildirim. Ses göstergesindeki bildirim altyapısı hazır.
- **G4 USB:** takılınca cihaz adı ve boyutu, “Güvenli çıkar” düğmesi. Hafızadaki USB bellek CD bölümü sorununda hangi bölümün göründüğünü de gösterir.
- **G8 Monitör parlaklığı:** MSI monitörde DDC/CI ile; parlaklık göstergesi harici monitörde de çalışır.

### H · Senin ekosistemin
- **H3 Kullanım limiti:** Claude / Codex limitlerini kapsülde göstermek. Görev çubuğundaki Kullanım Monitörü (`kutsaltotem/codex-usage-monitor`) zaten bu veriyi topluyor; Kiyan onun önbelleğini okuyabilir.
- **H4 sleepytoken özeti:** sabah ilk açılışta Mac mini'deki gece raporunun özeti (“1 görev · yama hazır · derleme ✓/✗”) bir etkinlik olarak gösterilir.

## 4. Önerilen yol haritası

**1. dalga · zemin (önce bunlar):**
- A1 Actions derleme ve öz test
- A2 hata günlüğü
- A3 rozet tutarlılığı
- A4 cila
- J2 ayar yedeği

**2. dalga · hızlı ve görünür kazançlar:**
- D1 OCR ve G2 ekran görüntüsü etkinliği
- B2 mikrofon / kamera göstergesi ve C3 mikrofon düğmesi
- G3 klavye düzeni
- C4 tekerlekle sarma
- B5 şarj
- E1 çalarken bileşenler

**3. dalga · etkinlik altyapısı (B1) ve onun üstüne:**
- B3 ağ / gecikme
- B4 Pi sağlığı
- F2 OBS
- F3 Steam / EA
- H3 kullanım limiti
- H4 sleepytoken özeti

**4. dalga · daha büyük işler:**
- D2 Dosya Tepsisi → D3 LocalSend
- C1 ses çıkışı seçici, C2 karıştırıcı
- G4 USB
- F1 Discord (önce deneme)

**Bekletilenler:**
- B8 bildirimler: MSIX ve imza gerekiyor
- B7 sıcaklık: yönetici izni gerekiyor
- E3 / E4 hava durumu ve takvim: ağ ve hesap gerekiyor
- G7 sanal masaüstü: build desteklenmiyor
- A5 paket boyutu

## 5. sleepytoken ile çalışma

Mac mini'de Windows derlemesi olmadığından gece çıktıları derlenmeden geliyor. A1'den sonra önerilen akış:

1. sleepytoken bir dal açar.
2. Dal GitHub'a gönderilir; Actions Windows'ta derleyip öz testi çalıştırır.
3. Yeşil olanlar sabah birlikte denenir.

Gece için uygun, küçük ve kendi içinde tamamlanan işler: A4, C4, C6, C7, D4, D5, G3, J2. Etkinlik altyapısı (B1) gibi tasarım isteyen işler gündüz yapılmalı.

## Kaynaklar

- [Apple – Live Activities (HIG)](https://developer.apple.com/design/human-interface-guidelines/live-activities) · [Displaying live data with Live Activities](https://developer.apple.com/documentation/activitykit/displaying-live-data-with-live-activities)
- [Microsoft – Notification listener](https://learn.microsoft.com/en-us/windows/apps/develop/notifications/app-notifications/notification-listener) · [UserNotificationListener](https://learn.microsoft.com/en-us/uwp/api/Windows.UI.Notifications.Management.UserNotificationListener)
- [Microsoft – Focus session](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/applifecycle/focus-session) · [FocusSessionManager](https://learn.microsoft.com/en-us/uwp/api/windows.ui.shell.focussessionmanager)
- [Discord RPC](https://docs.discord.com/developers/topics/rpc) · [easy-presence IPC notları](https://github.com/foxt/easy-presence/blob/master/ipc.md)
- [obs-websocket-dotnet](https://github.com/BarRaider/obs-websocket-dotnet) · [NuGet 5.7.0](https://www.nuget.org/packages/obs-websocket-dotnet)
- [Slions.VirtualDesktop](https://packages.nuget.org/packages/Slions.VirtualDesktop) · [Grabacr07/VirtualDesktop](https://github.com/Grabacr07/VirtualDesktop)
- [Mac Observer – NotchBook vs Alcove (2026)](https://www.macobserver.com/tips/round-ups/notchbook-vs-alcove-what-macbook-notch-app-is-actually-worth-using-in-2026/) · [Digital Trends – NotchNook](https://digitaltrends.com/computing/macbook-notch-redeemed) · [Setapp – NotchNook](https://setapp.com/apps/notchnook)
- [AlternativeTo – The Boring Notch](https://alternativeto.net/software/the-boring-notch/?p=4) · [Atoll README](https://raw.githubusercontent.com/Ebullioscopic/Atoll/main/ReadMe.md)
- [trendshift – Windows Dynamic Island](https://trendshift.io/repositories/359583) · [DynamicWin](https://github.com/FlorianButz/DynamicWin) · [Windows Central](https://www.windowscentral.com/software-apps/want-your-pc-to-be-a-bit-more-like-a-mac-the-dynamic-island-for-windows-just-got-a-big-update)
