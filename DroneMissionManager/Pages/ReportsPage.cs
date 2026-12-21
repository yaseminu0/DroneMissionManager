using DevExpress.XtraEditors;
using DroneMissionManager.Forms;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Reports;

namespace DroneMissionManager.Pages
{
    public sealed class ReportsPage : XtraUserControl
    {
        private readonly ComboBoxEdit selector = UiKit.CreateCombo();

        public ReportsPage()
        {
            Dock = DockStyle.Fill;
            BackColor = UiTheme.Navy900;
            Padding = new Padding(18, 12, 18, 16);

            var (grid, view) = UiKit.CreateGrid(Array.Empty<ColumnSpec>());

            selector.Width = 260;
            UiTheme.ConfigureInput(selector);
            selector.Properties.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            foreach (Report report in Report.All())
                selector.Properties.Items.Add(report);

            selector.SelectedIndexChanged += (sender, e) =>
            {
                if (selector.SelectedItem is not Report report)
                    return;

                try
                {
                    grid.DataSource = null;
                    UiKit.SetColumns(view, report.ColumnSpecs);
                    grid.DataSource = report.BuildRows(new SnapshotService().Load());
                    view.BestFitColumns();
                }
                catch (Exception exception)
                {
                    UiKit.ShowError(exception);
                }
            };

            FlowLayoutPanel toolbar = new()
            {
                Dock = DockStyle.Top,
                Height = 56,
                Padding = new Padding(8, 8, 8, 8),
                BackColor = UiTheme.SurfaceDarkElevated
            };
            toolbar.Controls.Add(selector);
            SimpleButton excel = UiKit.CreateButton("Excel'e Aktar", () => Export(grid, pdf: false));
            excel.Margin = new Padding(8, 0, 4, 0);
            excel.Appearance.BackColor = UiTheme.Green600;
            excel.Appearance.BorderColor = UiTheme.Green600;
            excel.Appearance.Options.UseBackColor = true;
            excel.Appearance.Options.UseBorderColor = true;
            SimpleButton pdf = UiKit.CreateButton("PDF'e Aktar", () => Export(grid, pdf: true));
            pdf.Margin = new Padding(4, 0, 0, 0);
            pdf.Appearance.BackColor = UiTheme.Blue600;
            pdf.Appearance.BorderColor = UiTheme.Blue600;
            pdf.Appearance.Options.UseBackColor = true;
            pdf.Appearance.Options.UseBorderColor = true;
            toolbar.Controls.Add(excel);
            toolbar.Controls.Add(pdf);

            Controls.Add(grid);
            Controls.Add(toolbar);
            Load += (sender, e) => selector.SelectedIndex = 0;
        }

        private void Export(DevExpress.XtraGrid.GridControl grid, bool pdf)
        {
            if (selector.SelectedItem is Report report)
                UiKit.Export(grid, report.Title, pdf);
        }
    }
}
