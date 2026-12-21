using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DroneMissionManager.Forms;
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

        private readonly GridControl grid = new() { Dock = DockStyle.Fill };
        private readonly SimpleButton refreshButton = new()
        {
            Text = "Durumu Yenile",
            Height = 38,
            Width = 180,
            ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple
        };

        public SettingsPage()
        {
            BackColor = UiTheme.Navy900;
            Padding = new Padding(18, 12, 18, 16);
            AutoScroll = false;

            GridView view = new(grid);
            grid.MainView = view;
            grid.BackColor = UiTheme.SurfaceDarkElevated;
            view.OptionsBehavior.Editable = false;
            view.OptionsView.ShowGroupPanel = false;
            UiTheme.ConfigureGrid(view);
            view.Columns.AddVisible(nameof(HealthResult.Component), "Bileşen");
            view.Columns.AddVisible(nameof(HealthResult.Status), "Durum");
            view.Columns.AddVisible(nameof(HealthResult.Message), "Açıklama");
            view.RowHeight = 48;
            view.ColumnPanelRowHeight = 44;

            PanelControl card = new()
            {
                Dock = DockStyle.Fill,
                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple,
                Padding = new Padding(12)
            };
            card.Appearance.BackColor = UiTheme.SurfaceDarkElevated;
            card.Appearance.BorderColor = UiTheme.BorderDark;
            card.Appearance.Options.UseBackColor = true;
            card.Appearance.Options.UseBorderColor = true;
            card.Controls.Add(grid);

            PanelControl toolbar = new()
            {
                Dock = DockStyle.Top,
                Height = 86,
                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
            };
            toolbar.Appearance.BackColor = UiTheme.Navy900;
            toolbar.Appearance.Options.UseBackColor = true;

            LabelControl title = new()
            {
                Text = "Sistem Durumu",
                Location = new Point(4, 8),
                AutoSizeMode = LabelAutoSizeMode.None,
                Size = new Size(280, 28)
            };
            UiTheme.ConfigureLabel(title, 16F, FontStyle.Bold, UiTheme.TextPrimaryDark);

            refreshButton.Location = new Point(4, 42);
            refreshButton.Height = 38;
            refreshButton.AutoSize = false;
            refreshButton.Appearance.BackColor = UiTheme.Blue600;
            refreshButton.Appearance.ForeColor = UiTheme.TextPrimaryDark;
            refreshButton.Appearance.BorderColor = UiTheme.Blue600;
            refreshButton.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            refreshButton.Appearance.Options.UseBackColor = true;
            refreshButton.Appearance.Options.UseForeColor = true;
            refreshButton.Appearance.Options.UseBorderColor = true;
            refreshButton.Appearance.Options.UseFont = true;
            toolbar.Controls.Add(title);
            toolbar.Controls.Add(refreshButton);

            Controls.Add(card);
            Controls.Add(toolbar);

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
