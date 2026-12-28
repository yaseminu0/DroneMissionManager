# Son Teslim ve Yayın Kontrol Listesi — DroneMissionManager

Öğrenci: Yasemin Ubeyd — 250541603 · YMH219 Nesne Tabanlı Programlama · Dönem Projesi (Bireysel)
Son kontrol: 29.12.2026 · `[x]` = doğrulandı, `[ ]` = yapılacak

## 1. Kod, derleme ve testler

- [x] Release derlemesi (uygulama + test projesi): 0 hata, 0 uyarı
- [x] Otomatik testler: 131 başarılı, 0 başarısız (11 bölüm; ayrı bir geçici test veritabanında)
- [x] Çözüm dosyası `DroneMissionManager.slnx` iki projeyi içerir (uygulama, testler)
- [x] Paketler: DevExpress.Win.Design 26.1.7, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.0, EF Core Design 10.0.0
- [x] Depoda `bin/`, `obj/`, `.vs/`, `*.user`, `nuget.config` veya DevExpress DLL'i yok

## 2. Güvenlik

- [x] Kaynak kodda, belgelerde, raporda ve ekran görüntülerinde gerçek parola, API anahtarı, SMTP bilgisi veya bağlantı dizesi yok
- [x] Gerçek veritabanı ve SMTP değerleri hiçbir dosyada ve Git geçmişinde geçmiyor (doğrudan değerle arandı)
- [x] Eski sabit yönetici parolası koddan kaldırıldı ve Git geçmişinin tamamından temizlendi (`git fsck` temiz)
- [x] Testlerdeki parolalar yalnızca test veritabanında kullanılıyor; gerçek hesapların hiçbiri bu değerleri kullanmıyor
- [x] Bağlantı bilgileri yalnızca ortam değişkenlerinden okunuyor (`DRONE_DB_CONNECTION`, `DRONE_SMTP_*`)
- [x] **Karar verildi:** Yazar e-postası değiştirilmedi (kullanıcının kararı); depo herkese açık olduğu için commit
      bilgilerinde görünür

## 3. Git durumu

- [x] `main` (2 commit), `feature/professional-ui`'nin atasıdır; birleştirme çakışmasız ileri sarma (fast-forward) olur
- [x] Toplam 25 commit; `checkpoint/pre-finalization-2026-12-28` etiketi temizlenmiş commit'i gösterir
- [x] Son sürüm commit edildi (`Finalize DroneMissionManager project for submission`)
- [x] `main`, `feature/professional-ui` ile aynı commit'e ileri sarıldı (yalnızca fast-forward)
- [ ] GitHub deposu ve `origin` remote'u yok

## 4. Depoya eklenecek / eklenmeyecek dosyalar

Eklenecek:

- [x] `.gitignore`, `DroneMissionManager.slnx`, `README.md`
- [x] `DroneMissionManager/` (kaynak kod, Migrations, Resources, App.config)
- [x] `DroneMissionManager.Tests/`
- [x] README görselleri `Final_Report/Screenshots/` içinden; eski arayüzü gösteren `docs/screenshots/` depodan kaldırıldı
- [ ] `Final_Report/` içinden: `DroneMissionManager_Proje_Sonuc_Raporu.docx`, `...pdf`, `Diagrams/`, `Screenshots/`,
      `Ornek_PDF_Ciktilari/` (rapordaki Tablo 5.1 bu klasörün teslimde olduğunu söyler)
- [ ] `FINAL_SUBMISSION_CHECKLIST.md` (isteğe bağlı)

Eklenmeyecek:

- [ ] `Final_Report/REPORT_STATUS.md` (iç çalışma notu; yerel veritabanı kullanıcı adını içerir)
- [ ] `PROJE_SOZLUGU_TR_AR.md` (kişisel çalışma sözlüğü, Arapça; isteğe bağlı)
- [ ] `docs/Turkce_Isimlendirme_Plani.md` (uygulanmamış bir plan; okuyanı yanıltabilir)
- [x] `bin/`, `obj/`, `.vs/`, `*.user`, `.env`, `appsettings*.json`, `*.pfx` (`.gitignore` ile dışarıda)
- [x] Yedekler (`DroneMissionManager-v2_git-backup_2026-12-28`), geçici çalışma klasörleri, Docker veritabanları,
      ortam değişkenleri: proje klasörünün dışında, depoya girmez
- [ ] `refs/agents/*` ve yerel etiket gönderilmeyecek: `git push --mirror` veya `git push --tags` kullanılmayacak

## 5. Rapor ve README

- [x] `Final_Report` içinde son DOCX ve PDF var (29.12.2026, 59 sayfa, 39 görsel, 12 tablo)
- [x] Rapordaki commit kimlikleri güncel; eski parola ve eski commit kimlikleri hiçbir dosyada yok
- [ ] Rapordaki GitHub bağlantısı yer tutucu; depo açıldıktan sonra eklenip DOCX/PDF yeniden üretilecek
- [x] README: amaç, özellikler, roller, teknolojiler, kurulum, ortam değişkenleri, veritabanı, raporlar, yapay zekâ,
      mimari/OOP, testler, güvenlik, sınırlamalar
- [x] README görselleri son arayüzü gösteriyor (`Final_Report/Screenshots`)
- [ ] İsteğe bağlı README önerileri: `git clone` adımı; `dotnet ef` için `dotnet tool install --global dotnet-ef`

## 6. Yayından önce verilecek kararlar

- [ ] Depo görünürlüğü: özel (private) mi, herkese açık (public) mı?
- [ ] Yazar e-postası: olduğu gibi mi kalacak, yoksa GitHub'ın `noreply` adresiyle mi değiştirilecek
      (bu, geçmişin yeniden yazılmasını gerektirir)? GitHub'da *Block command line pushes that expose my email*
      açıksa gönderim reddedilir.
- [ ] `Final_Report/` depoya girecek mi (öneri: evet, `REPORT_STATUS.md` hariç)?

## 7. Yayından sonra

- [ ] GitHub'da README, görseller ve rapor dosyaları açılıyor
- [ ] Depo başka bir klasöre `git clone` ile indirilip derleniyor
- [ ] Rapordaki GitHub bağlantısı eklendi, DOCX/PDF yeniden üretildi ve gönderildi
- [ ] Bilgisayardaki yedek klasörü saklanacak mı, silinecek mi karar verildi (eski parolayı içerir; paylaşılmamalı)
