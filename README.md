# DroneMissionManager — İHA Filo ve Görev Yönetim Sistemi

| | |
|---|---|
| **Ders** | Nesne Tabanlı Programlama — 2. Sınıf Dönem Projesi (Bireysel) |
| **Öğrenci** | Yasemin Ubeyd — 250541603 |
| **Dil / Ortam** | C# · .NET 10 · Windows Forms · Visual Studio 2026 |

## 1. Proje Hakkında

`DroneMissionManager`, ticari bir İHA (insansız hava aracı) işletmesinin filosunu, görevlerini, uçuşlarını,
uçuş günlüklerini, bakım sürecini ve kullanıcılarını tek bir masaüstü uygulamasında yöneten bir Windows Forms
uygulamasıdır. Operasyon merkezi Elazığ olarak modellenmiştir.

**Çözülen problem:** Filo, görev ve bakım bilgilerinin ayrı tablolarda/kâğıtta tutulması; aynı İHA'nın aynı saatte
iki göreve verilmesi, bakımdaki bir aracın uçuşa çıkarılması veya kimin hangi kaydı değiştirdiğinin bilinmemesi gibi
hatalara yol açar. Uygulama bu kuralları veri katmanında uygular ve her önemli işlemi denetim kaydına yazar.

**Kapsam sınırı:** Uygulama gerçek bir hava aracını **kontrol etmez**; canlı GPS, telemetri veya hava durumu
**göstermez**. Haritadaki konumlar görev kayıtlarındaki konumlardır, canlı uçak konumu değildir.

## 2. Ekran Görüntüleri

Görüntüler, proje raporundaki ekran görüntüleridir (`Final_Report/Screenshots`). Üretim veritabanının bir kopyası
üzerinde alınmıştır; ekranların boş görünmemesi için kopyaya uygulamanın kendi iş kuralları üzerinden birkaç örnek kayıt
eklenmiştir (konum veya telemetri verisi eklenmemiştir). Ollama çalışmadığı için yapay zekâ bağlantısı "Bağlantı yok" görünür.

| | |
|---|---|
| ![Giriş ekranı](Final_Report/Screenshots/02-giris-ekrani.png) | ![Kontrol Paneli](Final_Report/Screenshots/10-kontrol-paneli.png) |
| ![İHA Yönetimi](Final_Report/Screenshots/11-iha-yonetimi.png) | ![Görev Yönetimi](Final_Report/Screenshots/12-gorev-yonetimi.png) |
| ![Uçuş Kayıtları](Final_Report/Screenshots/13-ucus-kayitlari.png) | ![Uçuş öncesi kontrol listesi](Final_Report/Screenshots/13b-ucus-yeni-kayit-kontrol-listesi.png) |
| ![Uçuş Günlükleri](Final_Report/Screenshots/14-ucus-gunlukleri.png) | ![Bakım Panosu](Final_Report/Screenshots/15-bakim-panosu.png) |
| ![Bakım Kayıtları](Final_Report/Screenshots/16-bakim-kayitlari.png) | ![Pilotlar](Final_Report/Screenshots/17-pilotlar.png) |
| ![Yapay Zekâ Asistanı](Final_Report/Screenshots/19-yapay-zeka-asistani.png) | ![Raporlar](Final_Report/Screenshots/20-raporlar.png) |
| ![Kullanıcı Yönetimi](Final_Report/Screenshots/21-kullanici-yonetimi.png) | ![Denetim Kaydı](Final_Report/Screenshots/22-denetim-kaydi.png) |
| ![Sistem İzleme](Final_Report/Screenshots/23-sistem-izleme.png) | ![Ayarlar](Final_Report/Screenshots/24-ayarlar.png) |

Proje raporunun tamamı: [`Final_Report/DroneMissionManager_Proje_Sonuc_Raporu.pdf`](Final_Report/DroneMissionManager_Proje_Sonuc_Raporu.pdf)

## 3. Temel Özellikler

- **Başlangıç ekranı:** PostgreSQL bağlantısı, veritabanı şeması/hesaplar ve Ollama modeli için gerçek denetimler.
- **Giriş:** kullanıcı adı veya e-posta ile giriş, hatalı parolada form içi uyarı, hesap kilidi, *Şifremi Unuttum*.
- **Kontrol paneli:** tıklanabilir gösterge kartları, Türkiye operasyon haritası, görev durumu ve filo grafikleri,
  son görevler/uçuşlar ve olay zaman tüneli (dakikada bir yenilenir).
