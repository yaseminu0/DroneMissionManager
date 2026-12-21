using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting.Preview;
using DevExpress.XtraReports.UI;
using DevExpress.XtraTab;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Printing;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Reports;

namespace DroneMissionManager.Pages
{
    // Rapor seçimi, XtraReports önizlemesi ve ham veri tablosu.
    public sealed class ReportsPage : XtraUserControl, ICommandPage, IThemeAware
    {
        private const string Output = "Çıktı";
        private const string Preview = "Önizleme";

        private readonly ComboBoxEdit selector = UiKit.CreateCombo();
        private readonly DocumentViewer viewer = new() { Dock = DockStyle.Fill, ShowPageMargins = false };
        private readonly XtraTabControl tabs = new() { Dock = DockStyle.Fill };
        private readonly GridControl grid;
        private readonly GridView view;
        private readonly TableLayoutPanel analysis = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        private PrintableReport? document;
        private DataSnapshot? snapshot;

        public ReportsPage()
        {
            Dock = DockStyle.Fill;
            BackColor = UiTheme.Navy900;
            Padding = new Padding(18, 12, 18, 16);

            Commands = new List<PageCommand>
            {
                new(Output, "Yazdır", AppIcons.Print, Print)
                    { Hint = "Yazıcı seçip raporu yazdırır.", CanExecute = HasDocument },
                new(Output, "PDF'e Aktar", AppIcons.Pdf, ExportPdf)
                    { Hint = "Önizlenen raporu PDF dosyası olarak kaydeder.", CanExecute = HasDocument },
                new(Output, "Excel'e Aktar", AppIcons.Excel, ExportExcel)
                    { Hint = "Rapor verisini Excel tablosu olarak kaydeder.", CanExecute = HasDocument },
                new(Output, "CSV'ye Aktar", AppIcons.Csv, () => UiKit.ExportCsv(grid!, document!.DisplayName))
                    { Hint = "Rapor verisini virgülle ayrılmış metin olarak kaydeder.", CanExecute = HasDocument },
                new(Preview, "Önceki Sayfa", AppIcons.Previous, () => MovePage(-1))
                    { CanExecute = () => CanPreview() && viewer.SelectedPageIndex > 0 },
                new(Preview, "Sonraki Sayfa", AppIcons.Next, () => MovePage(1))
                    { CanExecute = () => CanPreview() && viewer.SelectedPageIndex < document!.Pages.Count - 1 },
                new(Preview, "Yakınlaştır", AppIcons.ZoomIn, () => viewer.ZoomIn()) { CanExecute = CanPreview },
                new(Preview, "Uzaklaştır", AppIcons.ZoomOut, () => viewer.ZoomOut()) { CanExecute = CanPreview },
                new("Veri", "Yenile", AppIcons.Refresh, ShowReport)
                    { Hint = "Raporu güncel kayıtlarla yeniden oluşturur." }
            };

            (grid, view) = UiKit.CreateGrid(Array.Empty<ColumnSpec>());
            UiTheme.SetEmptyDetail(view, "Seçili raporda gösterilecek kayıt yok.");

            XtraTabPage previewTab = new() { Text = "Rapor Önizleme" };
            previewTab.Controls.Add(viewer);
            XtraTabPage dataTab = new() { Text = "Veri Tablosu" };
            dataTab.Controls.Add(grid);
            XtraTabPage analysisTab = new() { Text = "Analiz" };
            analysisTab.Controls.Add(analysis);
            tabs.TabPages.AddRange(new[] { previewTab, dataTab, analysisTab });

            selector.Location = new Point(0, 4);
            selector.Width = 300;
            UiTheme.ConfigureInput(selector);
            foreach (Report report in Report.All())
                selector.Properties.Items.Add(report);

            PanelControl toolbar = new()
            {
                Dock = DockStyle.Top,
                Height = 48,
                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
            };
            toolbar.Controls.Add(selector);

            Controls.Add(tabs);
            Controls.Add(toolbar);

            selector.SelectedIndexChanged += (sender, e) => ShowReport();
            tabs.SelectedPageChanged += (sender, e) =>
            {
                view.LayoutChanged();     // gizli sekmede ölçülemeyen sütunlar yeniden yerleşir
                view.BestFitColumns();
                NotifyCommands();
            };
            viewer.SelectedPageChanged += (sender, e) => NotifyCommands();
            Load += (sender, e) => selector.SelectedIndex = 0;
        }

