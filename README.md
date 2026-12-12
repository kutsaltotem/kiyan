# Kiyan

Windows 11 için bağımsız medya kapsülü. Sürüm 2.1: kendi simgesi, sistem tepsisi menüsü, yönetici izni gerektirmeyen masaüstü kurulumu, kapalı kapsülde kalan süre ve boştaki pil/işlemci bileşeni.

## 2.2 yenilikleri

- **Canlı etkinlikler:** medya / zamanlayıcı varken kapsülün yanında ikinci küçük çip, yokken başlık satırı. Ağ kesintisi ve 150 ms üstü Wi-Fi gecikmesi, NVIDIA Alt+F10 anlık tekrar ve Alt+F9 kaydı, Steam indirme/güncelleme yüzdesi, tarayıcı indirmeleri, Raspberry Pi servis sağlığı (SSH, salt okunur), Mac mini'deki sleepytoken gece raporu, Rahatsız Etmeyin. Ayarlar › **Canlı Etkinlikler**. Dörtten fazla etkinlik varsa tümünü **⋯ → Canlı Etkinlikler** veya klavye modunda **Ctrl+Shift+A** ile görebilirsin.
- **Bildirimler:** mikrofon / kamera kullanımda (turuncu / yeşil nokta), klavye düzeni ve Caps Lock, şarj ve düşük pil, USB takıldı / çıkarıldı (tepside “Güvenli çıkar”), ekran görüntüsü (tıkla → rafa).
- **Pano:** görselden metin (çevrimdışı OCR, Türkçe), Dosya Tepsisi (bırakılan dosya kopyalanmadan tutulur), bağlantı için QR kodu, renk kartında RGB / HSL.
- **Ses:** mikrofonu sessize al, ses çıkışı seçici (hoparlör ↔ kulaklık), uygulama başına ses karıştırıcısı ve düzeyi koruyan **Sessize al / Sesi aç** düğmeleri, zaman çizgisinde tekerlekle ±5 sn sarma.
- **Diğer:** MSI monitör parlaklığı (DDC/CI; Ayarlar › Ekranlar ve tepsi menüsü), kamera aynası (tepsi menüsü), Pomodoro (25/5, dört turda 15 dk), açık panelde akan söz, RAM bileşeni, müzik çalarken bileşen, Müzik Radarı geçmişi, ayar yedeği, yerel hata günlüğü (`%LOCALAPPDATA%\Kiyan\logs`), GitHub Actions ile Windows derleme + öz test. Paket tek dosya: 185 MB → 75 MB.

## Kurulum

- `paket\Kiyan.exe --install` (veya tepsi menüsü / Ayarlar › Hakkında › **Kur**) Kiyan'ı `%LOCALAPPDATA%\Programs\Kiyan` klasörüne kurar; Başlat menüsü ve masaüstü kısayolu oluşturur, **Ayarlar › Uygulamalar** listesine ekler. Yönetici izni gerekmez, yalnız geçerli kullanıcıyı etkiler. Masaüstü kısayolu istemezsen `--install --no-desktop`.
- Kaldırma: Windows **Ayarlar › Uygulamalar › Kiyan › Kaldır** ya da Kiyan Ayarlar › Hakkında › **Kaldır**. Ayarların da silinip silinmeyeceği sorulur.
- Kiyan tek kopya çalışır; açıkken Başlat menüsünden yeniden açmak Ayarlar penceresini öne getirir.

## Sistem tepsisi

Bildirim alanındaki Kiyan simgesine sol tıklamak Ayarlar'ı açar. Sağ tık menüsü: Kiyan Ayarları, gizle/göster, adayı açık kilitle, oynat/duraklat, sonraki/önceki parça, ekran seçimi, Windows başlangıcında çalıştır, kur (kurulu değilse), tanıtımı tekrarla, çıkış.

## Ada

