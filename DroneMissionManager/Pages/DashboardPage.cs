using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages
{
    // Tüm rakamlar ve grafikler PostgreSQL kayıtlarından hesaplanır.
    public sealed class DashboardPage : XtraUserControl
    {
        private readonly TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };

        public DashboardPage(Action<string> navigate)
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(12);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 95));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            Controls.Add(layout);

            FlowLayoutPanel actions = new() { Dock = DockStyle.Fill };
            foreach (string page in new[]
                     { "İHA Yönetimi", "Görev Yönetimi", "Uçuş Kayıtları", "Yapay Zekâ Asistanı" })
            {
                // Sayfa, tıklama olayı bittikten sonra değiştirilir.
                actions.Controls.Add(UiKit.CreateButton(page, () => BeginInvoke(() => navigate(page))));
            }
            layout.Controls.Add(actions, 0, 0);

            Load += (sender, e) => LoadData();
        }

        private void LoadData()
        {
            try
            {
                DataSnapshot data = new SnapshotService().Load();

                layout.Controls.Add(CreateRow(
                    Card("Toplam İHA", data.Drones.Count),
                    Card("Aktif İHA", Statistics.ActiveDrones(data)),
                    Card("Toplam Görev", data.Missions.Count),
                    Card("Tamamlanan", Statistics.MissionsWithStatus(data, "Completed")),
                    Card("Bekleyen", Statistics.MissionsWithStatus(data, "Planned")),
                    Card("Uçuş Kaydı", data.Flights.Count),
                    Card("Toplam Süre", DisplayText.Duration(Statistics.TotalFlightMinutes(data)))), 0, 1);

                layout.Controls.Add(CreateRow(
                    Chart("Görev Durumları", Statistics.CountByStatus(
                        data.Missions.Select(m => m.Status), DisplayText.MissionStatuses)),
                    Chart("İHA Durumları", Statistics.CountByStatus(
                        data.Drones.Select(d => d.Status), DisplayText.DroneStatuses))), 0, 2);

                layout.Controls.Add(CreateRow(
                    Recent("Son Görevler", data.Missions.OrderByDescending(m => m.Id).Take(5)
                        .Select(MissionRow.From).ToList(),
                        new ColumnSpec(nameof(MissionRow.Name), "Görev"),
                        new ColumnSpec(nameof(MissionRow.Status), "Durum")),
                    Recent("Son Uçuşlar", data.Flights.OrderByDescending(f => f.TakeoffTime).Take(5)
                        .Select(FlightRow.From).ToList(),
                        new ColumnSpec(nameof(FlightRow.Drone), "İHA"),
                        new ColumnSpec(nameof(FlightRow.Takeoff), "Kalkış", true)),
                    Recent("Son Günlükler", data.Logs.OrderByDescending(l => l.RecordedAt).Take(5)
                        .Select(LogRow.From).ToList(),
                        new ColumnSpec(nameof(LogRow.EventType), "Tür"),
                        new ColumnSpec(nameof(LogRow.Message), "Açıklama"))), 0, 3);
            }
            catch (Exception exception)
            {
                UiKit.ShowError(exception);
            }
        }

        // Verilen kontrolleri eşit genişlikte yan yana dizer.
        private static TableLayoutPanel CreateRow(params Control[] controls)
        {
            TableLayoutPanel row = new() { Dock = DockStyle.Fill, ColumnCount = controls.Length, RowCount = 1 };
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            for (int i = 0; i < controls.Length; i++)
            {
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / controls.Length));
                controls[i].Dock = DockStyle.Fill;
                row.Controls.Add(controls[i], i, 0);
            }

            return row;
        }

        private static GroupControl Card(string title, object value)
        {
            LabelControl label = new()
            {
                Text = value.ToString() ?? "",
                Dock = DockStyle.Fill,
                AutoSizeMode = LabelAutoSizeMode.None
            };
            label.Appearance.Font = new Font("Segoe UI", 15, FontStyle.Bold);
            label.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            label.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            label.Appearance.Options.UseFont = true;
            label.Appearance.Options.UseTextOptions = true;

            GroupControl card = new() { Text = title };
            card.Controls.Add(label);
            return card;
        }

        private static Control Chart(string title, Dictionary<string, int> values)
        {
            if (values.Count == 0)
                return Card(title, "Henüz kayıt yok");

            Series series = new(title, ViewType.Bar);
            foreach (var (name, count) in values)
                series.Points.Add(new SeriesPoint(name, count));
            series.LabelsVisibility = DefaultBoolean.True;

            ChartControl chart = new();
            chart.Series.Add(series);
            chart.Titles.Add(new ChartTitle { Text = title });
            chart.Legend.Visibility = DefaultBoolean.False;
            return chart;
        }

        private static GroupControl Recent(string title, object rows, params ColumnSpec[] columns)
        {
            var (grid, view) = UiKit.CreateGrid(columns, searchable: false);
            view.OptionsView.ShowIndicator = false;
            grid.DataSource = rows;

            GroupControl group = new() { Text = title };
            group.Controls.Add(grid);
            return group;
        }
    }
}
