using DevExpress.Data.Filtering;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraGrid.Views.Tile;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Printing;
using DroneMissionManager.Repositories;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Reports;

namespace DroneMissionManager.Forms;

// Arama sonucundan veya bildirimden gelindiğinde ilgili kaydı seçebilen sayfa.
public interface IRecordPage
{
    void SelectRecord(int id);

    // Kontrol Panelindeki "+ Yeni Görev" gibi hızlı eylemler boş formu açar.
    void StartNewRecord() { }
}

// Kaydedilmemiş değişikliği olan sayfa, kapanmadan önce kullanıcıya sorar.
public interface IUnsavedChanges
{
    bool ConfirmLeave();
}

// Formun başlığı, açıklaması ve boş seçimdeki ipucu.
public sealed record EntityText(string Name, string Hint, string Image, string EmptyHint);

// Şablon metot: listeleme/ekleme/güncelleme/silme akışı burada, alanlar alt sınıflarda.
// Liste solda, kayıt formu sağdadır; seçilen kayıt forma yüklenir.
public abstract class CrudForm<TEntity, TRow> : XtraForm, ICommandPage, IRecordPage, IUnsavedChanges, IThemeAware
    where TEntity : EntityBase
    where TRow : class, IRow
{
    private const string Records = "Kayıt İşlemleri";
    private const string Output = "Çıktı";

    private readonly IRepository<TEntity> repository;
    private readonly List<PageCommand> commands = new();
    private readonly List<ColumnView> views = new();
    private readonly List<Action> refreshActions = new();
    private readonly PageCommand addCommand;
    private readonly PageCommand updateCommand;
    private readonly PageCommand deleteCommand;
    private readonly PageCommand clearCommand;
    private readonly PageCommand reloadCommand;
    private readonly HtmlView detailView = new();
    private Dictionary<BaseEdit, object?> original = new();
    private FilterPills<TRow>? pills;
    private CriteriaOperator? pillCriteria;
    private CriteriaOperator? panelCriteria;
    private TEntity? selected;
    private bool loading;
    private bool showingInputs;
    private bool restoring;

    protected CrudForm(IRepository<TEntity> repository)
    {
        this.repository = repository;
        Editor = new RecordEditor("");

        addCommand = new(Records, "Ekle / Kaydet", AppIcons.Add, () => Save(isNew: true))
            { Hint = "Formdaki bilgilerle yeni kayıt ekler.", CanExecute = () => selected == null && CanEdit };
        updateCommand = new(Records, "Güncelle", AppIcons.Edit, () => Save(isNew: false))
            { Hint = "Seçili kaydı formdaki bilgilerle günceller.", CanExecute = () => selected != null && CanEdit };
        deleteCommand = new(Records, DeleteCaption, AppIcons.Delete, DeleteSelected)
            { Hint = DeleteHint, CanExecute = () => selected != null && UserSession.CanDelete(Area) };
        clearCommand = new(Records, "Temizle", AppIcons.Clear, NewRecord)
            { Hint = "Seçimi kaldırır ve boş form açar." };
        reloadCommand = new("Veri", "Yenile", AppIcons.Refresh, () => { if (ConfirmDiscard()) Reload(selected?.Id); })
            { Hint = "Kayıtları veritabanından yeniden okur." };

        AddCommand(new(Records, "Yeni Kayıt", AppIcons.Add, NewRecord)
            { Hint = "Boş form açar; bilgileri yazıp Ekle / Kaydet düğmesine basın.", CanExecute = () => CanEdit });
        AddCommand(addCommand);
        AddCommand(updateCommand);
        AddCommand(deleteCommand);
        AddCommand(reloadCommand);
    }

    public IReadOnlyList<PageCommand> Commands => commands;
    public event EventHandler? CommandStateChanged;

    protected GridControl Grid { get; private set; } = null!;
    protected GridView View { get; private set; } = null!;
    private protected RecordEditor Editor { get; }
    protected IReadOnlyList<TEntity> Entities { get; private set; } = Array.Empty<TEntity>();
    protected IReadOnlyList<TRow> Rows { get; private set; } = Array.Empty<TRow>();
    protected TEntity? Selected => selected;
    protected bool CanEdit => UserSession.CanEdit(Area);

    protected abstract AppArea Area { get; }
    protected abstract EntityText Info { get; }
    protected abstract IEnumerable<ColumnSpec> ColumnSpecs { get; }
    protected abstract TRow ToRow(TEntity entity);
    protected abstract TEntity ReadInputs();          // formdan nesne üretir
    protected abstract void ShowInputs(TEntity entity);
    protected abstract void ClearInputs();
    protected abstract RecordDetail Describe(TEntity entity);

    protected virtual string DeleteCaption => "Sil";
    protected virtual string? DetailTab => "Ayrıntılar";
    protected virtual string DeleteHint => "Seçili kaydı onay alarak siler (yalnızca yönetici).";
    protected virtual FilterSpec? Filter => null;
    protected virtual IEnumerable<FilterPill<TRow>> Pills => Array.Empty<FilterPill<TRow>>();
    protected virtual Report? ExportReport => null;
    // Arka plan iş parçacığında çalışır: seçim listeleri için gereken veriyi okur (arayüze dokunmaz).
    protected virtual void PrepareChoices() { }

    // Arayüz iş parçacığında: PrepareChoices'ın okuduğu veriyle seçim listelerini doldurur.
    protected virtual void LoadChoices() { }
    protected virtual void OnEntitiesLoaded() { }
    protected virtual void OnSelected(TEntity? entity) { }
    protected virtual void OnInputsChanged() { }
    protected virtual void OnThemeChanged() { }
    protected virtual bool ConfirmSave(TEntity entity) => true;
    protected virtual void Remove(TEntity entity) => repository.Delete(entity.Id);
    protected virtual string DeleteQuestion(TEntity entity) =>
        $"\"{entity.DisplayName}\" kaydı silinsin mi?";

    // Alt sınıf listeyi başka görünümlerle (harita, kartlar) birleştirebilir.
    protected virtual Control BuildWorkspace(Control list) => list;

    protected void AddCommand(PageCommand command) => commands.Add(command);

    protected void AddField(string tab, string caption, Control control) => Editor.AddField(tab, caption, control);

    // Alt sınıf alanlarını oluşturduktan sonra çağırır.
    protected void Build()
    {
        (Grid, View) = UiKit.CreateGrid(ColumnSpecs);
        BackColor = UiTheme.Workspace;
        Padding = new Padding(16, 10, 16, 12);

        if (DetailTab != null)
            Editor.AddView(DetailTab, detailView);
        Editor.Title = $"Yeni {Info.Name}";
        refreshActions.Add(Editor.AddAction(addCommand, "primary", wide: true));
        refreshActions.Add(Editor.AddAction(updateCommand, "secondary"));
        refreshActions.Add(Editor.AddAction(deleteCommand, "danger"));
        refreshActions.Add(Editor.AddAction(clearCommand, "secondary"));
        refreshActions.Add(Editor.AddAction(reloadCommand, "secondary"));
        CommandStateChanged += (sender, e) => refreshActions.ForEach(refresh => refresh());

        foreach (BaseEdit input in Editor.Inputs)
        {
            input.EditValueChanged += (sender, e) =>
            {
                if (showingInputs)
                    return;
                Editor.ClearError();
                OnInputsChanged();
            };
        }

        Panel workspace = new() { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 12, 0) };
        workspace.Controls.Add(BuildWorkspace(new CardPanel("", Grid, padding: 8)));
        List<FilterPill<TRow>> pillList = Pills.ToList();
        if (pillList.Count > 0)
        {
            pills = new FilterPills<TRow>(pillList);
            pills.FilterChanged += criteria => { pillCriteria = criteria; ApplyFilters(); };
            workspace.Controls.Add(pills);
        }
        Controls.Add(workspace);
        Controls.Add(Editor);
        if (Filter is FilterSpec spec)
            AddFilter(spec);
        if (ExportReport != null)
            AddExportCommands();

        AttachView(View);
        View.DoubleClick += (sender, e) =>
        {
            if (View.CalcHitInfo(Grid.PointToClient(MousePosition)).InDataRow)
                Editor.FocusFirstInput();
        };
        Load += (sender, e) => Reload();
    }

    private void AddFilter(FilterSpec spec)
    {
        FilterPanel filter = new(spec) { Visible = false };
        Panel gap = new() { Dock = DockStyle.Left, Width = 10, Visible = false };
        filter.FilterChanged += criteria => { panelCriteria = criteria; ApplyFilters(); };
        Controls.Add(gap);
        Controls.Add(filter);
        AddCommand(new("Veri", "Filtre", AppIcons.Filter, () => gap.Visible = filter.Visible = !filter.Visible)
            { Hint = "Durum ve tarihe göre süzme panelini açar veya kapatır." });
    }

    // Dışa aktarılan dosya, listede o an görünen (süzülmüş) satırları içerir.
    private void AddExportCommands()
    {
        AddCommand(new(Output, "CSV", AppIcons.Csv, ExportCsv)
            { Hint = "Listede görünen kayıtları CSV dosyası olarak kaydeder." });
        AddCommand(new(Output, "PDF", AppIcons.Pdf, ExportPdf)
            { Hint = "Bu sayfanın raporunu PDF olarak kaydeder (bütün kayıtlar)." });
    }

    // Kartlar veya zaman çizelgesi açıkken de tablo sütunları dışa aktarılır.
    private void ExportCsv()
    {
        var shown = Grid.MainView;
        Grid.MainView = View;
        try
        {
            UiKit.ExportCsv(Grid, ExportReport!.Title);
        }
        finally
        {
            Grid.MainView = shown;
        }
    }

    private void ExportPdf()
    {
        try
        {
            using PrintableReport document = new(ExportReport!, new SnapshotService().Load());
            UiKit.SaveFile(document.DisplayName, "pdf", "PDF dosyası", path => document.ExportToPdf(path));
        }
        catch (Exception exception)
        {
            UiKit.ShowError(exception);
        }
    }

    private void ApplyFilters()
    {
        CriteriaOperator? criteria = CriteriaOperator.And(pillCriteria, panelCriteria);
        foreach (ColumnView view in views)
            view.ActiveFilter.NonColumnFilterCriteria = criteria;
    }

    // Tablo ve kart görünümleri aynı seçim kuralını kullanır.
    protected void AttachView(ColumnView view)
    {
        views.Add(view);
        view.FocusedRowChanged += (sender, e) => SelectRow(view.GetRow(e.FocusedRowHandle));
        if (view is GridView grid)
            grid.RowClick += (sender, e) => SelectRow(view.GetRow(e.RowHandle));
        if (view is TileView tiles)
        {
            tiles.ItemClick += (sender, e) => SelectRow(tiles.GetRow(e.Item.RowHandle));
            tiles.ItemDoubleClick += (sender, e) => Editor.FocusFirstInput();
        }
    }

    protected void SelectRow(object? row)
    {
        if (loading || restoring)
            return;
        TEntity? next = row is TRow item ? Entities.FirstOrDefault(entity => entity.Id == item.Id) : null;
        if (next?.Id == selected?.Id)
            return;

        if (!ConfirmDiscard())
        {
            // Liste odağı eski kayda döner; aynı tıklamanın diğer olayları yok sayılır.
            restoring = true;
            BeginInvoke(() =>
            {
                FocusRow(selected?.Id);
                restoring = false;
            });
            return;
        }
        selected = next;
        ShowSelection();
    }

    private void FocusRow(int? id)
    {
        int handle = id.HasValue ? View.LocateByValue(nameof(IRow.Id), id.Value) : GridControl.InvalidRowHandle;
        View.FocusedRowHandle = handle >= 0 ? handle : GridControl.AutoFilterRowHandle;
        foreach (TileView cards in views.OfType<TileView>())
        {
            int tile = id.HasValue ? cards.LocateByValue(nameof(IRow.Id), id.Value) : GridControl.InvalidRowHandle;
            cards.FocusedRowHandle = tile >= 0 ? tile : GridControl.InvalidRowHandle;
            CardViews.ShowSelected(cards, id);
        }
    }

    private void ShowSelection()
    {
        foreach (TileView cards in views.OfType<TileView>())
            CardViews.ShowSelected(cards, selected?.Id);

        showingInputs = true;
        try
        {
            if (selected == null) ClearInputs();
            else ShowInputs(selected);
        }
        finally
        {
            showingInputs = false;
        }
        original = Editor.Inputs.ToDictionary(input => input, input => (object?)input.EditValue);
        foreach (BaseEdit input in Editor.Inputs)
            input.Properties.ReadOnly = !CanEdit;

        Editor.Title = selected == null ? $"Yeni {Info.Name}" : $"{Info.Name}: {selected.DisplayName}";
        Editor.Note = selected == null ? "" : $"Kayıt No {selected.Id}";
        Editor.ClearError();
        detailView.Show(() => selected == null ? EmptyDetail() : DetailPanel.Build(Describe(selected)));
        if (!CanEdit)
            Editor.SetNotice("Bu sayfada yalnızca görüntüleme yetkiniz var.", StatusKind.Info);
        else
            OnInputsChanged();
        OnSelected(selected);
        CommandStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private string EmptyDetail() =>
        "<div class='page'><div class='title'>Kayıt seçilmedi</div>" +
        $"<div class='muted' style='margin-top: 8px;'>{Html.Text(Info.EmptyHint)}</div></div>";

    protected bool IsDirty => original.Any(item => !Equals(item.Key.EditValue, item.Value));

    // Kaydedilmemiş değişiklik sessizce kaybolmaz.
    private bool ConfirmDiscard() =>
        !IsDirty || UiKit.ConfirmWarning("Kaydedilmemiş Değişiklikler",
            "Formdaki değişiklikler kaydedilmedi. Değişiklikler silinsin mi?");

    public bool ConfirmLeave() => ConfirmDiscard();

    public void StartNewRecord() => NewRecord();

    private void NewRecord()
    {
        if (!ConfirmDiscard())
            return;
        original.Clear();           // soru bir kez sorulur
        ClearSelection();
        Editor.FocusFirstInput();
    }

    public void SelectRecord(int id)
    {
        if (!Entities.Any(entity => entity.Id == id))
            return;
        if (View.LocateByValue(nameof(IRow.Id), id) < 0)
        {
            pills?.Reset();         // kayıt seçili süzgece uymuyorsa süzgeç kaldırılır
            if (View.LocateByValue(nameof(IRow.Id), id) < 0)
                return;
        }
        FocusRow(id);
        SelectRow(View.GetRow(View.FocusedRowHandle));
    }

    private int reloadVersion;

    // Veri arka planda okunur, pencere donmaz. Üst üste gelen yenilemelerde yalnızca sonuncusu uygulanır.
    protected async void Reload(int? selectId = null)
    {
        int version = ++reloadVersion;
        List<TEntity>? loaded = null;
        Exception? failure = null;
        UseWaitCursor = true;
        Editor.SetNotice("Kayıtlar yükleniyor...", StatusKind.Neutral);
        try
        {
            loaded = await Task.Run(() =>
            {
                PrepareChoices();
                return repository.GetAll();
            });
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        if (IsDisposed || version != reloadVersion)
            return;
        UseWaitCursor = false;
        Editor.SetNotice("", StatusKind.Neutral);
        try
        {
            loading = true;
            if (failure != null)
                throw failure;
            LoadChoices();
            Entities = loaded!;
            Rows = Entities.Select(ToRow).ToList();
            foreach (GridControl grid in views.Select(view => view.GridControl).Distinct())
                grid.DataSource = Rows;
            View.BestFitColumns();
            pills?.SetRows(Rows);
            OnEntitiesLoaded();
        }
        catch (Exception exception)
        {
            UiKit.ShowError(exception);
        }
        finally
        {
            loading = false;
        }
        original.Clear();
        selected = null;
        FocusRow(null);
        ShowSelection();
        if (selectId.HasValue)
            SelectRecord(selectId.Value);
    }

    protected void ClearSelection()
    {
        selected = null;
        FocusRow(null);
        ShowSelection();
    }

    // Hata olursa form açık kalır ve yazılanlar korunur.
    private void Save(bool isNew)
    {
        try
        {
            TEntity entity = ReadInputs();
            entity.Id = isNew ? 0 : selected!.Id;
            entity.Version = isNew ? 0 : selected!.Version;     // eşzamanlı değişiklik denetimi
            entity.Validate();
            if (!ConfirmSave(entity))
                return;

            if (isNew) repository.Add(entity);
            else repository.Update(entity);

            original.Clear();
            Reload(entity.Id);
            UiKit.Notify(isNew ? $"{Info.Name} eklendi." : $"{Info.Name} güncellendi.");
            UiKit.RaiseDataChanged();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            Editor.ShowError(ErrorMessages.From(exception));
            if (exception is not DomainException)
            {
                AppLog.Error(exception, $"{Info.Name} kaydedilemedi");
                SessionJournal.Error(ErrorMessages.From(exception));
            }
        }
    }

    private void DeleteSelected()
    {
        try
        {
            if (selected is not TEntity entity || !UiKit.Confirm(DeleteQuestion(entity)))
                return;

            Remove(entity);
            original.Clear();
            Reload();
            UiKit.Notify($"{Info.Name}: {DeleteCaption.ToLower()} işlemi yapıldı.");
            UiKit.RaiseDataChanged();
        }
        catch (Exception exception)
        {
            UiKit.ShowError(exception);
        }
    }

    protected void Notify() => CommandStateChanged?.Invoke(this, EventArgs.Empty);

    void IThemeAware.ApplyTheme(bool dark)
    {
        BackColor = UiTheme.Workspace;
        OnThemeChanged();
        if (selected != null)
            detailView.Show(() => DetailPanel.Build(Describe(selected)));
    }
}
