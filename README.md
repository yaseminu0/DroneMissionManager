# DroneMissionManager — Commercial UAV Fleet & Mission Management

`DroneMissionManager`, Nesne Tabanlı Programlama dersi için geliştirilmiş bir Windows masaüstü uygulamasıdır.
İHA filosunu, görevleri, uçuş kayıtlarını, uçuş günlüklerini, bakım sürecini ve kullanıcıları yönetir.
Operasyon merkezi Elazığ'dır; harita Elazığ ve çevresini ayrıntılı gösterir.
Gerçek bir hava aracını **kontrol etmez**; canlı GPS, telemetri veya hava durumu **göstermez**.

## Ekran Görüntüleri

Görüntüler örnek test veritabanından alınmıştır.

| | |
|---|---|
| ![Giriş](docs/screenshots/giris.png) | ![Kontrol Paneli](docs/screenshots/kontrol-paneli.png) |
| ![İHA Yönetimi](docs/screenshots/iha-yonetimi.png) | ![Görev Yönetimi](docs/screenshots/gorev-yonetimi.png) |
| ![Görev çakışması](docs/screenshots/gorev-cakismasi.png) | ![Yapay Zekâ Asistanı](docs/screenshots/yapay-zeka-asistani.png) |
| ![Bakım Panosu](docs/screenshots/bakim-panosu.png) | ![Ayarlar (açık tema)](docs/screenshots/ayarlar-acik.png) |
| ![Uçuş Kayıtları](docs/screenshots/ucus-kayitlari.png) | ![Kontrol Paneli (açık tema)](docs/screenshots/kontrol-paneli-acik.png) |

## Giriş ve Roller

Açılış sırası: **Başlangıç ekranı → Giriş → Kontrol Paneli.**
Başlangıç ekranı üç gerçek denetim yapar ve süresini gösterir: PostgreSQL bağlantısı, veritabanı şeması / hesaplar
ve Ollama modeli. Giriş ekranı bağlantı yoksa giriş düğmesini kapalı tutar.

Giriş **kullanıcı adı veya e-posta** ile yapılır. Hatalı parolada uygulama durmaz; formda
"Kullanıcı adı/e-posta veya parola hatalı." yazar ve kullanıcı adı silinmez.

**İlk çalıştırmada** `Users` tablosu yoksa oluşturulur ve tablo boşsa bir yönetici hesabı eklenir:

| Kullanıcı adı | Parola |
|---|---|
| `admin` | `[REDACTED]` |

Bu parolayla girildiğinde uygulama parolanın değiştirilmesini önerir (sağ üstteki kullanıcı menüsü → *Parolayı Değiştir*).

| Rol | Kaydedebilir | Silebilir |
|---|---|---|
| Yönetici (Admin) | Her şey, *Kullanıcı Yönetimi* dahil | Her şey |
| Operatör | Görev, uçuş, günlük | — |
| Teknisyen | İHA, günlük | — |

- Yetki hem ekranda (düğmeler kapalı, alanlar salt okunur) hem de veri katmanında (`RepositoryBase`) denetlenir.
- Parolalar PBKDF2-SHA256 ve rastgele tuzla saklanır; düz metin hiçbir yerde tutulmaz.
- 5 hatalı denemeden sonra giriş 30 saniye bekletilir.
- Kullanıcılar silinmez, devre dışı bırakılır. Son etkin yönetici kapatılamaz.

### Şifremi Unuttum (isteğe bağlı SMTP)

Giriş ekranındaki *Şifremi Unuttum* bağlantısı hesabın e-posta adresine 6 haneli, 15 dakika geçerli bir kod gönderir.
Kod yalnızca bellekte, karma olarak tutulur (şema değişmez); 5 hatalı denemede iptal olur.
Bunun için şu kullanıcı ortam değişkenleri tanımlanmalıdır (parolalar depoya yazılmaz):

| Değişken | Örnek |
|---|---|
| `DRONE_SMTP_HOST` | `smtp.gmail.com` |
| `DRONE_SMTP_PORT` | `587` (varsayılan) |
| `DRONE_SMTP_USER` / `DRONE_SMTP_PASSWORD` | SMTP hesabı / uygulama parolası |
| `DRONE_SMTP_FROM` | gönderen adresi |
| `DRONE_SMTP_SSL` | `true` (varsayılan) |