- **İHA yönetimi:** CRUD, durum filtreleri, batarya/günlük göstergeleri. *Telemetri* sekmesi "bağlantı yok" gösterir.
- **Görev yönetimi:** Planlandı → Onaylandı → Devam Ediyor → Tamamlandı akışı (her aşamadan İptal);
  **aynı İHA'ya saatleri çakışan iki açık görev verilemez**.
- **Uçuş kayıtları:** çakışan uçuş, uçuşa uygun olmayan İHA ve görev zamanı dışı kalkış reddedilir; uçuş öncesi kontrol listesi zorunludur.
- **Uçuş günlükleri:** olay kayıtları, CSV'den doğrulamalı içe aktarma (tek işlemde).
- **Bakım panosu:** sürükle-bırak Kanban; bakım açılınca İHA *Bakımda* olur.
- **Pilotlar, Arama, Denetim Kaydı, Kullanıcı Yönetimi, Sistem İzleme, Ayarlar** sayfaları.
- **Raporlar:** dokuz rapor; PDF, Excel ve CSV çıktısı (bkz. §8).
- **Yapay zekâ asistanı:** yerel Ollama modeli; sayısal sorular veritabanından hesaplanır (bkz. §9).
- **İki tema:** koyu (Dark Command Navy) ve açık (Light Silver Command).

## 4. Roller ve Yetkiler

Yetki, ekrandaki düğmelerle sınırlı değildir; veri katmanında (`RepositoryBase` → `UserSession.Demand*`) denetlenir.
Kurallar `DroneMissionManager/Security/UserSession.cs` içindeki `AccessPolicy` sınıfındadır.

| Rol | Görüntüleyebilir | Kaydedebilir | Silebilir |
|---|---|---|---|
| Yönetici (Admin) | Her şey | Her şey (*Kullanıcı Yönetimi* dahil; Denetim Kaydı salt okunur) | Her şey (Denetim Kaydı hariç) |
| Operatör (Operator) | İHA, görev, uçuş, günlük, bakım | Görev, uçuş, uçuş günlüğü | — |
| Teknisyen (Technician) | İHA, görev, uçuş, günlük, bakım | İHA, uçuş günlüğü, bakım kaydı | — |

