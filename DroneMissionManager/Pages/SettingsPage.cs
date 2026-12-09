using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager.Pages
{
    public sealed class SettingsPage : PageBase
    {
        private readonly List<IHealthCheck> checks = new()
        {
            new DatabaseHealthCheck(),
            new OllamaServiceCheck(),
            new OllamaModelCheck()
        };

        private readonly GridControl grid = new() { Height = 220 };
        private readonly SimpleButton refreshButton = new() { Text = "Durumu Yenile", Height = 40 };

        public SettingsPage()
        {
            AddHeading("Sistem Durumu");

            GridView view = new(grid);
            grid.MainView = view;
            view.OptionsBehavior.Editable = false;
            view.OptionsView.ShowGroupPanel = false;
            view.Columns.AddVisible(nameof(HealthResult.Component), "Bileşen");
            view.Columns.AddVisible(nameof(HealthResult.Status), "Durum");
            view.Columns.AddVisible(nameof(HealthResult.Message), "Açıklama");

            AddBlock(grid);
            AddBlock(refreshButton);

            refreshButton.Click += async (sender, e) => await RefreshStatusAsync();
            Load += async (sender, e) => await RefreshStatusAsync();
        }

        private async Task RefreshStatusAsync()
        {
            refreshButton.Enabled = false;

            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
            HealthResult[] results = await Task.WhenAll(
                checks.Select(check => check.CheckAsync(timeout.Token)));

            // Kullanıcı beklerken başka sayfaya geçmiş olabilir.
            if (IsDisposed)
                return;

            grid.DataSource = results.ToList();
            refreshButton.Enabled = true;
        }
    }
}
