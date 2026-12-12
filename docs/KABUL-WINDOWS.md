# Windows kabul senaryoları: tema, açılıp kapanma, parça geçişi

Bu liste Windows 11 üzerinde **elle** yürütülmek içindir. `docs/onizleme/kapsul.html` yalnızca temsili bir tasarım önizlemesidir. Önizlemede görülen bir şey Windows'ta doğrulanmış sayılmaz. Her satırda beklenen sonucun kod kaynağı verildi; sonuç sütununu Windows'ta deneyen kişi doldurur.

Hazırlık: `paket\Kiyan.exe --demo` (sentetik medya, gerçek oturuma komut göndermez). Kenar: Üst, biçim: Yüzen Kapsül, yüzey: Siyah / Düz, vurgu: Nane. Windows "Animasyon efektleri" açık.

## A. Tema × durum matrisi

| # | Tema | Durum | Beklenen | Kaynak | Sonuç |
|---|------|-------|----------|--------|-------|
| A1 | Koyu | Kapalı, çalıyor | 224×34 kapsül, yarıçap 17. Solda 22 px kapak halkası (vurgu çerçeveli), başlık 12 pt yarı kalın, sağda `-m:ss` kalan süre ve 4 çubuklu mavi→nane ekolayzer | `DockLayout.cs`, `CapsuleWindow.xaml` `WideHeader` | |
| A2 | Koyu | Açık | 340×228, yarıçap 26. Sekme satırı, 44 px yuvarlak kapak (2 px vurgu halkası), başlık 13.5 pt, sanatçı soluk renkte, zaman çizgisi ve oynat düğmesi | `DockLayout.cs`, `MediaPane` | |
| A3 | Açık | Kapalı, çalıyor | Zemin `#F4F4F6`, metin koyu. **Ekolayzer çubukları açıkça görünür** (mavi `#0A5CC8` → koyu nane vurgu); eski açık nane ucu zeminde kaybolmamalı | `OverlayPalette.cs` `EqLow/EqHigh` | |
| A4 | Açık | Açık | Zaman çizgisinin oynatılmış kısmı `#0A5CC8`, kalan kısım `#B8BBC4`. Panel ekolayzeri (`PeakMeter`) A3 ile aynı renklerde | `OverlayPalette.cs`, `EqMeter` stili | |
| A5 | Sistem (Windows açık mod) | Kapalı/Açık | A3/A4 ile aynı. Windows'ta koyu moda geçince uygulamayı yeniden başlatmadan A1/A2'ye döner | `ApplyPalette`, `WindowsColorsChanged` | |
| A6 | Yüksek kontrast (Windows: Çöl / Gece gökyüzü) | Kapalı/Açık | Hiçbir sabit mavi/nane kalmaz: ekolayzer, zaman çizgisi ve vurgu sistem vurgu rengi (Highlight); kalan iz GrayText; düğmelerde çerçeve | `OverlayPalette.Create(highContrast: true)` | |
| A7 | Koyu, yüzey Grafit/Cam/Sakura | Kapalı | Ekolayzer koyu temadaki mavi→nane olarak kalır (değişmemeli) | `SelfTest`: "Koyu temada ekolayzer gradyanı değişmez" | |

## B. Açılıp kapanma

| # | Adım | Beklenen | Kaynak | Sonuç |
|---|------|----------|--------|-------|
| B1 | Kapsüle tıkla | Genişlik ve yükseklik ~230 ms'de hafif yaylı (BackEase .16) açılır; panel 180 ms'de belirir, sıçrama yok | `CapsuleWindow.xaml.cs` (açılış) | |
| B2 | Sekme satırının boş yerine tıkla | ~230 ms'de hızlanarak kapanır; panel 95 ms'de kaybolur, kapanış bitince gizlenir. Yarı açık çentik kalmaz | aynı, `SyncWindowSize` | |
| B3 | Ayarlar › Kademeli açılma açık, tekrar aç | 360 ms, panel 150 ms gecikmeyle belirir | `stagger` | |
| B4 | Windows "Animasyon efektleri" kapalı, aç/kapat | Boyut ve panel anında değişir, ara kare yok | `animationsEnabled()` | |
| B5 | Açık temada aç/kapat | Kenar çizgisi (`#C9CBD2`) köşelerde kesintisiz; kapalı durumda başlık metni kırpılmadan üç noktayla biter | `Outline` | |

## C. Müzik geçişi