- `paket\Kiyan.exe` dosyasını aç. Kapsüle tıklayarak paneli genişlet. Açık panelde üstte **‹ simgeler ›** sekme satırı bulunur: **Medya**, **Zaman**, **Pano**, **Hızlı Başlat**. Sekme satırının boş yerine tıklamak paneli kapatır.
- **Otomatik geri çekil** açıkken (varsayılan) tıklayarak açtığın panel, imleç ayrılınca kısa bir gecikmeyle kapanır. **Sabitle** (iğne) paneli açık tutar.
- Kapalı kapsülde albüm kapağı küçük bir halka içinde, çalarken sağda parçanın bitmesine kalan süre (`-2:37`) ve canlı ekolayzer çubukları görünür. Kalan süre **Ayarlar › Ada Sekmeleri** içinden kapatılabilir.
- Medya yokken küçük kapsülde saat, pil düzeyi veya işlemci kullanımı gösterilebilir (**Ayarlar › Saat ve Widget › Boştaki Kapsül Bileşeni**).

## Medya

- Yuvarlak albüm kapağı vurgu halkasıyla gösterilir; kapağa tıklamak eşleşen oynatıcıyı öne getirir.
- Parça adının altındaki **kaynak rozeti** (ör. *Edge*, *Spotify*) oynatıcının adını gösterir. Birden fazla Windows medya oturumu varsa rozete tıklamak sonrakine geçer.
- Sağdaki ekolayzer, varsayılan ses aygıtının karışık çıkışını Windows ses seviyesi uygulanmadan önce ölçer. Panel kapalıyken örnekleme durur.
- Zaman çizgisinde geçen süre solda, kalan süre sağda (`-2:37`) görünür. Sağdaki süreye tıklayarak veya klavye modunda düğmeye gelip Enter’a basarak toplam süreyle kalan süre arasında geçiş yapabilirsin. Bu seçim uygulama kapanana kadar korunur. Oynatıcı destekliyorsa çizginin üzerinde bekleyerek hedef süreyi görebilir, sürükleyerek konum değiştirebilirsin. **Ayarlar → Ada Sekmeleri → İlerleme Çubuğu Stili** ile *Klasik Çizgi* veya oynarken hareket eden *Dalgalı* seçilebilir.
- Alt satır: solda Hızlı Başlat uygulamaları, ortada önceki / oynat-duraklat / sonraki, sağda ses ve ayarlar. Oynat düğmesine sağ tıklamak **Durdur** ve **Sonraki medya kaynağı** seçeneklerini açar. Destekleyen oynatıcılarda buradan veya geniş panelde **⋯** menüsünden **Karışık çal** ve **Tekrar** (kapalı, parça veya liste) seçilebilir.
- Ses düğmesi açılır bir ses denetimi gösterir (sessize al, kaydırıcı, yüzde). Ses düğmesi veya kaydırıcı üzerindeyken tekerlek iki puanlık adımlarla çalışır.

## Zaman, Pano, Hızlı Başlat

- **Zaman**: *Zamanlayıcı / Kronometre* anahtarı, büyük vurgu renkli sayaç, 1/5/15/25 dk hazır süreleri, yuvarlak başlat/duraklat, tur ve sıfırla düğmeleri. Kronometre 50 tura kadar milisaniyeli kayıt tutar. Liste başlığındaki **Toplam** düğmesiyle her turun kendi süresini görebilirsin. **Tur süresi** düğmesi toplam süreye döner. Geri sayım bitince Windows bildirim sesi çalar (kapatılabilir).
- **Pano**: Tümü / Metin / Bağlantı / Kod / Renk / Görsel filtre çipleri, kayıt kartları ve ekle / kopyala / sil / rafı temizle düğmeleri. Kayıtlar sürüklenebilir. Arama, seçili kategorideki notların ve kodların tüm satırlarını tarar. Dosyalarda yalnız ad aranır. Otomatik kayıt başlangıçta kapalıdır; açıkken kayıtlar Windows hesabına bağlı olarak şifrelenir. En fazla kayıt sayısı 10, 20 veya 50 olabilir. Windows pano geçmişinden hariç tutulmuş içerik atlanır.
- **Hızlı Başlat**: Üç yuvaya uygulama (`.exe`, `.lnk`) veya klasör eklenir; uygulama simgeleriyle gösterilir ve medya sekmesinin sol altında da görünür. Boş yuvadaki **+** ile ekle, dolu yuvada kalem rozetiyle veya sağ tıkla düzenle.

## Ayarlar penceresi

Dişli düğmesi Dynamic Edge tarzı ayrı bir **Ayarlar** penceresi açar (sağ tık: eski hızlı menü). Sol kenar çubuğunda arama (`Ctrl+F`) ve şu sayfalar var:

