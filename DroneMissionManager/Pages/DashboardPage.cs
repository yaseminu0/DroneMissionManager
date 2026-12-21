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
            BackColor = UiTheme.Navy900;
            Padding = new Padding(18, 12, 18, 16);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
            Controls.Add(layout);

            FlowLayoutPanel actions = new()
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, 2, 0, 6),
                BackColor = UiTheme.Navy900
            };
            foreach (string page in new[]
                     { "İHA Yönetimi", "Görev Yönetimi", "Uçuş Kayıtları", "Yapay Zekâ Asistanı" })
            {
                // Sayfa, tıklama olayı bittikten sonra değiştirilir.
                SimpleButton action = UiKit.CreateButton(page, () => BeginInvoke(() => navigate(page)));
                action.Height = 34;
                action.Width = 158;
                action.Margin = new Padding(0, 0, 8, 0);
                action.Appearance.BackColor = UiTheme.SurfaceDarkElevated;
                action.Appearance.ForeColor = UiTheme.TextPrimaryDark;
                action.Appearance.BorderColor = UiTheme.BorderDark;
                action.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                action.Appearance.Options.UseBackColor = true;
                action.Appearance.Options.UseForeColor = true;
                action.Appearance.Options.UseBorderColor = true;
                action.Appearance.Options.UseFont = true;
                action.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple;
                actions.Controls.Add(action);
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
                controls[i].Margin = new Padding(i == 0 ? 0 : 5, 5, i == controls.Length - 1 ? 0 : 5, 5);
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
            label.Appearance.Font = new Font("Segoe UI", 21, FontStyle.Bold);
            label.Appearance.ForeColor = UiTheme.TextPrimaryDark;
            label.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            label.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            label.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            label.Appearance.Options.UseFont = true;
            label.Appearance.Options.UseForeColor = true;
            label.Appearance.Options.UseTextOptions = true;

            GroupControl card = new()
            {
                Text = title,
                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple
            };
            card.Appearance.BackColor = UiTheme.SurfaceDarkElevated;
            card.Appearance.ForeColor = UiTheme.TextSecondaryDark;
            card.Appearance.BorderColor = UiTheme.BorderDark;
            card.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            card.Appearance.Options.UseBackColor = true;
            card.Appearance.Options.UseForeColor = true;
            card.Appearance.Options.UseBorderColor = true;
            card.Appearance.Options.UseFont = true;
            card.Controls.Add(label);
            return card;
        }

        private static Control Chart(string title, Dictionary<string, int> values)
        {
            if (values.Count == 0)
                return EmptyPanel(title, "Henüz kayıt yok");

            Series series = new(title, ViewType.Bar);
            foreach (var (name, count) in values)
                series.Points.Add(new SeriesPoint(name, count));
            series.LabelsVisibility = DefaultBoolean.True;
            series.Label.TextPattern = "{V:0}";

            ChartControl chart = new();
            chart.Series.Add(series);
            chart.BackColor = UiTheme.SurfaceDarkElevated;
            chart.AppearanceName = "Gray";
            chart.BorderOptions.Visibility = DefaultBoolean.False;
            chart.Titles.Add(new ChartTitle
            {
                Text = title,
                TextColor = UiTheme.TextPrimaryDark,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Dock = ChartTitleDockStyle.Top,
                Indent = 8
            });
            chart.Legend.Visibility = DefaultBoolean.False;

            if (chart.Diagram is XYDiagram diagram)
            {
                diagram.AxisX.Label.TextColor = UiTheme.TextSecondaryDark;
                diagram.AxisX.Label.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
                diagram.AxisY.Label.TextColor = UiTheme.TextSecondaryDark;
                diagram.AxisY.Label.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
                diagram.AxisY.Label.TextPattern = "{V:0}";
                diagram.AxisY.WholeRange.Auto = false;
                diagram.AxisY.WholeRange.MinValue = 0d;
                diagram.AxisY.WholeRange.MaxValue = (double)Math.Max(1, values.Values.Max());
                diagram.AxisX.GridLines.Visible = false;
                diagram.AxisY.GridLines.Visible = true;
                diagram.AxisY.GridLines.Color = UiTheme.BorderDark;
            }

            return chart;
        }

        private static GroupControl Recent(string title, object rows, params ColumnSpec[] columns)
        {
            var (grid, view) = UiKit.CreateGrid(columns, searchable: false);
            view.OptionsView.ShowIndicator = false;
            view.RowHeight = 34;
            view.ColumnPanelRowHeight = 38;
            grid.DataSource = rows;

            GroupControl group = new()
            {
                Text = title,
                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple
            };
            group.Appearance.BackColor = UiTheme.SurfaceDarkElevated;
            group.Appearance.ForeColor = UiTheme.TextPrimaryDark;
            group.Appearance.BorderColor = UiTheme.BorderDark;
            group.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            group.Appearance.Options.UseBackColor = true;
            group.Appearance.Options.UseForeColor = true;
            group.Appearance.Options.UseBorderColor = true;
            group.Appearance.Options.UseFont = true;
            group.Controls.Add(grid);
            return group;
        }

        private static GroupControl EmptyPanel(string title, string message)
        {
            LabelControl label = new()
            {
                Text = message,
                Dock = DockStyle.Fill,
                AutoSizeMode = LabelAutoSizeMode.None
            };
            label.Appearance.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            label.Appearance.ForeColor = UiTheme.TextSecondaryDark;
            label.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            label.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            label.Appearance.Options.UseFont = true;
            label.Appearance.Options.UseForeColor = true;
            label.Appearance.Options.UseTextOptions = true;

            GroupControl panel = new()
            {
                Text = title,
                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple
            };
            panel.Appearance.BackColor = UiTheme.SurfaceDarkElevated;
            panel.Appearance.ForeColor = UiTheme.TextPrimaryDark;
            panel.Appearance.BorderColor = UiTheme.BorderDark;
            panel.Appearance.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            panel.Appearance.Options.UseBackColor = true;
            panel.Appearance.Options.UseForeColor = true;
            panel.Appearance.Options.UseBorderColor = true;
            panel.Appearance.Options.UseFont = true;
            panel.Controls.Add(label);
            return panel;
        }
    }
}
