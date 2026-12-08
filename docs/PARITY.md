# Dynamic Edge ile karşılaştırma

Referans: bu bilgisayarda kurulu Dynamic Edge 3.0.24.0 (Store `9PF1587KSN2K`). Liste, 8 Aralık 2026'da referansın Ayarlar penceresindeki 11 sayfanın UI Automation dökümünden ve ada sekmelerinin ekran görüntülerinden çıkarıldı; referansın hiçbir ayarı değiştirilmedi. Kiyan özgün koddur; Dynamic Edge'in adı, logosu, kodu ve görselleri kullanılmaz ([GOAL.md](GOAL.md)).

Doğrulama: **ÖT** = `--self-test` (ekran dışı, sentetik), **C** = canlı ekranda denendi, **—** = canlı denenmedi. “Tarama N”: gerçek Windows medya oturumuyla çalışan paketin 27 ayar setiyle başlatılıp ekrandan yakalandığı canlı tarama (8 Aralık 2026).

## Ada ve medya

| Dynamic Edge | Kiyan | Doğrulama |
|---|---|---|
| OLED siyah ada, ‹ simge sekmeleri ›, yuvarlak kapak, şimşek, kaynak rozeti, EQ, mavi zaman çizgisi, kalan süre, yuvarlak düğmeler, nane oynat | Aynı düzen, 340×228 DIP panel | ÖT, C |
| Kapağa tıkla → oynatıcı; rozete tıkla → oturum değiştir | Var | ÖT, C (Medya Oynatıcı oturumu ve rozeti okundu; kapağa tıklayınca oynatıcı öne geldi). Rozet: iki gerçek oturum (Medya Oynatıcı + ikinci SMTC kaynağı) arasında her tıklamada geçti |
| Tıkla sabitle (iğne) | Var | ÖT, C (tarama 15) |
| Ses düğmesi açılır kaydırıcı, tekerlekle ses | Var | ÖT, C (tarama 14) |
| Zamanlayıcı/Kronometre, 1–25 dk, yuvarlak başlat/sıfırla | Var (+ tur listesi) | ÖT, C (tarama 11, varsayılan Zamanlayıcı 5:00) |
| Pano rafı: filtre çipleri, kartlar, arama, sabitleme, sil | Var | ÖT, C (tarama 12) |
| Hızlı Başlat yuvaları + medya satırında uygulama simgeleri | Var (3 yuva) | ÖT, C (tarama 13) |

## Ayarlar sayfaları