- **Konum ve Yerleşim**: üst / alt / sol / sağ kenar; *Yüzen Kapsül*, *Ekran Çentiği* veya *İnce Çizgi* boşta görünümü; yatay konum (üst/alt ayrı) ve yan kenar için dikey merkez yüzdesi; ince çizgi kalınlığı (2–8 px); Alt+H görünürlük kısayolu; sihirli sallama hassasiyeti.
- **Ekranlar**: bağlı monitörler, çözünürlük ve sınırlar; adanın duracağı ekranı seç.
- **Etkileşim ve Hareket**: yalnızca tıklayınca veya kenara gelince açma, açılma/çıkış gecikmesi, otomatik geri çekilme, çift tıklamayla genişletme, çift tıklamayla ince çizgiye geçme, **parça değişince kısa gösterme** (aynı kaynaktan art arda değişiklikler 8 sn susturulur), zamanlayıcı sesi, **Windows başlangıcında çalıştır** (isteğe bağlı, yalnız bu kullanıcı), klavye modu.
- **Görünüm ve Temalar**: Koyu / Açık / Sistem teması; *Siyah / Düz*, *Grafit*, *Cam*, *Rosé*, *Lavanta*, *Şeftali*, *Sakura* yüzeyleri; Nane, Mavi, Mor, Kehribar, Gül veya Windows vurgu rengi; albüm kapağı ortam arka planı.
- **Ada Sekmeleri**: üst simgeler, noktalar veya metin sekmeleri; klasik ya da dalgalı ilerleme çubuğu.
- **Saat ve Widget**: boşta kalın rakamlı veya nokta matris saat; müzik çalarken saati gösterme.
- **Pano Yöneticisi**, **Hızlı Başlat**, **Hakkında**.

Tercihler yalnızca `%LOCALAPPDATA%\Kiyan` altına yazılır.

## Ek özellikler