Tanımlı değilse pencere bunu açıkça söyler ve kod göndermez; parola yönetici tarafından sıfırlanır.
*Ayarlar → E-posta (SMTP)* kartı durumu gösterir, *Test E-postası* komutu gerçek bir deneme iletisi gönderir.

## Özellikler

- **Komut çubuğu:** her sayfanın komutları gruplanmış, Türkçe ipuçlu ince bir çubukta; dar pencerede yazılar kademeli gizlenir.
- **Kontrol paneli:** dört gösterge kartı (tıklayınca alttaki bölümü süzer/vurgular, çift tıklayınca sayfasını açar), Türkiye operasyon haritası (sürükleyerek kaydırma, imlece göre tekerlek yakınlaştırması, kümeleme, il süzgeci, tam ekran, görev ipucu kartı), tıklanabilir görev durumu grafiği, filo halka grafiği, son görevler/uçuşlar ve olay zaman tüneli; veriler dakikada bir yenilenir. Durum çubuğu teknik ayrıntı göstermez (ayrıntılar Sistem İzleme sayfasındadır).
- **Harita:** il, ilçe, mahalle ve önemli yerler (Harput Kalesi, Keban Barajı, Hazar Gölü…). Görevde kalkış noktası girilirse
  kalkış → hedef arasında kesikli **planlanan rota** çizilir (düz çizgi, canlı GPS değildir). Devam eden görevler halkayla vurgulanır.
- **İHA yönetimi:** durum filtreleri, batarya ve sorunsuz günlük halkalı kartlar (kayıtlardan hesaplanır), sağda sekmeli form.
  *Telemetri* sekmesi dürüstçe "bağlantı yok" gösterir.
- **Görev yönetimi:** harita, etkin görev özeti, öncelik (tarihlerden hesaplanır) ve plan ilerlemesi.
  **Aynı İHA'ya saatleri çakışan iki açık görev verilemez**; çakışma yazarken gösterilir, kayıt reddedilir, yazılanlar silinmez.
- **Uçuş kayıtları:** yatay uçuş şeridi, tarih filtreleri, CSV/PDF çıktısı.
- **Bakım panosu:** sürükle-bırak Kanban (Filoda → Bakım Planlandı → Bakımda → Test Aşamasında → Bakımı Tamamlandı), sütunlarda kart sayısı, öncelik renkli kart şeridi (kırmızı acil, sarı yüksek, mavi normal).
- **Arama:** bütün kayıtlarda arama, sonuçlar türe göre gruplanır; satıra tıklamak kaydı kendi sayfasında açar.
- **Yapay zekâ asistanı:** sohbet balonları, hazır sorular, gerçek bağlantı durumu ve ölçülen yanıt süresi.
- **Raporlar:** beş rapor; PDF, Excel ve CSV.
- **Sistem izleme:** veritabanı / yapay zekâ yanıt süresi, açık kalma, bellek ölçüm kartları; özellik durumu (kullanıcılar, SMTP, harita, çakışma denetimi).
- **Ayarlar:** iki tema (Dark Command Navy / Light Silver Command), PostgreSQL, Ollama, güvenlik ve SMTP durum kartları.
- **Boş tablolar** düz beyaz alan yerine açıklama gösterir.

## Teknolojiler

C#, .NET 10, Windows Forms, DevExpress 26.1.7, PostgreSQL 16, Entity Framework Core 10, Npgsql, Ollama (Qwen 2.5 3B)

## Kurulum

Gereksinimler: Windows, Visual Studio 2026, .NET 10 SDK, DevExpress WinForms 26.1.7
(DevExpress NuGet kaynağı tanımlı olmalı), PostgreSQL 16, Ollama.

1. PostgreSQL'de boş bir veritabanı oluşturun.
2. `DRONE_DB_CONNECTION` adlı kullanıcı ortam değişkenini tanımlayın.
   Biçim: `Host=localhost;Port=5432;Database=<veritabanı>;Username=<kullanıcı>;Password=<parola>`
   **Bu değeri hiçbir dosyaya yazmayın ve depoya eklemeyin.**
3. Modeli indirin: `ollama pull qwen2.5:3b`
4. Visual Studio'da `DroneMissionManager.slnx` dosyasını açıp **F5** ile çalıştırın.

