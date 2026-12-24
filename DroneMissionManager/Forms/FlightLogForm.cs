using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Tile;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Reports;

namespace DroneMissionManager.Forms
{
    // Uçuş günlükleri: zaman çizelgesi ve tablo aynı kayıtların iki görünümüdür.
    public class FlightLogForm : CrudForm<FlightLog, LogRow>
    {
        private readonly ComboBoxEdit flight = UiKit.CreateCombo();
        private readonly ComboBoxEdit eventType = UiKit.CreateCombo(DisplayText.EventTypes);
        private readonly DateEdit recordedAt = UiKit.CreateDateTime();
        private readonly MemoEdit message = new();
        private readonly TextEdit altitude = new();
        private readonly TextEdit speed = new();
        private readonly TextEdit battery = new();
        private readonly TextEdit latitude = new();
        private readonly TextEdit longitude = new();
        private readonly FlightLogRepository logs = new();
        private readonly TileView timeline;

        public FlightLogForm() : base(new FlightLogRepository())
        {
            const string Log = "Olay Bilgileri";
            AddField(Log, "Uçuş", flight);
            AddField(Log, "Olay Türü", eventType);
            AddField(Log, "Kayıt Tarihi", recordedAt);
            AddField(Log, "Açıklama", message);

            // Ölçümler isteğe bağlıdır: yalnızca gerçekten kaydedilmiş değerler girilir.
            const string Measure = "Ölçümler (isteğe bağlı)";
            altitude.Properties.NullValuePrompt = "metre · boş = ölçüm yok";
            speed.Properties.NullValuePrompt = "m/s";
            battery.Properties.NullValuePrompt = "%";
            latitude.Properties.NullValuePrompt = "örn. 38,67431";
            longitude.Properties.NullValuePrompt = "örn. 39,22264";
            AddField(Measure, "İrtifa (m)", altitude);
            AddField(Measure, "Hız (m/s)", speed);
            AddField(Measure, "Batarya (%)", battery);
            AddField(Measure, "Enlem", latitude);
            AddField(Measure, "Boylam", longitude);

            AddCommand(new("Veri", "CSV İçe Aktar", AppIcons.Csv, ImportCsv)
            {
                Hint = "Formda seçili uçuşa ait kayıt dosyasını (CSV) doğrulayıp toplu olarak ekler. Hatalı satır varsa hiçbir şey eklenmez.",
                CanExecute = () => CanEdit
            });

            AddCommand(new("Görünüm", "Zaman Çizelgesi", AppIcons.Timeline, () => ShowView(chronological: true))
                { Hint = "Olayları oluş sırasıyla gösterir." });
            AddCommand(new("Görünüm", "Tablo", AppIcons.Table, () => ShowView(chronological: false))
                { Hint = "Olayları sıralanabilir ve aranabilir tablo olarak gösterir." });
            Build();

            timeline = LogCards.CreateTimeline(Grid);
            AttachView(timeline);
            Grid.MainView = timeline;
        }

        protected override EntityText Info => new("Günlük Kaydı",
            "Uçuş, olay türü ve açıklama zorunludur. İrtifa, hız, batarya ve konum yalnızca gerçekten ölçüldüyse girilir.\n\n" +
            "Kayıtlar elle girilir veya uçuş kaydı dosyasından (CSV) aktarılır; İHA'ya canlı bağlantı yoktur.",
            AppIcons.FlightLog, "Ayrıntıları görmek için bir olaya tıklayın.");

        protected override AppArea Area => AppArea.FlightLogs;
        protected override Report ExportReport => new FlightLogReport();

        protected override IEnumerable<FilterPill<LogRow>> Pills => new[] { "Information", "Warning", "Error" }
            .Select(code => DisplayText.EventTypes[code])
            .Select(name => new FilterPill<LogRow>(name, row => row.EventType == name, StatusStyle.KindOf(name)));

        protected override FilterSpec? Filter => new("Olay türü", nameof(LogRow.EventType),
            DisplayText.EventTypes.Values, nameof(LogRow.RecordedAt));

        protected override RecordDetail Describe(FlightLog log)
        {
            LogRow row = LogRow.From(log);
            return new(row.Message, $"Uçuş #{row.FlightId}", row.EventType, new[]
            {
                ("Tarih", $"{row.RecordedAt:dd.MM.yyyy HH:mm}"), ("İHA", row.Drone), ("Kaynak", row.Source),
                ("İrtifa", row.Altitude is double a ? $"{a:0.#} m" : "Ölçüm yok"),
                ("Hız", row.Speed is double s ? $"{s:0.#} m/s" : "Ölçüm yok"),
                ("Batarya", row.Battery is double b ? $"%{b:0}" : "Ölçüm yok"),
                ("Konum", row.Position.Length > 0 ? row.Position : "Kayıtlı değil"),
                ("Kayıt No", $"{row.Id}")
            });
        }