- **Ses göstergesi**: Windows ses düzeyi veya sessize alma değişince ada kısa süre kapsüle genişleyip yeni düzeyi çubukla gösterir (ince çizgi ve yan kenarda da). Kiyan'ın kendi ses denetimi bu göstergeyi tetiklemez.
- **Kulaklık / ses çıkışı bildirimi**: Varsayılan ses çıkışı değişince cihaz adı gösterilir; Bluetooth cihazlarda kulaklık simgesi, “Bağlandı” ve Windows pil bilgisi veriyorsa yüzde ile pil halkası görünür (%20 altı kırmızı).
- **Parlaklık göstergesi**: Windows'un parlaklığı okuyabildiği ekranlarda (dizüstü, bazı monitörler) parlaklık değişince ada yeni düzeyi gösterir.
- **Windows ses göstergesini Kiyan ile değiştir** (isteğe bağlı): Klavyenin ses tuşlarını Kiyan yakalar ve sesi kendisi değiştirir; Windows'un ses penceresi açılmaz, yalnızca Kiyan göstergesi görünür. Kapatınca veya Kiyan kapanınca Windows davranışı geri gelir.
- **Müzik Radarı**: Medya panelindeki radar düğmesi sistem sesinden 7 saniyelik örnek alıp AudD (audd.io) ile şarkıyı tanır. Dinleme sırasında aynı düğmeye tekrar basarak veya geniş panelde **⋯ → Müzik Radarını iptal et** ile örnek gönderilmeden durdurabilirsin. Tanıma başladıktan sonra iptal etmek gönderilmiş veriyi geri çekmez. Anahtarsız, günde birkaç tanımayla sınırlı deneme kullanılır; daha fazlası için Ayarlar → Ada Sekmeleri'nden kendi AudD API anahtarını gir (Windows hesabına bağlı şifrelenir). Ağa yalnız düğmeye bastığında bu örnek gider. Geliştirici denemesi: `Kiyan.exe --radar-live sonuc.txt ornek.mp3`.
- **Kiyan görev çubuğu** (Ayarlar → Görev Çubuğu, varsayılan kapalı): Başlat düğmesi, açık uygulamalar (aynı uygulamanın pencereleri tek simgede, tıkladıkça sırayla), etkin pencere vurgusu, üzerine gelince simge büyütme ve canlı DWM pencere önizlemesi, medya kapağı ve oynat/duraklat, saat ve tarih. Ada veya Çentik biçimi; alt/sol/sağ konum; %85–130 boyut; isteğe bağlı çalışma alanı ayırma, tüm ekranlarda gösterme ve tam ekranda gizleme. Windows görev çubuğu yerinde kalır.
- **Masaüstü saat aracı** (Ayarlar → Saat ve Widget): Sade & Minimal, Retro Flip, Nokta Matris, Editoryal Gün stilleri; sürükleyerek taşı, tekerlekle %50–250 ölçekle, sağ tıkla kilitle / stil değiştir / gizle. Pencerelerin arkasında, masaüstü katmanında durur.
- **Sanal ada arkadaşı** (Ayarlar → Konum ve Yerleşim): Kedi, köpek, robot veya tavşan; üst/alt kenardaki kapsül ya da çentiğin kenarında yürür, ara sıra uyur, tıklayınca zıplar. İnce çizgide, yan kenarda, panel açıkken ve tam ekranda gizlenir.
- **Canlı senkron şarkı sözleri** (Ayarlar → Ada Sekmeleri, varsayılan kapalı): Medya panelinde o anki söz satırı; istenirse kapalı kapsülde parça adı yerine. Açıkken sanatçı, parça adı ve süre herkese açık [LRCLIB](https://lrclib.net) hizmetine gönderilir; başka veri gönderilmez.

## Dynamic Edge karşılaştırması

Dynamic Edge 3.0.24 ayarlarının madde madde Kiyan karşılıkları ve doğrulama durumu: [docs/PARITY.md](docs/PARITY.md). Ek olarak: imleci izleyen ekran, kademeli açılma, boştayken tamamen gizlenme veya ince çizgiye daralma, kenar algılama alanı (2–16 px), sekmeleri tek tek kapatma, EQ ilerleme çubuğu, klasik boşta saat ve 12/24 saat, masaüstü saati rengi ve cam arka planı, adaya dosya sürükle-bırak (hedef klasör seçilebilir), pano araması / sabitleme / otomatik temizleme / gizlilik istisnaları, %85–130 metin ölçeği, ilk açılışta “merhaba” karşılama ekranı, değiştirilebilir görünürlük kısayolu (Ayarlar → Konum, kutuya tıklayıp yeni birleşime bas) ve 1–8 Hızlı Başlat yuvası.

## Diğer

- Seçilen ekranda ön plandaki pencere ekranı kapladığında ada gizlenir. Bazı özel tam ekran modları farklı davranabilir.
- Sekme satırında fare tekerleği veya dokunmatik yüzeyde yatay kaydırma sekmeler arasında geçer.
- Klavye için **Ayarlar → Etkileşim → Klavye ile Kullan** veya `paket\Kiyan.exe --keyboard`. **Tab** ile gezin, sekmelerde ok tuşlarını kullan, **Esc** ile odağı bırak.
- Kiyan, Windows'un yüksek kontrast renklerini ve animasyon tercihini izler.
- Bağımsız Windows önizlemesi için `dotnet publish Kiyan.csproj -c Release -r win-x64 --self-contained -p:KiyanPreview=true -o paket-aday`. Bu pakette çift tıklama demoyu başlatır. Yalnızca `--demo`, `--demo-empty` ve `--self-test <klasör>` seçenekleri kabul edilir. Kurulum ve kurulu kopyayı değiştirme komutları kapalıdır.
- Sentetik deneme için `paket\Kiyan.exe --demo` (medya oturumu olmayan durum için `--demo-empty`). Demo bilgisayardaki oturuma komut göndermez.
- **Dil**: Ayarlar → Dil sayfasından Türkçe veya English seçilir; yeniden başlatınca tüm ada, menü ve ayarlara uygulanır.
- Derleme: `dotnet publish -c Release -r win-x64 --self-contained -o paket`. Paket kendi .NET çalışma zamanını içerir.
- Odak almayan doğrulama: `paket\Kiyan.exe --self-test "C:\Temp\KiyanTest"`. Sonuç ve sentetik ekran görüntüleri (ayarlar sayfaları dahil) verdiğin klasöre yazılır.

Uygulama yönetici izni gerektirmez. Windows başlangıç girdisi yalnızca ayarlardan açıkça istenirse eklenir.
