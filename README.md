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

Bu hesapla ilk girişte parola **değiştirilmeden devam edilemez** (zorunlu pencere; vazgeçilirse oturum kapanır).
Yöneticinin oluşturduğu veya parolasını sıfırladığı her hesap için de aynı kural geçerlidir.

| Rol | Kaydedebilir | Silebilir |
|---|---|---|
| Yönetici (Admin) | Her şey, *Kullanıcı Yönetimi* dahil | Her şey |
| Operatör | Görev, uçuş, günlük | — |
| Teknisyen | İHA, günlük, bakım kaydı | — |

- Okuma, kaydetme ve silme yetkisi veri katmanında (`RepositoryBase` → `UserSession.Demand*`) denetlenir;
  ekrandaki kapalı düğmeler yalnızca kolaylıktır. Kullanıcı Yönetimi ve Denetim Kaydı'nı yalnızca yönetici görür.
- Hesap her işlemde (en çok 2 sn'de bir) veritabanından yeniden okunur: devre dışı bırakılan kullanıcının oturumu kapanır,
  rolü değişen kullanıcının yetkileri hemen güncellenir.
- Parolalar PBKDF2-SHA256 ve rastgele tuzla saklanır. Parola özeti oturumda, listelerde ve ekranda tutulmaz.
- Tek parola kuralı (`PasswordPolicy`): en az 10 karakter, büyük/küçük harf, rakam, özel karakter.
- Hesap başına 5 hatalı denemeden sonra 5 dakika kilit (veritabanında saklanır, yeniden başlatmayla sıfırlanmaz;
  yönetici *Kilidi Aç* ile açabilir). Kayıtlı olmayan kullanıcı adları için sayaç yalnızca bellektedir.
- Kullanıcılar silinmez, devre dışı bırakılır. Son etkin yönetici kapatılamaz.
- Önemli işlemler (giriş, kayıt, silme, yetki reddi, parola değişikliği, içe aktarma) `AuditLog` tablosuna yazılır;
  parola, kod veya parola özeti yazılmaz. Geliştirici hata günlüğü: `%LOCALAPPDATA%\DroneMissionManager\logs`.

### Operasyon kuralları

- **Görev akışı:** Planlandı → Onaylandı → Devam Ediyor → Tamamlandı; her aşamadan İptal. Başlamamış görev tamamlanamaz;
  onay ve başlatma için İHA ve pilot gerekir.
- **Uçuş:** aynı İHA veya pilot için çakışan uçuş, uçuşa uygun olmayan İHA, görevin İHA'sından farklı İHA ve görev
  zaman aralığı dışında kalkış reddedilir. Süre kodda hesaplanır. Yeni uçuşta zorunlu uçuş öncesi kontrol maddeleri
  işaretlenmeden kayıt yapılamaz; liste uçuşla saklanır.
- **Bakım:** bakım kaydı (tür, teknisyen, sorun, yapılan iş, parçalar, sonraki bakım tarihi/saati, uçuşa elverişlilik).
  Kayıt açılınca İHA *Bakımda* olur; tamamlanınca *Bakım Tamamlandı* olur ve **kendiliğinden Müsait'e dönmez**.
- **Eşzamanlılık:** iki kullanıcı aynı kaydı değiştirirse ikinci kayıt reddedilir (PostgreSQL `xmin`).
- Görevi veya günlüğü olan uçuş, uçuşu olan görev ve geçmişi olan İHA silinemez.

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

Sayım, durum, uçuşa uygunluk, bakım ihtiyacı ve pilot süresi soruları modele sorulmaz; veritabanı kayıtlarından kodla hesaplanır
(ör. "Kaç görev tamamlanmadı?" → durumu *Tamamlandı* olmayan görevlerin sayısı ve dökümü).
Modele giden bağlam bütün kayıtlardan hesaplanmış özetleri içerir; kayıtlardaki serbest metin temizlenir ve
"veri" olarak işaretlenir (istem enjeksiyonuna karşı). Model hiçbir kayıt yazamaz. İstek 120 sn'de zaman aşımına uğrar
ve *İptal Et* ile durdurulabilir. Ollama adresi ve modeli *Ayarlar → Model Ayarları*'ndan değiştirilir (yalnızca localhost).
Diğer sorularda kayıtların özeti yerel Qwen modeline gönderilir. Bu yanıtlar yorumdur ve doğrulanmalıdır;
her yanıtın altında kaynağı yazar.

## Bilinen Sınırlamalar

- Görevde enlem/boylam girilmişse harita bu kesin noktayı kullanır; girilmemişse konum metnindeki il/ilçe/mahalle merkezi
  gösterilir. Rota çizgisi planlanan kalkış → hedef doğrusudur. Yeşil iz, yalnızca uçuş günlüklerine kaydedilmiş/
  içe aktarılmış koordinatlardır. Canlı GPS veya İHA bağlantısı **yoktur**.
- Uçuş günlüklerinde irtifa, hız, batarya ve konum isteğe bağlıdır; CSV ile içe aktarılabilir (önce doğrulanır, tek işlemde kaydedilir).
  Gerçek bir İHA telemetri dosyasıyla denenmedi.
- Kalkış ve hedef, şemayı değiştirmemek için görevin `Location` alanında "Kalkış → Hedef" biçiminde saklanır.
- Mahallelerin ilçeye atanması ilçe merkezine uzaklığa göre yapıldı (OSM'de ilçe bilgisi eksikti); sınırdaki birkaç mahalle yanlış ilçede görünebilir.
- E-postayla parola sıfırlama yalnızca SMTP ortam değişkenleri tanımlıysa çalışır; gerçek bir sunucuyla bu bilgisayarda denenmedi.
- DevExpress'in bazı yerleşik menü metinleri İngilizce görünebilir.
- Bir uçuş, günlük kaydı varken silinemez (önce günlükler silinmelidir).
- "Şifremi unuttum" penceresi, e-posta kayıtlı değilse bunu açıkça söyler (kullanıcı isteğiyle); bu, hesap varlığını belli eder.

## Testler

`DroneMissionManager.Tests` projesi kimlik doğrulama, yetki, görev akışı, uçuş, bakım, günlük/CSV ve yapay zekâ
güvenliği kurallarını gerçek PostgreSQL üzerinde dener. Üretim veritabanına dokunmaz: `DRONE_TEST_DB_CONNECTION`
ya da `DRONE_DB_CONNECTION`'daki sunucuda `dmm_tests` veritabanını silip yeniden oluşturur.

```
dotnet run --project DroneMissionManager.Tests
```
- Hazır cevaplar yalnızca belirli soru kalıplarını tanır; Qwen 3B modelinin yorumları kısa ve genel olabilir.

## Veri Kaynakları

Harita: © OpenStreetMap katkıcıları (ODbL) ve Natural Earth. Ayrıntı: `DroneMissionManager/Resources/README.md`.

## Yapay Zekâ Kullanımı

Geliştirme sürecinde yapay zekâ araçlarından (Claude) kod ve belge desteği alınmıştır.
