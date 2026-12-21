using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages
{
    // İHA, görev, uçuş ve günlüklerde tek kutudan arama.
    public sealed class SearchPage : XtraUserControl, IThemeAware
    {
        private readonly ButtonEdit input = new() { Dock = DockStyle.Fill };
        private readonly CardPanel results;
        private readonly DevExpress.XtraGrid.GridControl grid;
        private readonly DevExpress.XtraGrid.Views.Grid.GridView view;
        private readonly Control empty;
        private readonly LabelControl emptyText;
        private readonly System.Windows.Forms.Timer delay = new() { Interval = 250 };
        private readonly string initialText;
        private DataSnapshot? data;

        public SearchPage(string text, Action<string, int?> navigate)
        {
            initialText = text;
            Dock = DockStyle.Fill;
            Padding = new Padding(16, 10, 16, 12);

            input.Properties.NullValuePrompt = "Ara... (model, seri no, görev, konum, not veya olay)";
            input.Properties.Buttons.Clear();
            input.Properties.Buttons.Add(new DevExpress.XtraEditors.Controls.EditorButton(
                DevExpress.XtraEditors.Controls.ButtonPredefines.Glyph) { IsLeft = true, Enabled = false });
            input.Properties.Buttons.Add(new DevExpress.XtraEditors.Controls.EditorButton(
                DevExpress.XtraEditors.Controls.ButtonPredefines.Clear) { ToolTip = "Temizle", Visible = false });
            input.ButtonClick += (sender, e) =>
            {
                if (e.Button.Kind == DevExpress.XtraEditors.Controls.ButtonPredefines.Clear)
                {
                    input.Text = "";
                    input.Focus();
                }
            };
            UiTheme.ConfigureInput(input);
            input.Properties.Buttons[0].ImageOptions.SvgImage = AppIcons.Get(AppIcons.Search);
            input.Font = AppFonts.Body(12F);
            CardPanel searchCard = new("", input) { Dock = DockStyle.Top, Height = 64 };
            Panel gap = new() { Dock = DockStyle.Top, Height = 10 };

            (grid, view) = UiKit.CreateGrid(new[]
            {
                new ColumnSpec(nameof(SearchResult.Type), "Tür"),
                new ColumnSpec(nameof(SearchResult.Title), "Kayıt"),
                new ColumnSpec(nameof(SearchResult.Detail), "Ayrıntı"),
                new ColumnSpec(nameof(SearchResult.Status), "Durum")
            }, searchable: false);
            view.Columns[nameof(SearchResult.Type)].MaxWidth = 90;
            view.Columns[nameof(SearchResult.Status)].Width = 90;
            view.Columns[nameof(SearchResult.Detail)].Width = 260;
            // Sonuçlar türe göre gruplanır: İHA, Görev, Uçuş, Günlük.
            view.Columns[nameof(SearchResult.Type)].GroupIndex = 0;
            view.GroupFormat = "{1}  {2}";
            view.GroupSummary.Add(DevExpress.Data.SummaryItemType.Count, nameof(SearchResult.Title), null, "· {0} kayıt");
            view.OptionsBehavior.AutoExpandAllGroups = true;
            view.OptionsView.ShowGroupedColumns = false;
            view.GroupRowHeight = UiKit.Scale(34);
            view.Appearance.GroupRow.Font = AppFonts.Body(10.5F, FontStyle.Bold);
            view.Appearance.GroupRow.Options.UseFont = true;
            // Tek tıklama kaydı kendi sayfasında açar; satırın üzerinde el imleci görünür.
            view.RowClick += (sender, e) =>
            {
                if (e.Button == MouseButtons.Left && view.GetRow(e.RowHandle) is SearchResult row)
                    navigate(row.Page, row.Id);
            };
            view.MouseMove += (sender, e) =>
            {
                var hit = view.CalcHitInfo(e.Location);
                grid.Cursor = hit.InDataRow && view.GetRow(hit.RowHandle) is SearchResult ? Cursors.Hand : Cursors.Default;
            };

            empty = DashboardCharts.Empty("");
            emptyText = (LabelControl)empty;
            results = new CardPanel("Sonuçlar", grid) { Note = "Kaydı açmak için satıra tıklayın" };
            results.Controls.Add(empty);

            Controls.Add(results);
            Controls.Add(gap);
            Controls.Add(searchCard);

            input.EditValueChanged += (sender, e) =>
            {
                input.Properties.Buttons[1].Visible = input.Text.Length > 0;
                delay.Stop();
                delay.Start();
            };
            delay.Tick += (sender, e) => { delay.Stop(); Search(); };
            Load += (sender, e) =>
            {
                BackColor = UiTheme.Workspace;
                input.Text = initialText;
                Search();
                input.Focus();
            };
        }

        void IThemeAware.ApplyTheme(bool dark)
        {
            BackColor = UiTheme.Workspace;
            input.Properties.Buttons[0].ImageOptions.SvgImage = AppIcons.Get(AppIcons.Search);
        }

        private void Search()
        {
            try
            {
                data ??= new SnapshotService().Load();
                List<SearchResult> found = SearchService.Find(data, input.Text);
                grid.DataSource = found;
                view.ExpandAllGroups();
                results.Title = found.Count == 0 ? "Sonuçlar" : $"Sonuçlar ({found.Count})";
                emptyText.Text = string.IsNullOrWhiteSpace(input.Text)
                    ? "Aramaya başlamak için yukarıya yazın"
                    : $"\"{input.Text.Trim()}\" için kayıt bulunamadı";
                grid.Visible = found.Count > 0;
                empty.Visible = found.Count == 0;
            }
            catch (Exception exception)
            {
                emptyText.Text = ErrorMessages.From(exception);
                grid.Visible = false;
                empty.Visible = true;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                delay.Dispose();
            base.Dispose(disposing);
        }
    }
}
