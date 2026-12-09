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
            Padding = new Padding(12);

            var (grid, view) = UiKit.CreateGrid(Array.Empty<ColumnSpec>());

            selector.Width = 260;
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

            FlowLayoutPanel toolbar = new() { Dock = DockStyle.Top, Height = 48 };
            toolbar.Controls.Add(selector);
            toolbar.Controls.Add(UiKit.CreateButton("Excel'e Aktar", () => Export(grid, pdf: false)));
            toolbar.Controls.Add(UiKit.CreateButton("PDF'e Aktar", () => Export(grid, pdf: true)));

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
