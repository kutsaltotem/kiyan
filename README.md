# Kiyan

Windows 11 için bağımsız, taşınabilir medya kapsülü.

- `paket\Kiyan.exe` dosyasını aç. Üstteki kapsüle tıklayarak medya panelini genişlet.
- Üç nokta menüsünden ekranı, üst/alt/sol/sağ konumu ve açık/koyu görünümü seçebilirsin. **Konum → Yatay konum** kaydırıcısı üst ve alt konum için ayrı ayrı ayarlanır. Tercihler yalnızca yerel uygulama verilerine yazılır.
- Üç nokta menüsündeki **Ayar ara** alanı menüyü filtreler. “vurgu mavi” veya “yatay konum” gibi birden fazla sözcük kullanabilirsin.
- **Görünüm** menüsünde Windows temasını izleyebilir ve beş vurgu renginden birini ya da Windows vurgu rengini seçebilirsin.
- **Görünüm → Üst kenar biçimi** menüsünde yüzen **Kapsül** veya çalışma alanına bitişik **Çentik** seçilebilir. Paneli sol ya da sağ konuma alırsan kapalı hâlde dar bir dikey tutamak görünür.
- **Görünüm → Kapalıyken ince şerit** üst ve alt konumda kullanılabilir. **Boş alana çift tıklayınca biçimi değiştir** açıksa kapsülde okun hemen solundaki boş alanı veya şeridin yan boşluğunu çift tıklayarak önceki biçime dönebilirsin. Şeridin çizgisi paneli açar ve tek/çift tıklama tercihini izler.
- **Görünüm** menüsünde albüm kapağını panel arka planına yansıtabilirsin. Üst ve alt kapsülde boşta **Büyük saat** veya **Noktalı saat** ve medya oynarken başlığın yanında saat seçenekleri var.
- Windows medya denetimlerini paylaşan oynatıcıların parça adı ve kapak görseli gösterilir. Oynatıcı hangi komutları destekliyorsa ilgili düğmeler etkinleşir.
- Kapağa tıklamak, Windows uygulama listesinde eşleşen oynatıcıyı açar. **■**, oynatıcı destekliyorsa oynatmayı durdurur. **Sabitle**, kenardan açılan panelin imleç uzaklaşınca kapanmasını engeller.
- **Medya** panelindeki **Çıkış sinyali** çubuğu varsayılan ses aygıtının karışık çıkışını, Windows ses seviyesi uygulanmadan önce ölçer. Panel kapalıyken örnekleme durur.
- Seçilen ekranda ön plandaki pencere ekran sınırını kapladığında kapsül gizlenir. Bazı özel tam ekran modları farklı davranabilir.
- Zaman çubuğu, oynatıcı destekliyorsa konumu değiştirir. Birden fazla paylaşılmış Windows oturumu varsa **Kaynak** düğmesi bunlar arasında dolaşır.
- **Zaman** sekmesinde hazır geri sayımlar, ilerleme çubuğu ve kronometre bulunur. Küçük kapsül kalan süreyi ve bitişi gösterir. Kronometre 50 tura kadar oturum içinde milisaniyeli kayıt tutar.
- **Ses** sekmesinde varsayılan Windows çıkışının sesini ayarla veya sessize al. **Ses** düğmesi ya da ses çubuğu üzerindeyken tekerlek iki puanlık adımlarla çalışır.
- **Kısayollar** sekmesine üç yerel uygulama (`.exe` veya `.lnk`) ya da klasör ekleyebilirsin. Hedefi açmak için adına tıkla. **Düzenle** menüsünden hedefi değiştirebilir veya kaldırabilirsin.
- Üç nokta menüsünden **Kenarda bekleyince aç** seçeneğini etkinleştirebilirsin. İmleci seçili ekranın üst, sol veya sağ kenarının ortasında kısa süre beklet. Panelden ayrılınca kapanır.
- **Kenar bekleme süresi** hızlı, dengeli veya yavaş olabilir. **Çift tıklamayla genişlet** açıldığında kapalı kapsül fareyle çift tıklamayla açılır. Açık panel tek tıklamayla kapanır.
- **Fareyi sallayarak göster veya gizle** menüsünde hassasiyet seçebilirsin. Aynı ekranda fareyi hızlıca yatay olarak ileri geri hareket ettir. Özellik başlangıçta kapalıdır ve ön planda tam ekran pencere varken çalışmaz.
- Üç nokta menüsünde **Alt+H ile göster veya gizle** seçeneği başlangıçta kapalıdır. Açarsan Kiyan, Windows'ta kısayolu geçici olarak kaydeder. Kısayol başka bir uygulamada kayıtlıysa Kiyan bunu menüde belirtir. Ön planda tam ekran pencere algılandığında kayıt bırakılır.
- Sekme satırında fare tekerleğiyle sekmeler arasında geçebilirsin. **Ses** düğmesi ve kaydırıcısı üzerindeki tekerlek sistem sesini ayarlar.
- **Görünüm → Sekme biçimi** üzerinden **Metin**, **Simge** veya **Nokta** seçebilirsin. İmleci bir simgenin ya da noktanın üzerinde bekletince sekmenin adı görünür.
- Windows dokunmatik yüzeyin yatay kaydırmasını Kiyan'a gönderiyorsa, açık panelin üzerinde iki parmakla sağa veya sola kaydırarak sekme değiştirebilirsin. Yatay fare tekerleği de aynı şekilde çalışır.
- **Pano** sekmesinde **Panodan ekle** ile metin, bağlantı, kod, renk ve görsel kaydedebilirsin. Bir kaydı kopyalayabilir, sürükleyebilir veya silebilirsin. **Rafı temizle** tüm Kiyan pano kayıtlarını kaldırır.
- Otomatik pano kaydı başlangıçta kapalıdır. Üç nokta menüsünden açarsan Kiyan açık olduğu sürece yeni kopyaları toplar. En fazla 20 kayıt yerelde Windows kullanıcı hesabına bağlı olarak şifrelenir. Görseller en fazla 1024 piksele küçültülür. Windows pano geçmişinden hariç tutulmuş içerik atlanır.
- Klavye için üç nokta menüsünden **Klavye ile kullan** seç veya `paket\Kiyan.exe --keyboard` ile başlat. **Tab** ile gezin, sekmelerde ok tuşlarını kullan, **Esc** ile odağı bırak. Ön planda tam ekran pencere varsa klavye modu açılmaz.
- Kiyan, Windows’un yüksek kontrast renklerini ve animasyon tercihini izler.
- Sentetik deneme için `paket\Kiyan.exe --demo` kullan. Demo bilgisayardaki oturuma komut göndermez.
- Derleme için `dotnet publish -c Release -r win-x64 --self-contained -o paket` çalıştır. Paket kendi .NET çalışma zamanını içerir ve klasör hâlinde taşınır.
- Odak almayan doğrulama için `paket\Kiyan.exe --self-test "C:\Temp\KiyanTest"` çalıştır. Sonuç ve sentetik ekran görüntüsü verdiğin klasöre yazılır.

Tam ekran kontrolü Windows pencere sınırlarını kullanır. Uygulama yönetici izni ve otomatik başlangıç girdisi gerektirmez.