        public IReadOnlyList<PageCommand> Commands { get; }
        public event EventHandler? CommandStateChanged;

        private bool HasDocument() => document != null;
        private bool CanPreview() => document != null && tabs.SelectedTabPageIndex == 0;
        private void NotifyCommands() => CommandStateChanged?.Invoke(this, EventArgs.Empty);

        private void ShowReport()
        {
            if (selector.SelectedItem is not Report report)
                return;

            try
            {
                DataSnapshot data = new SnapshotService().Load();

                grid.DataSource = null;
                UiKit.SetColumns(view, report.ColumnSpecs);
                grid.DataSource = report.BuildRows(data);
                view.BestFitColumns();

                PrintableReport next = new(report, data);
                next.CreateDocument();
                viewer.DocumentSource = next;
                document?.Dispose();
                document = next;
                snapshot = data;
                ShowAnalysis();
            }
            catch (Exception exception)
            {
                UiKit.ShowError(exception);
            }
            NotifyCommands();
        }

        void IThemeAware.ApplyTheme(bool dark)
        {
            BackColor = UiTheme.Workspace;
            ShowAnalysis();
        }

        // Grafikler seçili rapordan bağımsızdır; bütün kayıtları özetler.
        private void ShowAnalysis()
        {
            if (snapshot == null)
                return;

            analysis.SuspendLayout();
            foreach (Control old in analysis.Controls.Cast<Control>().ToList())
                old.Dispose();
            analysis.ColumnStyles.Clear();
            analysis.RowStyles.Clear();
            for (int i = 0; i < 2; i++)
            {
                analysis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                analysis.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            }

            var weekly = Trends.WeeklyMinutes(snapshot, 12, DateTime.Today);
            AddChart("Haftalık Uçuş Süresi", "Dakika · son 12 hafta", weekly.Any(point => point.Value > 0)
                ? DashboardCharts.WeeklyColumns(weekly, "dakika")
                : DashboardCharts.Empty("Son 12 haftada tamamlanan uçuş yok"));
            AddChart("İHA'lara Göre Uçuş Süresi", "Dakika · en yüksek 8",
                DashboardCharts.HorizontalBars(snapshot.Flights.Where(f => f.LandingTime.HasValue)
                    .GroupBy(f => f.Drone?.DisplayName ?? "-")
                    .Select(g => (g.Key, g.Sum(f => f.DurationMinutes)))
                    .OrderByDescending(item => item.Item2).Take(8).ToList(), "{V:0}"));
            AddChart("Olay Türleri", "Günlük kaydı sayısı",
                DashboardCharts.HorizontalBars(Statistics.CountByStatus(
                        snapshot.Logs.Select(log => log.EventType), DisplayText.EventTypes)
                    .OrderByDescending(item => item.Value)
                    .Select(item => (item.Key, (double)item.Value)).ToList(), "{V:0}"));
            AddChart("Görev Durumları", "Görev sayısı", DashboardCharts.MissionBars(Statistics.CountByStatus(
                snapshot.Missions.Select(m => m.Status), DisplayText.MissionStatuses)));
            analysis.ResumeLayout(true);
        }

        private void AddChart(string title, string note, Control chart) =>
            analysis.Controls.Add(new CardPanel(title, chart) { Note = note, Margin = new Padding(5) });

        private void MovePage(int step)
        {
            viewer.SelectedPageIndex += step;
            NotifyCommands();
        }

        private void Print()
        {
            try
            {
                using ReportPrintTool tool = new(document!);
                tool.PrintDialog(UserLookAndFeel.Default);
            }
            catch (Exception exception)
            {
                UiKit.ShowError(exception);
            }
        }

        private void ExportPdf() =>
            UiKit.SaveFile(document!.DisplayName, "pdf", "PDF dosyası", path => document.ExportToPdf(path));

        private void ExportExcel() => UiKit.Export(grid, document!.DisplayName);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                viewer.DocumentSource = null;
                document?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