| # | Adım | Beklenen | Kaynak | Sonuç |
|---|------|----------|--------|-------|
| C1 | Çalarken sonraki parçaya geç (panel açık) | Kapak, başlık ve ortam arka planı anında değişir, ~200 ms'de 0'dan belirir (ortam .16'ya kadar). Boşluk ya da eski parça karesi görünmez | `FadeInTrackVisuals` | |
| C2 | C1'i panel kapalıyken yap | Kapsüldeki 22 px kapak ve başlık aynı şekilde belirir | `HeaderArt`, `HeaderText` | |
| C3 | Sonraki'ye hızla 4–5 kez bas | Her basışta geçiş baştan başlar; son basıştan en geç ~200 ms sonra tam görünür, yarı saydam takılı kalmaz | `HandoffBehavior.SnapshotAndReplace`, `FillBehavior.Stop` | |
| C4 | Kapağı geç gelen bir oynatıcı (ör. tarayıcı) | Önce başlık belirir; kapak 200 ms–3 sn içinde gelirse yalnız kapak ikinci kez yumuşak belirir, başlık yanıp sönmez | `LateArtworkWindow` | |
| C5 | Aynı parçada duraklat/oynat, konum sar | Geçiş animasyonu **oynamaz** | `TrackChange.IsNewTrack` | |
| C6 | Uygulamayı ilk açış / medya oturumunu kapatıp aç | Geçiş animasyonu oynamaz | `IsNewTrack` (`shown` null) | |
| C7 | Animasyonlar kapalıyken C1 | İçerik anında değişir, opaklık animasyonu yok | `FadeInTrackVisuals` (`motion` false) | |
| C8 | Vurgu: Albüm kapağı, açık temada farklı renkli kapaklar arasında geç | Vurgu ve ekolayzer üst ucu kapağa göre değişir ama zeminde okunur kalır (≥3:1); renksiz kapakta Nane'ye döner | `ArtworkAccent`, `AdjustForSurface` | |

## Yerel (Windows dışı) kontroller

- `docs/onizleme/kapsul.html` tarayıcıda açılabilir; dört durumu (koyu/açık × kapalı/açık) yan yana gösterir, "Sonraki parça", "Kapak geç gelsin" ve "Azaltılmış hareket" ile C1, C3, C4, C7 davranışını temsili olarak canlandırır. Altındaki tablo uygulamadaki WCAG formülüyle renk oranlarını hesaplar. "Açık (eski)" satırı, düzeltilen sabit renk durumunu karşılaştırma için bilerek eşiğin altında gösterir.
- `--self-test` içinde ekolayzer renkleri için üç kontrol vardır (koyu temada değişmez, açık temada tüm vurgularda ≥3:1, yüksek kontrastta sistem rengi). Bu test yalnız Windows'ta çalışır.

### Dar ekrana geçiş ve klavyeyle gezinme

1. Test kopyasında üst kenar ve geniş ada açıkken Kiyan metin ölçeğini %125, Windows ölçeğini %150 yap. Çalışma alanı en az 1350 fiziksel piksel genişlikteyken panel geniş görünür.
2. Panel açıkken 1280 piksel genişliğinde aynı ölçekli bir ekrana geç. Kart düzenine geçildiğini ve iki uçtaki kontrollerin erişilebilir kaldığını doğrula. İlk ekrana dönünce geniş düzen geri gelmeli. Geniş ada tercihini elle kapatınca iki ekranda da kart kalmalı.
3. Sekme çubuğunu gizle, Zaman sekmesini kapat. Klavye modunu başlat. Medya içinden Ctrl+Tab ile Pano'ya, Ctrl+Shift+Tab ile Medya'ya dön. Tab ile odak göstergesini, Ekran Okuyucusu ile hedefin adını kontrol et. Esc ile önceki pencereye dön.
4. Bir oynatıcıda müzik başlat. Parça değişimi sırasında oynatıcıyı kapatıp yeniden aç. Başlık, kapak ve komutların yeni oturuma ait olduğunu doğrula. Tam ekranda gizleme açıkken FC27'ye geç ve geri dön. Kapsül oyunun üzerine çıkmamalı, dönüşte klavye odağını almamalı.

### Görev çubuğu ve monitör değişimi

Test kopyasında özel görev çubuğunu aç, tüm ekranları seç. İkinci ekranı bağla, çıkar ve yeniden bağla. Her bağlı ekranda tek çubuk görünmeli. İkinci ekranda bir önizleme beklerken bağlantıyı kes ve masaüstünde sahipsiz önizleme kalmadığını kontrol et. Yalnız ana ekranı seçip Windows'ta ana ekranı değiştir. Ayarlar penceresini açmadan çubuğun yeni ana ekrana geçmesini bekle. Özelliği kapatıp tekrar ekran bağlandığında çubuk belirmediğini doğrula.

### Masaüstü saatinin ekranı çıkarıldığında

İkinci ekranı ana ekranın soluna yerleştir ve saati oraya sürükle. Saati kilitle. Ekranı çıkarınca saatin ana ekranda erişilebilir olduğunu kontrol et. Saati taşımadan ekranı tekrar bağla. Saat eski konumuna dönmeli. Farklı DPI oranlarıyla ve ekran çıkarılmışken uygulamayı yeniden açarak tekrarla.

### Uygulama bazında sessize alma

İki farklı uygulamada ses çalarken Kiyan test kopyasında ses karıştırıcısını aç. Birinci uygulamanın düzeyini not et. **Sessize al** ile yalnız bu uygulama susmalı, diğer uygulama ve ana ses aynı kalmalı. **Sesi aç** ile eski seviye korunmalı. Menüyü yeniden açıp durumu kontrol et. Uygulama kapandıktan sonra açık menüdeki düğmeyi dene. Olmayan oturumda başarı gösterilmemeli.

### Oynatıcı komutları ve zaman çizgisi

1. Karıştırmayı ve tekrarı Windows üzerinden destekleyen bir oynatıcıda önce oynatıcının mevcut durumunu not et. Kiyan'da **⋯** menüsünü ve oynat düğmesinin sağ tık menüsünü aç. İşaretler aynı olmalı. Menü açmak oynatmayı etkilememeli.
2. Karışık çalmayı açıp kapat. Parça, liste ve kapalı tekrar seçeneklerini dene. Her adımda oynatıcıdaki gerçek durumu ve menü yeniden açıldığında işareti doğrula. İlk duruma dön. Komutları sunmayan bir kaynakta seçenekler görünmemeli.
3. Bir podcast'i 0,5× ve 2× hızda oynat. Konumun okumalar arasında geriye sıçramadığını kontrol et. Çizgide bekleyerek hedef zamanı gör, mevcut konum değişmemeli. Süre düğmesinde Enter ile toplam ve kalan süreyi değiştir.

### Klavyeyle sarma ve ses

Klavye modunda Tab ile parça zaman çizgisine gel. Page Up ile 10 saniye ileri, Page Down ile 10 saniye geri sar. Tuşu iki saniye basılı tuttuğunda önizleme oynatıcı yenilemesiyle eski konuma dönmemeli. Bırakınca oynatıcı seçilen süreye gitmeli. Ses kaydırıcısında yön tuşları birer, Page Up ve Page Down beşer puan değiştirmeli. Ses seviyesini önceki değerine getir.

### Steam indirmesi

Steam izlemeyi test kopyasında aç. Bir indirmeyi duraklatıp en az iki izleme aralığı (8 saniye) bekle. Etkinlik kaybolmalı ve bitiş bildirimi çıkmamalı. İndirmeyi sürdür, diske yazma bitip Steam kurulu durumunu onayladığında tek bitiş bildirimi bekle. Gerçek Steam dosyalarını elle değiştirme.

### Oynatma hızı

Windows medya oturumunda hız değişimini destekleyen bir oynatıcıyla video aç. Oynat düğmesine sağ tıkla veya geniş kartta ⋯ menüsüne git. Oynatma hızı içinden 1,5× seç, 10 saniyede yaklaşık 15 saniye ilerlediğini ve menüde oynatıcının onayladığı değeri kontrol et. Duraklatınca zaman çizgisi durmalı. 1× seçerek geri dön. Hız denetimi sunmayan oturumda alt menü görünmemeli.

### Gizli kapsülde zaman

Pomodoro başlat, odağın bitmesine bir dakika kala kapsülü gizle veya FC27'yi tam ekrana al. Kapsül ve bildirim oyunun önüne gelmemeli. Zamanlayıcı sesi açıksa odak bittiğinde bir kez duyulmalı. İki dakika sonra dönünce mola yaklaşık dört dakika kalmış olmalı. Ses kapalıyken aynı geçiş sessiz olmalı.

### Kamera aynası

Yalnız kamerayı kullanmak istediğinde, test kopyasında tepsiden Kamera aynası'nı aç ve “Kamera açılıyor…” sırasında kapat. Kapanıştan sonra görüntü belirmemeli ve başka uygulama kullanmıyorsa kamera ışığı sönmeli. Yeniden aç, görüntü geldikten sonra aynayı kapat. Kamera izni yokken veya aygıt çıkarıldığında hata gösterilmeli ve kapanış takılmamalı. Gerçek kamera görüntüsünü test çıktısına ekleme.

### Yardımcı pencere konumu

İkinci ekranı ana ekranın soluna taşı ve ölçeğini %150 yap. Kapsülü alt kenarın sağ ucuna, sonra sol ve sağ kenarlara al. Ayna alt kenarda kapsülün üstünde, yan kenarlarda iç tarafta kalmalı. Kiyan görev çubuğunda ilk ve son uygulama önizlemeleri başlık ve görüntüyle aynı ekranın çalışma alanına sığmalı. Ekranı ayırınca ayna birincil ekranda erişilebilir kalmalı.

### Görev çubuğunda pencere seçimi

Aynı uygulamadan üç pencere aç. Kiyan görev çubuğunda simgeye sağ tıklayıp başlığına göre ikinci pencereyi seç. Küçültülmüşse geri gelmeli. Bir pencereyi kapatıp menüyü yeniden aç, eski başlık kaybolmalı. Sol tıkla döngüsel geçiş sürmeli. Tüm ekranlar seçiliyken her çubuk yalnız kendi ekranının pencerelerini listelemeli.

### Dosya bırakma hedefi

Test kopyasında Dosya Tepsisi yerine klasöre kopyalamayı seç. Boş bir geçici klasörü hedef göster. Klasörün adını değiştirip benzersiz adlı bir deneme dosyasını kapsüle bırak. Kopyalanamadığı görünmeli. Belgeler'de veya çalışma klasöründe yeni dosya oluşmamalı. Klasörün adını geri alıp dosyayı iki kere bırak, ilk dosya korunmalı ve ikincisi “(2)” almalı. Önceki tercihi geri yükle.

### Müzik Radarı

Ses çıkışı sessizken Müzik Radarı'nı başlat. “Çalan ses algılanmadı” mesajı gelmeli. Kayıt sırasında yeniden tıklayıp iptal et ve hemen yeni bir deneme başlat. Örnek kaydı tamamlamak AudD'ye sistem sesi gönderir. Bu adım için yalnız paylaşmak istediğin bir müzik örneğini kullan. 24 bit ve 32 bit çıkış seçenekleri varsa aynı parçayı her iki biçimde kontrol et. Kulaklık çıkarıldığında uygulama kapanmamalı.

### Tam ekranda geçici pencereler

Tam ekranda gizleme açıkken bir Kiyan menüsü açık halde FC27'ye geç. Kapsül ve menü kaybolmalı. Oyun sırasında gelen parlaklık veya ses bildirimi dönüşte yeniden gösterilmemeli. Ayna açıksa aynı geçişte kapanmalı. Kamera oyun sonrasında kendiliğinden yeniden başlamamalı. Kapsüle dönüp menüyü tekrar açarak dışarı tıklayınca kapandığını kontrol et.

### Hızlı Başlat klavye erişimi

Klavye modunda Hızlı Başlat sekmesine geç. Birinci yuvaya bir deneme klasörü yerleştir, Ctrl+1'e basılı tut. Klasör bir kez açılmalı. Sayısal tuş takımı da Num Lock açıkken çalışmalı. Ctrl+0 onuncu yuvayı seçer. Boş veya gizli yuva, başka sekme ve AltGr ile işlem yapılmamalı.

### Harici monitör parlaklığı

İki DDC/CI ekranının başlangıç değerlerini not et. Ekranlar sayfası açıkken birini çıkar. Eski satırdan parlaklık değiştirmeyi dene. Bağlı kalan ekranın değeri değişmemeli. Sayfayı veya tepsi menüsünü yeniden aç. İki ekranı bağlayıp doğru monitörü seçerek küçük bir değişiklik yap ve ilk değeri geri yükle.

### Mikrofon bildirimi

Aktif görüşme yokken, Windows'un varsayılan iletişim mikrofonunu önce sessize al. Yerel ses testi uygulamasını aç. Kiyan'ın mikrofon kullanımı bildirimine tıkla. Windows'ta mikrofon sessizde kalmalı. Uygulamayı kapatıp simgenin kaybolmasını bekle. Başlangıçta mikrofon açıkken tekrar dene. Aynı bildirim bu kez mikrofonu sessize almalı. Testten sonra önceki durumu geri yükle.

### Yarım indirmeler

Bir indirmeyi duraklatıp Kiyan test kopyasını aç. Devam ettirince ilk dosya boyutu değişikliğinden sonra etkinlik görünmeli. Boyut iki dakika değişmezse etkinlik bitiş bildirimi olmadan kaybolmalı. Tekrar devam ettirince geri gelmeli, gerçek dosya adına geçildiğinde tek tamamlanma bildirimi beklenir.
