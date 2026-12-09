# Yapay Zekâ Destekli İHA Görev Planlama ve Uçuş Kayıt Yönetim Sistemi

`DroneMissionManager`, Nesne Tabanlı Programlama dersi için geliştirilmiş bir Windows masaüstü uygulamasıdır.
İHA envanterini, görevleri, uçuş kayıtlarını ve uçuş günlüklerini yönetir.
Gerçek bir hava aracını **kontrol etmez** ve uçuş simülasyonu yapmaz.

## Ekran Görüntüleri

![Kontrol Paneli](docs/screenshots/kontrol-paneli.png)
![İHA Yönetimi](docs/screenshots/iha-yonetimi.png)

## Özellikler

- Kontrol paneli: veritabanından hesaplanan göstergeler, durum grafikleri, son kayıtlar
- İHA, görev, uçuş ve günlük yönetimi (ekleme, listeleme, güncelleme, silme)
- Tablolarda arama ve sütun filtreleme
- Beş rapor, Excel ve PDF dışa aktarma
- Yapay zekâ asistanı (Ollama + Qwen 2.5 3B)
- Sistem durumu ve hakkında sayfaları

## Teknolojiler

C#, .NET 10, Windows Forms, DevExpress 26.1.7, PostgreSQL 16, Entity Framework Core, Npgsql, Ollama (Qwen 2.5 3B)

## Kurulum

Gereksinimler: Windows, Visual Studio 2026, .NET 10 SDK, lisanslı/deneme DevExpress WinForms 26.1.7
(DevExpress NuGet kaynağı tanımlı olmalı), PostgreSQL 16, Ollama.

1. PostgreSQL'de boş bir veritabanı oluşturun.
2. `DRONE_DB_CONNECTION` adlı kullanıcı ortam değişkenini tanımlayın.
   Biçim: `Host=localhost;Port=5432;Database=<veritabanı>;Username=<kullanıcı>;Password=<parola>`
   **Bu değeri hiçbir dosyaya yazmayın ve depoya eklemeyin.**
3. Yalnızca yeni kurulumda tabloları oluşturun:
   ```
   dotnet tool install --global dotnet-ef
   dotnet ef database update --project DroneMissionManager
   ```
4. Modeli indirin: `ollama pull qwen2.5:3b`
5. Visual Studio'da `DroneMissionManager.slnx` dosyasını açıp **F5** ile çalıştırın.

Ortam değişkenini tanımladıktan sonra Visual Studio'yu yeniden başlatın.

## Mimari

| Katman | Klasör | Görev |
|---|---|---|
| Sunum | `Forms`, `Pages` | DevExpress ekranları |
| İş mantığı | `Services` | İstatistik, rapor, yapay zekâ |
| Veri erişimi | `Repositories`, `Data`, `Migrations` | EF Core işlemleri |
| Model | `Models` | Varlıklar ve doğrulama |
| Ortak | `Common`, `Localization` | Hatalar ve Türkçe metinler |

## Nesne Tabanlı Programlama Kavramları

| Kavram | Örnek |
|---|---|
| Kapsülleme | `Drone` sınıfındaki gizli alanlar ve denetimli özellikler |
| Kalıtım | `Drone : EntityBase`, `DroneForm : CrudForm<Drone, DroneRow>` |
| Çok biçimlilik | `Validate()`, `Report.BuildRows()`, `IQuestionAnswerer` listesi |
| Soyut sınıf | `EntityBase`, `RepositoryBase<T>`, `CrudForm<,>`, `Report` |
| Arayüz | `IRepository<T>`, `IValidatable`, `IHealthCheck`, `IAssistantService` |
| Generic / koleksiyon | `RepositoryBase<T>`, `Choice<T>`, `List`, `Dictionary` |
| İstisna yönetimi | `DomainException` ve `ErrorMessages` |

## Yapay Zekâ Asistanı

Sayım, durum ve süre soruları modele sorulmaz; veritabanı kayıtlarından kodla hesaplanır.
Diğer sorularda kayıtların özeti yerel Qwen modeline gönderilir. Bu yanıtlar yorumdur ve doğrulanmalıdır.

## Bilinen Sınırlamalar

- DevExpress'in bazı yerleşik menü metinleri İngilizce görünebilir.
- Bir uçuş silindiğinde ona bağlı günlükler de silinir (onay penceresinde uyarılır).
- Hazır cevaplar yalnızca belirli soru kalıplarını tanır.

## Yapay Zekâ Kullanımı

Geliştirme sürecinde yapay zekâ araçlarından (Claude) kod ve belge desteği alınmıştır.