Eksik tablolar (yeni kurulumda hepsi, mevcut kurulumda yalnızca `Users`) giriş ekranı açılırken
EF Core migration'larıyla oluşturulur. Elle yapmak isterseniz: `dotnet ef database update --project DroneMissionManager`.
`AddUsers` migration'ı yalnızca `Users` tablosunu ekler; mevcut tablolara ve verilere dokunmaz.

Ortam değişkenini tanımladıktan sonra Visual Studio'yu yeniden başlatın.

## Mimari

| Katman | Klasör | Görev |
|---|---|---|
| Sunum | `Forms`, `Pages` | DevExpress ekranları, giriş ekranı |
| Güvenlik | `Security` | Parola özeti, oturum, rol politikası, giriş |
| İş mantığı | `Services` | İstatistik, görev zamanlaması, harita verisi, rapor, yapay zekâ |
| Veri erişimi | `Repositories`, `Data`, `Migrations` | EF Core işlemleri, iş kuralları (çakışma, yetki) |
| Model | `Models` | Varlıklar ve doğrulama |
| Ortak | `Common`, `Localization` | Hatalar ve Türkçe metinler |

## Nesne Tabanlı Programlama Kavramları

| Kavram | Örnek |
|---|---|
| Kapsülleme | `Drone` ve `User` sınıflarındaki denetimli özellikler (kullanıcı adı küçük harfe çevrilir) |
| Kalıtım | `Drone : EntityBase`, `UserForm : CrudForm<User, UserRow>`, `RecordEditor : CardPanel`, `TacticalMap : MapControl` |
| Çok biçimlilik | `Validate()`, `RepositoryBase.EnsureCanSave/EnsureCanDelete`, `IQuestionAnswerer` listesi |
| Soyut sınıf / şablon metot | `EntityBase`, `RepositoryBase<T>` (Add/Update akışı), `CrudForm<,>`, `Report` |
| Arayüz | `IRepository<T>`, `IHealthCheck`, `IAssistantService`, `ICommandPage`, `IUnsavedChanges`, `IThemeAware` |
| Generic / koleksiyon | `RepositoryBase<T>`, `FilterPills<TRow>`, `Choice<T>`, `Dictionary` |
| İstisna yönetimi | `DomainException`, `BusinessRuleException`, `ErrorMessages` |

## Yapay Zekâ Asistanı

Sayım, durum ve süre soruları modele sorulmaz; veritabanı kayıtlarından kodla hesaplanır
(ör. "Kaç görev tamamlanmadı?" → durumu *Tamamlandı* olmayan görevlerin sayısı ve dökümü).
Diğer sorularda kayıtların özeti yerel Qwen modeline gönderilir. Bu yanıtlar yorumdur ve doğrulanmalıdır;
her yanıtın altında kaynağı yazar.

## Bilinen Sınırlamalar

- Harita noktaları il/ilçe merkezleri, mahalle ve önemli yerlerdir; görev konumu metninde bunlardan biri geçmelidir.
  Rota, kalkış ve hedef arasındaki düz çizgidir; gerçek uçuş izi veya canlı GPS değildir.
- Kalkış ve hedef, şemayı değiştirmemek için görevin `Location` alanında "Kalkış → Hedef" biçiminde saklanır.
- Mahallelerin ilçeye atanması ilçe merkezine uzaklığa göre yapıldı (OSM'de ilçe bilgisi eksikti); sınırdaki birkaç mahalle yanlış ilçede görünebilir.
- E-postayla parola sıfırlama yalnızca SMTP ortam değişkenleri tanımlıysa çalışır; gerçek bir sunucuyla bu bilgisayarda denenmedi.
- DevExpress'in bazı yerleşik menü metinleri İngilizce görünebilir.
- Bir uçuş silindiğinde ona bağlı günlükler de silinir (onay penceresinde uyarılır).
- Hazır cevaplar yalnızca belirli soru kalıplarını tanır; Qwen 3B modelinin yorumları kısa ve genel olabilir.

## Veri Kaynakları

Harita: © OpenStreetMap katkıcıları (ODbL) ve Natural Earth. Ayrıntı: `DroneMissionManager/Resources/README.md`.

## Yapay Zekâ Kullanımı

Geliştirme sürecinde yapay zekâ araçlarından (Claude) kod ve belge desteği alınmıştır.