| Sayfa · ayar | Kiyan | Doğrulama |
|---|---|---|
| **Konum** · Ekran kenarı (üst / sol / sağ) | Üst, alt, sol, sağ | ÖT, C |
| · Boştaki stil (ince çizgi / kapsül / çentik) | Var | ÖT, C |
| · Sanal ada arkadaşı (4 tür) | Kedi, köpek, robot, tavşan | ÖT, C |
| · Yan dikey merkez % | Var | ÖT, C (tarama 20) |
| · İnce çizgi kalınlığı 2–8 px | Var | ÖT, C (tarama 17, 20) |
| · Görünürlük kısayolu | Değiştirilebilir (varsayılan Alt+H), tuş yakalama kutusu | ÖT, C (gerçek Alt+H ile gizle/göster) |
| · Tam ekranda otomatik gizle | Anahtar | ÖT, C (tam ekran pencere açıkken gizlendi, kapanınca döndü) |
| · Sihirli sallama | 3 hassasiyet | ÖT, C (gerçek fare hareketiyle gizlendi ve geri geldi) |
| **Ekranlar** · İmleci takip et | Var | C (ikinci monitöre geçip döndü) |
| · Algılanan ekranlar | Var | C |
| **Etkileşim** · Kademeli çentik hareketi | Yaylı açılma + gecikmeli içerik | C (236 → 346 → 340 px taşma) |
| · Sekme gezinme stili (simge / nokta / kapalı) | + metin | ÖT, C (tarama 06–08) |
| · Bluetooth kulaklık bildirimi, pil halkası, Önizle | Var | ÖT, C (pil okuma gerçek Bluetooth cihazlarda: Niji Eclipse K1 %100, ROG KERIS %83, Windows ile aynı). Varsayılan çıkış değişince bildirim canlı göründü (“Ses çıkışı · Kulaklıklar (ROG PELTA)”, 2.4 GHz). Bluetooth kulaklık bağlanma anı bağlı kulaklık olmadığı için denenmedi |
| · Boştayken tamamen gizle | Var | C (`--demo-empty`: uzakta görünmez, yaklaşınca belirir) |
| · Tıkla / üzerine gelince genişlet | Var | ÖT, C (kenarda bekleyince 236 → 340 px) |
| · Çift tıklamayla ince çizgi | Var | ÖT, C (gerçek çift tıklama: 236×46 → 148×24, tercih kaydedildi) |
| · Boştayken ince çizgiye daral | Var | ÖT, C (tarama 25) |
| · Adayı açık sabitle / otomatik geri çekil | Var | ÖT, C (imleç ayrılınca 340 → 236 px; sabitle: tarama 15) |
| · Sessiz akış (art arda açılır pencereleri sustur) | Parça bildirimi 8 sn susturma | ÖT, C (ilk parça adayı 340 px açıp geri çekti; 8 sn içindeki ikinci kaynak açmadı) |
| · Windows ses ve parlaklık göstergelerini değiştir | Kiyan göstergesi var | C (ses tuşu, WMI parlaklık) |
| · … ve Windows penceresini gizle | Ses tuşlarını düşük düzey klavye kancasıyla yakalayıp sesi Kiyan değiştirir; Windows penceresi açılmaz (eski sürümlerde ayrıca `NativeHWNDHost` gizlenir) | ÖT, C (gerçek tuş olayı Windows'a ulaşmadı) |
| · Zamanlayıcı sesi, Windows başlangıcı | Var | ÖT, C (1 dk sonunda sistem sesinde bildirim sesi; anahtar Run girdisini yazdı/sildi) |
| · Üzerine gelme / çıkış gecikmesi | 3 profil | ÖT, C (açılma/kapanma, animasyon dahil: Hızlı 262/558, Dengeli 361/667, Yavaş 599/900 ms) |
| · Kenar algılama alanı (px) | 2–16 px | ÖT, C (kenardan 10 px içeride: 2 px açmadı, 16 px açtı) |
| **Görünüm** · Tema (koyu / açık / sistem) | Var | ÖT, C (tarama 03) |
| · Yüzey (Siyah, Cam, Akrilik, Rosé, Lavanta, Şeftali, Sakura, Şeker cam) | Siyah, Grafit, Cam, Rosé, Lavanta, Şeftali, Sakura | ÖT, C (tarama 02) |
| · Ada rengi, vurgu parıltı rengi | Yüzey + 5 vurgu + Windows vurgusu | ÖT, C (tarama 02) |
| **Ada sekmeleri** · Albüm kapağı ortam arka planı | Var | ÖT, C (tarama 16) |
| · İlerleme stili (klasik / dalgalı / EQ) | Var | ÖT, C (tarama 04–05) |
| · Müzik Radarı (müzik tanıma) | Panelde radar düğmesi; 7 sn sistem sesi örneği → AudD (anahtarsız sınırlı deneme, isteğe bağlı şifreli anahtar) | ÖT, C (örnek çalındı → sistem sesinden kaydedildi → anahtarsız tanındı: Tears For Fears — Everybody Wants To Rule The World) |
| · Senkron şarkı sözleri (küçük / genişletilmiş ada) | LRCLIB, varsayılan kapalı | ÖT, C (gerçek LRCLIB: 29 senkron satır) |
| · Zamanlayıcı / Pano / Hızlı Başlat sekmesi aç-kapat | Var | ÖT, C (kapalı sekmeler görünmedi, › kapalıları atladı) |
| **Widget** · Boştaki saat (klasik / kalın / nokta) | Var | ÖT, C (tarama 22–24) |
| · 12/24 saat, müzik çalarken saat | Var | ÖT, C (tarama 23, 26) |
| · Masaüstü saati: 4 stil, renk, arka plan, ölçek, saniye, tarih, kilit | Var | ÖT, C |
| · Bırakma alanı hedef klasörü | Var | ÖT, C (gerçek OLE sürükle-bırak: “Bırak · hedef”, “1 dosya kaydedildi”, dosya kopyalandı) |
| · Hızlı uygulama ve klasör yuvaları, yuva ekle | 1–8 yuva | ÖT, C (tarama 13: 6 yuva) |
| **Pano** · Otomatik kayıt (şifreli) | Var | ÖT, C (iki kopya şifreli dosyaya kaydedildi, dosyada düz metin yok) |
| · Otomatik temizleme süresi | Kapalı / 1 / 7 / 30 gün | ÖT, C (gerçek rafta 10 gün önceki kayıt 7 günde silindi, 2 gün önceki kaldı) |
| · En fazla kayıt | 10 / 20 / 50 | ÖT, C (12 gerçek kopyadan sonra 10 kayıt) |
| · Gizlilik istisnaları | Uygulama adları | ÖT, C (istisnadaki süreçten kopyalanan metin kaydedilmedi) |
| · Geçmişi temizle | Var | ÖT, C (Ayarlar düğmesi şifreli raf dosyasını sildi) |
| **Görev çubuğu** · Çentik / ada, alt / sol / sağ, %85–130 | Var | ÖT, C |
| · Çalışma alanını ayır | Var | C (1392 → 1320 px, kapanınca geri) |
| · Her ekranda, tam ekranda gizle | Var | C (iki monitörde iki çubuk) |
| · Canlı pencere önizlemesi, simge büyütme | Var | C |
| · Medya kontrolleri | Var | C |
| **Metin** · %85–130 ölçek, canlı önizleme, sıfırla | Var | ÖT, C (tarama 09: %130) |
| **Dil** | Türkçe / English (yeniden başlatınca) | ÖT, C (tarama 10: English kapsül) |
| **Hakkında** · Tanıtımı tekrarla | “merhaba” karşılama ekranı | ÖT, C (ilk açılışta göründü, “Kullanmaya Başla” kaydedildi) |

## Uygulama kabuğu (2.1)

| Dynamic Edge | Kiyan | Doğrulama |
|---|---|---|
| Sistem tepsisi simgesi; sol tık Ayarlar, sağ tık menüsü (Ayarlar, gizle/göster, adayı açık kilitle, oynat/duraklat, sonraki/önceki, ekran seçimi, tanıtım turu, çıkış) | Var; koyu, yuvarlatılmış menü, ayrıca başlangıçta çalıştır ve kur | Derlendi, simge kuruldu; menü ekran kilitliyken canlı denenemedi |
| Kendi uygulama simgesi | Özgün Kiyan simgesi (exe, pencereler, tepsi, kısayollar) | C (exe ve kısayollar simgeyle oluştu) |
| Mağazadan kurulan masaüstü uygulaması | Kullanıcı kurulumu: `%LOCALAPPDATA%\Programs\Kiyan`, Başlat menüsü ve masaüstü kısayolu, Ayarlar › Uygulamalar kaldırma girdisi | C (`--install` kurdu, kurulu kopya açıldı, kayıt girdisi okundu) |
| Tek kopya; ikinci açılışta ayarları öne getirme | Var | C (ikinci açılış kapandı, “Kiyan Ayarları” açıldı) |
| Kapalı kapsülde parça süresi | Kalan süre `-m:ss`, saniyelik akış; kapatılabilir | ÖT |
| Boştaki kapsül bileşeni | Saat / Pil / İşlemci / Yok | ÖT (işlemci, pil) |
| Açık panel yerleşimi (kart: yan kenar) | Satır aralıkları ve panel yüksekliği açıldı (206 → 228 DIP) | ÖT görüntüsü |
| Üst/alt kenarda geniş medya adası: ‹ simgeler · “Medya” › başlığı; kapak, şimşek+başlık, EQ, kaynak rozeti, hızlı uygulamalar, önceki/oynat/sonraki, kırmızı durdur, ses, sabitle, ayarlar tek satırda; zaman çizgisi altta | Var, 720×138 DIP; Ayarlar › Ada Sekmeleri › Geniş Medya Adası ile kapatılabilir. Diğer sekmeler kart boyutuna geçer | ÖT, C (8 Aralık 2026, iki ada yan yana: aynı sıra ve oranlar) |
| İnce kapalı kapsül: şimşek, kapak, başlık, süre, EQ | 224×34 DIP (eskiden 236×46), çalarken şimşek | C (referans ~213×25 ile yan yana) |
| Oturum varken önceki/sonraki ve kaynak rozeti soluk değil | Var | C |
| Tepsi simgesi taşma alanında (Windows varsayılanı) | Aynı; ikisi de `NotifyIconSettings` içinde kayıtlı, sabitlenmemiş | C (kayıt okundu); sağ tık menüsü canlı açılmadı |

| Geniş adada zamanlayıcı tek satır (süre · hazır süreler · başlat/sıfırla) | Var, 600×140 DIP | ÖT, C |
| Geniş adada yatay kartlı pano rafı (tür · zaman üst bilgisi, çok satırlı içerik, tekerlekle yatay kaydırma) | Var, 780×300 DIP; boş rafta yönlendiren metin | ÖT, C (boş raf) |
| Geniş adada Hızlı Başlat tek sıra | Var, 560×150 DIP | ÖT, C |
| Yerleşim listesi: Üst, Alt (görev çubuğunun üstü), Sol, Sağ, Sol/Sağ Üst Köşe (PLUS) | Açılır liste; köşeler üst kenarda en uç yatay konumdur | ÖT görüntüsü |
| Ayarlar'da açılır listeler (kenar, boştaki stil) | Koyu açılır liste | ÖT görüntüsü |

Diğer ayarlar Kiyan'da seçim çipleriyle kalır.

## Bilinçli farklar

- **Müzik Radarı** AudD'nin anahtarsız günlük sınırlı denemesiyle çalışır; kendi AudD anahtarını eklersen sınır kalkar. Referansta Plus özelliği.
- **Windows ses göstergesini değiştirme** klavye ses tuşları içindir; kulaklık düğmesi gibi başka kaynaklardan gelen ses değişikliklerinde Windows penceresi görünebilir.
- Kiyan hesap, ödeme veya telemetri içermez. Ağa yalnız şarkı sözleri açıkken LRCLIB'ye, Müzik Radarı düğmesine basınca AudD'ye gider.