- Kullanıcılar silinmez, devre dışı bırakılır; son etkin yönetici kapatılamaz.
- Hesap her işlemde (en çok 2 sn'de bir) veritabanından yeniden okunur: devre dışı bırakılan kullanıcının oturumu kapanır,
  rolü değişenin yetkileri hemen güncellenir.

## 5. Kullanılan Teknolojiler

| Teknoloji | Kullanım |
|---|---|
| C# / .NET 10 (`net10.0-windows`) | Uygulama dili ve çalışma ortamı |
| Windows Forms | Masaüstü arayüz |
| DevExpress WinForms 26.1.7 | `GridControl`, `XtraReports`, `MapControl`, `RibbonControl`, `AccordionControl`, `XtraForm`, editörler |
| PostgreSQL 16 | İlişkisel veritabanı |
| Entity Framework Core 10 + Npgsql | ORM, migration'lar, iyimser eşzamanlılık (`xmin`) |
| Ollama + `qwen2.5:3b` | Yerel büyük dil modeli (yalnızca `localhost`) |

## 6. Kurulum (başka bir bilgisayarda)

### 6.1 Gereksinimler

- Windows 10/11, **Visual Studio 2026** (.NET masaüstü geliştirme iş yükü), **.NET 10 SDK**
- **DevExpress WinForms 26.1.7** — lisanslı kurulum veya DevExpress NuGet kaynağı Visual Studio'da tanımlı olmalıdır
  (paketler bu kaynaktan geri yüklenir; DevExpress depoya eklenmemiştir).
- **PostgreSQL 16** (yerel kurulum veya Docker)
- **Ollama** (yalnızca yapay zekâ asistanı için; yoksa uygulamanın geri kalanı çalışır)

### 6.2 Veritabanı

Boş bir PostgreSQL veritabanı oluşturun. Docker kullanılıyorsa örnek (değerleri kendiniz belirleyin):

```powershell
docker run -d --name drone-postgres -e POSTGRES_USER=<kullanici> -e POSTGRES_PASSWORD=<parola> `
  -e POSTGRES_DB=drone_mission_db -p 5435:5432 postgres:16
```

Tablolar elle oluşturulmaz: uygulama ilk açılışta bekleyen **EF Core migration'larını** kendisi uygular.
Elle uygulamak isterseniz: `dotnet ef database update --project DroneMissionManager`.

### 6.3 Ortam değişkenleri

Bağlantı bilgisi ve parolalar **koda, yapılandırma dosyasına veya depoya yazılmaz**; kullanıcı ortam değişkenlerinden okunur.

| Değişken | Zorunlu | Açıklama |
|---|---|---|
| `DRONE_DB_CONNECTION` | Evet | PostgreSQL bağlantı dizesi. Biçim: `Host=localhost;Port=5435;Database=<veritabanı>;Username=<kullanıcı>;Password=<parola>` |
| `DRONE_ADMIN_INITIAL_PASSWORD` | Hayır | İlk yönetici hesabının parolası (yalnızca hiç kullanıcı yokken okunur; parola kurallarını sağlamalıdır) |
| `DRONE_SMTP_HOST`, `DRONE_SMTP_PORT` (587), `DRONE_SMTP_USER`, `DRONE_SMTP_PASSWORD`, `DRONE_SMTP_FROM`, `DRONE_SMTP_SSL` (true) | Hayır | *Şifremi Unuttum* e-postaları için SMTP |
| `DRONE_TEST_DB_CONNECTION` | Hayır | Testler için ayrı veritabanı (bkz. §11) |

PowerShell ile kalıcı tanımlama (değeri kendi bilgilerinizle yazın):

```powershell
[Environment]::SetEnvironmentVariable("DRONE_DB_CONNECTION", "Host=localhost;Port=5435;Database=<veritabanı>;Username=<kullanıcı>;Password=<parola>", "User")
```

Tanımladıktan sonra Visual Studio'yu yeniden başlatın (açık programlar yeni değişkeni görmez).

### 6.4 Yapay zekâ modeli

```powershell
ollama pull qwen2.5:3b
ollama serve        # Ollama arka planda çalışmıyorsa
```

Varsayılan adres `http://localhost:11434/`, varsayılan model `qwen2.5:3b`'dir; *Ayarlar → Model Ayarları*'ndan değiştirilebilir
(güvenlik için yalnızca yerel adres kabul edilir).

### 6.5 Çalıştırma ve ilk giriş

1. `DroneMissionManager.slnx` dosyasını Visual Studio 2026 ile açın, **F5** ile çalıştırın
   (veya `dotnet run --project DroneMissionManager`).
2. Veritabanında hiç kullanıcı yoksa `admin` adlı bir yönetici hesabı oluşturulur. Parolası **kodda yer almaz**:
   - `DRONE_ADMIN_INITIAL_PASSWORD` tanımlıysa o değer kullanılır;
   - tanımlı değilse **rastgele 14 karakterlik bir parola** üretilir ve **yalnızca bir kez** giriş ekranında gösterilir.
     Not alın; bu parola hiçbir dosyaya veya günlüğe yazılmaz.
3. Bu hesapla ilk girişte **yeni parola belirlemeden devam edilemez**. Yöneticinin oluşturduğu veya parolasını
   sıfırladığı hesaplar için de aynı kural geçerlidir.

## 7. Veritabanı Tasarımı

| Tablo | İçerik |
|---|---|
| `Drones` | İHA envanteri (model, seri no, batarya, durum) |
| `Missions` | Görevler (konum, planlanan başlangıç/bitiş, durum, İHA, pilot) |
| `Flights` | Uçuşlar (İHA, görev, pilot, kalkış/iniş, kontrol listesi) |
| `FlightLogs` | Uçuş günlüğü olayları (zaman, tür, isteğe bağlı irtifa/hız/batarya/konum) |
| `MaintenanceRecords` | Bakım kayıtları (tür, teknisyen, yapılan iş, uçuşa elverişlilik) |
| `Users` | Kullanıcılar (rol, PBKDF2 parola özeti, kilit bilgisi) |
| `AuditLog` | Denetim kaydı (kim, ne zaman, hangi işlem) |

İlişkiler yabancı anahtarlarla kurulur ve silme kuralları veri bütünlüğünü korur (ör. uçuşu olan görev, geçmişi olan İHA silinemez).
Migration'lar: `InitialCreate`, `FixMissionDateTime`, `AddUsers`, `AddOperationsModule` (yalnızca ekleme yapar, mevcut verilere dokunmaz).

## 8. Raporlar

`Raporlar` sayfası DevExpress XtraReports ile önizleme oluşturur. Dokuz rapor vardır (`Services/Reports/Reports.cs`):

1. İHA Envanter Raporu
2. Filo Hazırlık Raporu
3. Görev Durum Raporu
4. Uçuş Geçmişi Raporu
5. Uçuş Süreleri Raporu
6. Pilot Faaliyet Raporu
7. Uçuş Günlükleri Raporu
8. Bakım Geçmişi Raporu (bakım alanını görebilen roller)
9. Kullanıcı Faaliyet Raporu (yalnızca yönetici)

Çıktı biçimleri: **PDF**, **Excel (.xlsx)** ve **CSV**. Liste ekranlarının çoğundan da Excel/CSV/PDF çıktısı alınabilir.

## 9. Yapay Zekâ Asistanı

- Model yerel olarak **Ollama** üzerinde çalışır; veriler dışarıya gönderilmez.
- **Sayısal ve durum soruları modele sorulmaz.** `VerifiedAnswerService` (Strateji deseni, 13 `IQuestionAnswerer`)
  "Kaç görev tamamlanmadı?", "Hangi İHA'lar bakıma ihtiyaç duyuyor?", "Pilotların uçuş saatleri" gibi soruları
  doğrudan veritabanı kayıtlarından hesaplar.
- Diğer sorularda kayıtların özeti modele bağlam olarak gönderilir; serbest metin temizlenir ve "veri" olarak işaretlenir
  (istem enjeksiyonuna karşı). Model hiçbir kayıt yazamaz. İstek 120 sn'de zaman aşımına uğrar ve *İptal Et* ile durdurulabilir.
- Her yanıtın altında kaynağı (veritabanı hesabı / yapay zekâ yorumu) yazar; model yorumları doğrulanmalıdır.

## 10. Mimari ve Nesne Tabanlı Programlama

### 10.1 Katmanlar

| Katman | Klasör | Görev |
|---|---|---|
| Sunum | `Forms`, `Pages`, `Printing` | DevExpress ekranları, raporların yazdırılabilir hâli |
| Güvenlik | `Security` | Parola özeti, oturum, rol politikası, giriş, parola sıfırlama |
| İş mantığı | `Services` | İstatistik, kurallar, harita verisi, raporlar, yapay zekâ, denetim kaydı |
| Veri erişimi | `Repositories`, `Data`, `Migrations` | EF Core işlemleri, iş kuralları, işlem (transaction) yönetimi |
| Model | `Models` | Varlıklar ve doğrulama |
| Ortak | `Common`, `Localization` | Hata türleri, Türkçe DevExpress metinleri |

Akış: **Form/Sayfa → Servis/Güvenlik → Repository → AppDbContext (EF Core) → PostgreSQL**.

### 10.2 OOP kavramları ve koddaki yerleri

| Kavram | Örnek (dosya) |
|---|---|
| Sınıf / nesne | `Drone`, `Mission`, `Flight`, `User` (`Models/`) |
| Kapsülleme | `Drone.BatteryLevel` atamada doğrulanır (`Models/Drone.cs`); `UserSession` durumunu `private set` ile korur |
| Kalıtım | `Drone : EntityBase`, `UserForm : CrudForm<User, UserRow>`, dokuz rapor `: Report`, `TurkishGridLocalizer : GridLocalizer` |
| Çok biçimlilik | `override EnsureCanSave/EnsureCanDelete` (repository'ler), `Report.Title`, `IQuestionAnswerer.Answer` |
| Soyut sınıf / Template Method | `EntityBase`, `RepositoryBase<T>` (Add/Update/Delete akışı), `CrudForm<,>`, `Report`, `HealthCheckBase` |
| Arayüz | `IRepository<T>`, `IHealthCheck`, `IAssistantService`, `IQuestionAnswerer`, `IResetCodeSender` |
| Generic / koleksiyon | `RepositoryBase<T>`, `CrudForm<TEntity, TRow>`, `Choice<T>`, `List<>`, `Dictionary<,>` |
| Bağımlılık enjeksiyonu (yapıcı) | `PasswordResetService(TimeProvider, IResetCodeSender)` — testlerde sahte saat ve gönderici verilir |
| İstisna yönetimi | `DomainException` → `BusinessRuleException`, `InputValidationException`; `ErrorMessages`, `HealthCheckBase` |

## 11. Testler

`DroneMissionManager.Tests` projesi, iş kurallarını **gerçek PostgreSQL** üzerinde dener (131 kontrol, 11 bölüm):
kimlik doğrulama ve ilk yönetici hesabı, e-postayla parola sıfırlama (sahte gönderici ve sahte saat ile),
yetkilendirme, parola özeti, eşzamanlılık ve denetim kaydı, görev yaşam döngüsü, uçuş kuralları, bakım,
uçuş günlükleri, saf kurallar ve yapay zekâ güvenliği.

Testler **üretim veritabanına dokunmaz**: `DRONE_TEST_DB_CONNECTION` tanımlıysa onu, değilse `DRONE_DB_CONNECTION`'daki
sunucuda `dmm_tests` adlı veritabanını silip yeniden oluşturur; veritabanı adı `drone_mission_db` ise çalışmayı reddeder.

```powershell
dotnet run --project DroneMissionManager.Tests -c Release
```

Çıktının sonunda `SONUÇ: <başarılı> başarılı, <başarısız> başarısız` yazar; başarısızlıkta çıkış kodu 1'dir.

## 12. Güvenlik Notları

- Parolalar PBKDF2-SHA256 (210.000 tekrar, rastgele tuz) ile saklanır; düz parola veya özet ekranda, günlükte, denetim kaydında tutulmaz.
- Parola kuralı (`PasswordPolicy`): en az 10 karakter; büyük/küçük harf, rakam ve özel karakter.
- Hesap başına 5 hatalı denemede 5 dakika kilit (veritabanında saklanır; yönetici *Kilidi Aç* ile açabilir).
- *Şifremi Unuttum*: 6 haneli kod **10 dakika** geçerlidir, tek kullanımlıktır, 5 hatalı denemede iptal olur; yeni kod için 120 sn
  beklenir ve 15 dakikada en çok 3 kod istenebilir. Kodlar ve sayaçlar **yalnızca bellekte** tutulur (uygulama yeniden başlatılınca sıfırlanır).
- Önemli işlemler `AuditLog` tablosuna aynı veritabanı işlemi içinde yazılır.
- Geliştirici hata günlüğü: `%LOCALAPPDATA%\DroneMissionManager\logs` (parola ve kod içermez).

## 13. Bilinen Sınırlamalar

- Canlı GPS, telemetri veya İHA bağlantısı **yoktur**. Rota çizgisi planlanan kalkış → hedef doğrusudur.
- Görevde koordinat girilmemişse harita, konum metnindeki il/ilçe/mahalle merkezini gösterir.
- E-postayla parola sıfırlama yalnızca SMTP ortam değişkenleri tanımlıysa çalışır. *Şifremi Unuttum* penceresi,
  e-posta kayıtlı değilse bunu açıkça söyler (bilinçli tercih); bu, hesabın varlığını belli eder.
- Hazır (doğrulanmış) cevaplar yalnızca belirli soru kalıplarını tanır; 3B modelin yorumları kısa ve genel olabilir.
- DevExpress'in bazı yerleşik menü metinleri İngilizce görünebilir.
- Uçuş günlüğü CSV içe aktarması gerçek bir İHA telemetri dosyasıyla denenmedi.

## 14. Veri Kaynakları ve Yapay Zekâ Kullanımı

- Harita: © OpenStreetMap katkıcıları (ODbL) ve Natural Earth. Ayrıntı: `DroneMissionManager/Resources/README.md`.
- Geliştirme sürecinde yapay zekâ araçlarından (Claude) kod, test ve belge desteği alınmıştır; ilgili commit'lerde
  `Co-Authored-By` satırıyla belirtilmiştir.
