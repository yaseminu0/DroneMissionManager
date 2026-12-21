using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraGrid.Views.Tile;
using DevExpress.XtraLayout;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms;

// Arama sonucundan veya bildirimden gelindiğinde ilgili kaydı seçebilen sayfa.
public interface IRecordPage
{
    void SelectRecord(int id);
}

// Kayıt penceresinin ve boş ayrıntı panelinin metinleri.
public sealed record EntityText(string Name, string Hint, string Image, string EmptyHint);

// Şablon metot: listeleme/ekleme/güncelleme/silme akışı burada, alanlar alt sınıflarda.
public abstract class CrudForm<TEntity, TRow> : XtraForm, ICommandPage, IRecordPage, IThemeAware
    where TEntity : EntityBase
    where TRow : class, IRow
{
    private const string Records = "Kayıt İşlemleri";
    private const int MinimumWidthForDetails = 1000;

    private readonly IRepository<TEntity> repository;
    private readonly LayoutControl editor = new();
    private readonly List<PageCommand> commands = new();
    private readonly PageCommand editCommand;
    private readonly PageCommand deleteCommand;
    private DetailPanel details = null!;
    private TEntity? selected;
    private bool loading;

    protected CrudForm(IRepository<TEntity> repository)
    {
        this.repository = repository;
        editCommand = new(Records, "Düzenle", AppIcons.Edit, () => OpenEditor(isNew: false))
            { Hint = "Seçili kaydı düzenler. Kayda çift tıklamak da aynı işi yapar.", CanExecute = HasSelection };
        deleteCommand = new(Records, "Sil", AppIcons.Delete, DeleteSelected)
            { Hint = "Seçili kaydı onay alarak siler.", CanExecute = HasSelection };

        AddCommand(new(Records, "Yeni Kayıt", AppIcons.Add, () => OpenEditor(isNew: true))
            { Hint = "Boş bir kayıt penceresi açar." });
        AddCommand(editCommand);
        AddCommand(deleteCommand);
        AddCommand(new(Records, "Seçimi Kaldır", AppIcons.Clear, ClearSelection)
            { Hint = "Listedeki seçimi kaldırır.", CanExecute = HasSelection });
        AddCommand(new("Veri", "Yenile", AppIcons.Refresh, () => Reload())
            { Hint = "Kayıtları veritabanından yeniden okur." });
    }

    public IReadOnlyList<PageCommand> Commands => commands;
    public event EventHandler? CommandStateChanged;

    protected GridControl Grid { get; private set; } = null!;
    protected GridView View { get; private set; } = null!;
    protected IReadOnlyList<TEntity> Entities { get; private set; } = Array.Empty<TEntity>();

    protected abstract EntityText Info { get; }
    protected abstract IEnumerable<ColumnSpec> ColumnSpecs { get; }
    protected abstract TRow ToRow(TEntity entity);
    protected abstract TEntity ReadInputs();          // formdan nesne üretir
    protected abstract void ShowInputs(TEntity entity);
    protected abstract void ClearInputs();
    protected abstract RecordDetail Describe(TEntity entity);

    protected virtual int EditorHeight => 520;
    protected virtual FilterSpec? Filter => null;
    protected virtual void LoadChoices() { }
    protected virtual void OnEntitiesLoaded() { }
    protected virtual void OnSelected(TEntity? entity) { }
    protected virtual void OnThemeChanged() { }
    protected virtual bool ConfirmSave(TEntity entity) => true;
    protected virtual string DeleteQuestion(TEntity entity) =>
        $"\"{entity.DisplayName}\" kaydı silinsin mi?";

    // Alt sınıf listeyi başka bir görünümle (ör. harita) birleştirebilir.
    protected virtual Control BuildWorkspace(Control list) => list;

    protected void AddCommand(PageCommand command) => commands.Add(command);

    protected void AddField(string caption, Control control)
    {
        LayoutControlItem item = editor.AddItem(caption, control);
        item.TextLocation = Locations.Top;
        item.Padding = new DevExpress.XtraLayout.Utils.Padding(6, 6, 5, 7);
        if (control is MemoEdit memo)
        {
            memo.Properties.ScrollBars = ScrollBars.None;
            item.SizeConstraintsType = SizeConstraintsType.Custom;
            item.MinSize = new Size(100, 100);
            item.MaxSize = new Size(0, 110);
        }
    }

    // Alt sınıf alanlarını oluşturduktan sonra çağırır.
    protected void Build()
    {
        (Grid, View) = UiKit.CreateGrid(ColumnSpecs);
        BackColor = UiTheme.Workspace;
        Padding = new Padding(16, 10, 16, 12);
        editor.Root.GroupBordersVisible = false;

        details = new DetailPanel(Info.EmptyHint);
        Action refreshEdit = details.AddButton(editCommand, "primary");
        Action refreshDelete = details.AddButton(deleteCommand, "danger");
        CommandStateChanged += (sender, e) => { refreshEdit(); refreshDelete(); };

        Panel workspace = new() { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 10, 0) };
        workspace.Controls.Add(BuildWorkspace(new CardPanel("", Grid, padding: 8)));
        Controls.Add(workspace);
        Controls.Add(details);
        if (Filter is FilterSpec spec)
            AddFilter(spec);

        AttachView(View);
        View.DoubleClick += (sender, e) =>
        {
            if (View.CalcHitInfo(Grid.PointToClient(MousePosition)).InDataRow)
                OpenEditor(isNew: false);
        };
        Resize += (sender, e) => details.Visible = Width >= MinimumWidthForDetails;
        Load += (sender, e) => Reload();
    }

    private void AddFilter(FilterSpec spec)
    {
        FilterPanel filter = new(spec) { Visible = false };
        Panel gap = new() { Dock = DockStyle.Left, Width = 10, Visible = false };
        filter.FilterChanged += criteria =>
        {
            foreach (ColumnView view in Grid.ViewCollection)
                view.ActiveFilter.NonColumnFilterCriteria = criteria;
            ClearSelection();
        };
        Controls.Add(gap);
        Controls.Add(filter);
        AddCommand(new("Veri", "Filtre", AppIcons.Filter, () => gap.Visible = filter.Visible = !filter.Visible)
            { Hint = "Durum ve tarihe göre süzme panelini açar veya kapatır." });
    }

    // Tablo ve kart görünümleri aynı seçim kuralını kullanır.
    protected void AttachView(ColumnView view)
    {
        view.FocusedRowChanged += (sender, e) => SelectRow(view.GetRow(e.FocusedRowHandle));
        if (view is GridView grid)
            grid.RowClick += (sender, e) => SelectRow(view.GetRow(e.RowHandle));
    }

    protected void SelectRow(object? row)
    {
        if (loading)
            return;
        selected = row is TRow item ? Entities.FirstOrDefault(entity => entity.Id == item.Id) : null;
        ShowSelection();
    }

    private void ShowSelection()
    {
        details.Show(selected == null ? null : Describe(selected));
        foreach (TileView cards in Grid.ViewCollection.OfType<TileView>())
            CardViews.ShowSelected(cards, selected?.Id);
        OnSelected(selected);
        CommandStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private bool HasSelection() => selected != null;

    public void SelectRecord(int id)
    {
        int index = Entities.ToList().FindIndex(entity => entity.Id == id);
        if (index < 0)
            return;

        ColumnView view = (ColumnView)Grid.MainView;
        int handle = view.GetRowHandle(index);
        if (handle < 0)
            return;   // kayıt etkin filtreye uymuyor
        view.FocusedRowHandle = handle;
        SelectRow(view.GetRow(handle));
    }

    private void Reload(int? selectId = null)
    {
        try
        {
            loading = true;
            LoadChoices();
            Entities = repository.GetAll();
            Grid.DataSource = Entities.Select(ToRow).ToList();
            View.BestFitColumns();
            OnEntitiesLoaded();
        }
        catch (Exception exception)
        {
            UiKit.ShowError(exception);
        }
        finally
        {
            loading = false;
            ClearSelection();
            if (selectId.HasValue)
                SelectRecord(selectId.Value);
        }
    }

    protected void ClearSelection()
    {
        // Dolu tabloda geçersiz satıra odaklanılamaz; odak filtre satırına alınır.
        ColumnView view = (ColumnView)Grid.MainView;
        view.FocusedRowHandle = view is GridView
            ? GridControl.AutoFilterRowHandle
            : GridControl.InvalidRowHandle;
        selected = null;
        ShowSelection();
    }

    protected void OpenEditor(bool isNew)
    {
        try
        {
            TEntity? target = isNew ? null : selected;
            if (target == null && !isNew)
                return;

            if (target == null) ClearInputs();
            else ShowInputs(target);

            foreach (BaseEdit input in editor.Controls.OfType<BaseEdit>())
                UiTheme.ConfigureInput(input);

            using (EditorDialog dialog = new(Info, isNew, editor, () => Save(target), EditorHeight))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
            }

            Reload(target?.Id);
            UiKit.Notify(isNew ? "Kayıt eklendi." : "Kayıt güncellendi.");
            UiKit.RaiseDataChanged();
        }
        catch (Exception exception)
        {
            UiKit.ShowError(exception);
        }
    }

    // Hata fırlatırsa kayıt penceresi açık kalır ve mesajı gösterir.
    private bool Save(TEntity? target)
    {
        TEntity entity = ReadInputs();
        entity.Id = target?.Id ?? 0;
        entity.Validate();

        if (!ConfirmSave(entity))
            return false;

        if (target == null) repository.Add(entity);
        else repository.Update(entity);
        return true;
    }

    private void DeleteSelected()
    {
        try
        {
            if (selected is not TEntity entity || !UiKit.Confirm(DeleteQuestion(entity)))
                return;

            repository.Delete(entity.Id);
            Reload();
            UiKit.Notify("Kayıt silindi.");
            UiKit.RaiseDataChanged();
        }
        catch (Exception exception)
        {
            UiKit.ShowError(exception);
        }
    }

    void IThemeAware.ApplyTheme(bool dark)
    {
        BackColor = UiTheme.Workspace;
        OnThemeChanged();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            editor.Dispose();   // pencere kapalıyken hiçbir kaba bağlı değildir
        base.Dispose(disposing);
    }
}