        protected override void OnThemeChanged() => LogCards.ApplyTheme(timeline);

        private void ShowView(bool chronological)
        {
            Grid.MainView = chronological ? timeline : View;
            ClearSelection();
        }

        protected override IEnumerable<ColumnSpec> ColumnSpecs => Columns.Logs;
        protected override LogRow ToRow(FlightLog entity) => LogRow.From(entity);

        private List<Flight> flights = new();

        protected override void PrepareChoices() => flights = new FlightRepository().GetAll();

        protected override void LoadChoices() =>
            UiKit.Fill(flight, flights
                .OrderByDescending(f => f.Id)
                .Select(f => new Choice<int>(f.Id, f.DisplayName)));

        protected override FlightLog ReadInputs() => new()
        {
            FlightId = UiKit.Selected<int>(flight),
            EventType = UiKit.Selected<string>(eventType) ?? "",
            Message = message.Text.Trim(),
            RecordedAt = DateTime.SpecifyKind(
                UiKit.ReadDate(recordedAt) ?? DateTime.Now, DateTimeKind.Local).ToUniversalTime(),
            AltitudeMeters = Number(altitude, "İrtifa"),
            SpeedMps = Number(speed, "Hız"),
            BatteryPercent = Number(battery, "Batarya"),
            Latitude = Number(latitude, "Enlem"),
            Longitude = Number(longitude, "Boylam"),
            Source = Selected?.Source ?? "Manual"
        };

        private static double? Number(TextEdit edit, string name)
        {
            string text = edit.Text.Trim().Replace(',', '.');
            if (text.Length == 0)
                return null;
            return double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value)
                ? value
                : throw new InputValidationException($"{name} sayı olmalıdır.");
        }

        private static string Show(double? value) =>
            value?.ToString("0.######", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) ?? "";

        // CSV içe aktarma: dosya önce bütünüyle doğrulanır, özet gösterilir, onaydan sonra tek işlemde eklenir.
        private void ImportCsv()
        {
            int flightId = UiKit.Selected<int>(flight);
            if (flightId <= 0)
            {
                UiKit.ShowWarning("Önce formdaki Uçuş alanından dosyanın ait olduğu uçuşu seçin.");
                return;
            }
            using OpenFileDialog dialog = new()
            {
                Title = "Uçuş kaydı dosyası (CSV)",
                Filter = "CSV dosyası (*.csv)|*.csv|Metin dosyası (*.txt)|*.txt"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;
            try
            {
                if (new FileInfo(dialog.FileName).Length > 20 * 1024 * 1024)
                    throw new InputValidationException("Dosya 20 MB'tan büyük olamaz.");
                ImportResult result = new FlightLogImport().Parse(File.ReadAllText(dialog.FileName), flightId);
                if (!result.IsValid)
                {
                    UiKit.ShowWarning($"Dosya aktarılmadı ({result.Rows} satır okundu).\n\n" +
                        string.Join("\n", result.Errors.DefaultIfEmpty("Aktarılacak satır bulunamadı.")));
                    return;
                }
                int positions = result.Logs.Count(l => l.HasPosition);
                if (!UiKit.ConfirmWarning("CSV İçe Aktarma", $"{result.Logs.Count} günlük satırı {Flight.FormatNumber(flightId)} uçuşuna eklensin mi?\n\n" +
                                   $"Konum içeren: {positions} · İrtifa içeren: {result.Logs.Count(l => l.AltitudeMeters.HasValue)}\n" +
                                   $"Zaman aralığı: {result.Logs.Min(l => l.RecordedAt).ToLocalTime():dd.MM.yyyy HH:mm:ss} - {result.Logs.Max(l => l.RecordedAt).ToLocalTime():HH:mm:ss}"))
                    return;
                int added = logs.AddRange(result.Logs);
                Reload();
                UiKit.Notify($"{added} günlük satırı aktarıldı.");
                UiKit.RaiseDataChanged();
            }
            catch (Exception exception)
            {
                UiKit.ShowError(exception);
            }
        }

        protected override void ShowInputs(FlightLog log)
        {
            UiKit.Select(flight, log.FlightId);
            UiKit.Select(eventType, log.EventType);
            recordedAt.EditValue = log.RecordedAt.ToLocalTime();
            message.Text = log.Message;
            altitude.Text = Show(log.AltitudeMeters);
            speed.Text = Show(log.SpeedMps);
            battery.Text = Show(log.BatteryPercent);
            latitude.Text = Show(log.Latitude);
            longitude.Text = Show(log.Longitude);
        }

        protected override void ClearInputs()
        {
            flight.SelectedIndex = -1;
            eventType.SelectedIndex = -1;
            recordedAt.EditValue = DateTime.Now;
            message.Text = "";
            altitude.Text = speed.Text = battery.Text = latitude.Text = longitude.Text = "";
        }
    }
}
