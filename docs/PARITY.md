# Dynamic Edge ile karşılaştırma

[Store](https://apps.microsoft.com/detail/9PF1587KSN2K) · [Yayıncı vitrini ve simülatörü](https://www.eyuel.com.et/dynamic-edge) · [Yayıncı medya ekranı](https://www.eyuel.com.et/dynamic-edge/assets/media-demo.png) · [Windows medya API’si](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssession)

Store kaydı bu ürün kimliğini doğrular. Yerelde kurulu referans 3.0.24.0, yayıncının web vitrini ise 2.7.7 etiketlidir. Eski vitrinde belgelenen seçeneklerin 3.0.24.0 dağıtımında veya ücretsiz planda aynen bulunduğu çıkarılamaz. Aşağıdaki ölçüler Kiyan’a aittir. Referansın çalışma zamanı tipografisi, renk değerleri ve zamanlaması resmî malzemeden kesin ölçülemedi.

| İşlev veya görünüm | Dayanak | Doğrulama | Durum |
|---|---|---|---|
| Küçük kapsül ve açılır medya paneli | Store, yayıncı medya ekranı | Sentetik açma ve kapama, ekran dışı PNG | Kiyan’da 236×46 ve 404×218 DIP, özgün iki satırlı yerleşim. |
| Parça, sanatçı ve albüm resmi | Store, medya ekranı | SMTC okuma, sentetik parça, gerçek kapak testi bekliyor | Yerel SMTC uygulandı. Kaynak sanatçı veya kapak sağlamazsa yer tutucu gösterilir. |
| Oynat, duraklat, önceki ve sonraki | Store, medya ekranı | Sentetik düğme testleri | Uygulandı. Gerçek oynatıcı komutları ayrıca sınanacak. |
| Zaman çizgisi, süre ve sarma | Store, medya ekranı, Windows SMTC | Sentetik 42 sn → 95 sn testi | Uygulandı. Oynatıcı desteği ve gerçek sarma doğrulaması bekliyor. |
| Birden fazla medya oturumu | Store | Sentetik iki kaynak arasında tur | Uygulandı. Windows’ta aynı anda iki oynatıcıyla canlı test bekliyor. |
| Kapak tıklayınca oynatıcıya gitme | Store | Oynatıcı açma/odak testi bekliyor | Açık. |
| Durdur ve sabitle simgeleri | Yayıncı medya ekranı | 3.0.24.0 davranış testi yok | Simgeler görünüyor, ayrıntılı davranış ve kapsam doğrulanmadı. |
| Ses yüzdesi, sessize alma ve tekerlek | Store, [Windows Core Audio](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudioendpointvolume) | Varsayılan çıkış salt okunur, sentetik kaydırıcı/sınır/sessize alma ve tekerlek adımı | Ses sekmesi ve iki puanlık tekerlek adımı uygulandı. Gerçek ses değeri yazılmadı. |
| Üst kapsül, çentik ve sağ/sol kenar | Store, yayıncı vitrini | Ana ve ikinci ekran için sınır hesabı. Fiziksel kenar geçişi bekliyor. | Üst, sol ve sağ sabitleme uygulandı. Yanlarda kompakt simge tıklamayla genişler. Kenardan imleçle tetikleme ve çentik açık. |
| İki ekran ve DPI | Kiyan gereksinimi | İki ekran listelendi. Farklı ölçekle canlı geçiş bekliyor. | Ekran seçimi ve Per-Monitor V2 var. |
| Tam ekranda gizlenme | Kiyan gereksinimi | Üç geometri senaryosu. Canlı oyun testi yok. | Ön plan pencere sınırları kullanılıyor. |
| Tekerlek ve dokunmatik yüzey ile sekme | Yayıncı vitrini | Sekme ve giriş testleri bekliyor | Açık. |
| Geri sayım ve kronometre turu | Yayıncı vitrini | Enjekte edilen saatle 25 dk bitişi ve 7 sn tur testi | 1/5/15/25 dk, duraklatma ve oturum içi tur uygulandı. Sistem bildirimi yok. |
| Pano rafı ve kategoriler | Yayıncı vitrini | Gizlilik, saklama, sürükle-bırak testleri bekliyor | Otomatik veya kalıcı pano kaydı etkin değil. |
| Üç uygulama veya klasör kısayolu | Store, [yayıncının uygulama ve klasör vitrini](https://www.eyuel.com.et/dynamic-edge) | Ekran dışı düğmeler, iki hedef türü, iptal, silme, kayıp hedef ve JSON yaz/oku. Sistem seçicileri ve Shell çağrısı taklit edildi. | Üç düzenlenebilir yer ve yerel saklama uygulandı. Canlı seçici ve hedef başlatma doğrulaması bekliyor. |
| Sessiz kısa video akışı | Store | Bildirim etkisi ve kapsam testi bekliyor | Açık. Site veya tarayıcı izlemesi eklenmedi. |
| Sallama, üst kenar ve kısayol | Yayıncı vitrini | 3.0.24.0 ve oyun davranışı doğrulanmadı | Açık. Global hook kapsam dışı. |
| Koyu, açık ve vurgu renkleri | Store, yayıncı vitrini | Açık tema rengi ekran dışında test edildi. Kontrast ve erişilebilirlik incelemesi bekliyor | İki tema var. Vurgu seçimi açık. Kiyan’ın özgün koyu paleti #12191C, metin #EAF2F3, vurgu #95E1C8. |
| Köşe, boşluk ve yerleşim | Yayıncı medya ekranı | Ekran dışı Kiyan PNG görsel incelemesi | Referans yatay, koyu, yuvarlak alt köşeler ve dairesel kontroller gösteriyor. Kiyan 23 DIP köşe, 16 DIP panel boşluğu ve 11 DIP köşeli düğmeler kullanıyor. |
| Font ve tipografi | Yayıncı medya ekranı | Kiyan görsel denetimi, erişilebilirlik testi bekliyor | Referans font adı doğrulanmadı. Kiyan Windows sistem fontu Segoe UI kullanıyor. Parça 17 DIP yarı kalın, yardımcı metin 12 DIP. |
| Yay animasyonu, bekleme ve kapanma | Store | Aç/kapat testi 320 ms sonunda kontrol eder | Kiyan boyutta 230 ms kübik yumuşama ve 180/95 ms solma kullanıyor. Referansın süre ve eşikleri belgelenmemiş. |
| Canlı ses görselleştirici | Yayıncı medya ekranı ve vitrini | Gerçek girişle ölçüm testi yok | Açık. Sentetik pikler gerçek ses olarak kullanılmayacak. |
| Erişilebilirlik | Referans ayrıntıları belgesiz | UI Automation adları ve klavye; ekran okuyucu testi bekliyor | Kontrol adları var. Ekranı ele geçirmeyen pencerenin tam klavye erişimi henüz doğrulanmadı. |
| Hesap veya Plus kapsamı | Store ve yayıncı vitrini | Ücretsiz planın tüm sınırları belgelenmedi | Kiyan kendi yerel işlevlerini sağlar. Referans hesap, ödeme veya lisans akışına bağlanmaz. |
| Çevrimdışı çalışma | Store, yayıncı vitrini | Kod ve bağımlılık incelemesi | Şu anki Kiyan özelliklerinde ağ çağrısı ve telemetri yok. |
