using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraLayout;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms;

// Şablon metot: ekle/güncelle/sil akışı burada, alanlar alt sınıflarda.
public abstract class CrudForm<TEntity, TRow> : XtraForm
    where TEntity : EntityBase
    where TRow : class, IRow
{
    private readonly IRepository<TEntity> repository;
    private readonly LayoutControl editor = new() { Dock = DockStyle.Fill };
    private List<TEntity> entities = new();
    private GridControl grid = null!;
    private bool loading;

    protected CrudForm(IRepository<TEntity> repository)
    {
        this.repository = repository;
    }

    protected GridView View { get; private set; } = null!;

    protected abstract IEnumerable<ColumnSpec> ColumnSpecs { get; }
    protected abstract TRow ToRow(TEntity entity);
    protected abstract TEntity ReadInputs();          // formdan nesne üretir
    protected abstract void ShowInputs(TEntity entity);
    protected abstract void ClearInputs();

    protected virtual void LoadChoices() { }
    protected virtual bool ConfirmSave(TEntity entity) => true;
    protected virtual string DeleteQuestion(TEntity entity) =>
        $"\"{entity.DisplayName}\" kaydı silinsin mi?";

    protected void AddField(string caption, Control control) => editor.AddItem(caption, control);

    // Alt sınıf alanlarını oluşturduktan sonra çağırır.
    protected void Build()
    {
        (grid, View) = UiKit.CreateGrid(ColumnSpecs);

        FlowLayoutPanel buttons = new() { Dock = DockStyle.Bottom, Height = 135, Padding = new Padding(8) };
        buttons.Controls.Add(UiKit.CreateButton("Ekle", () => Save(isNew: true)));
        buttons.Controls.Add(UiKit.CreateButton("Güncelle", () => Save(isNew: false)));
        buttons.Controls.Add(UiKit.CreateButton("Sil", DeleteSelected));
        buttons.Controls.Add(UiKit.CreateButton("Temizle", ResetEditor));
        buttons.Controls.Add(UiKit.CreateButton("Yenile", Reload));

        PanelControl side = new() { Dock = DockStyle.Right, Width = 360 };
        side.Controls.Add(editor);
        side.Controls.Add(buttons);

        Controls.Add(grid);
        Controls.Add(side);

        View.FocusedRowChanged += (sender, e) => ShowSelected();
        View.RowClick += (sender, e) => ShowSelected();
        Load += (sender, e) => Reload();
    }

    private TEntity? SelectedEntity =>
        View.GetFocusedRow() is TRow row ? entities.FirstOrDefault(x => x.Id == row.Id) : null;

    private void Reload()
    {
        try
        {
            loading = true;
            LoadChoices();
            entities = repository.GetAll();
            grid.DataSource = entities.Select(ToRow).ToList();
            View.BestFitColumns();
        }
        catch (Exception exception)
        {
            UiKit.ShowError(exception);
        }
        finally
        {
            loading = false;
            ResetEditor();
        }
    }

    private void ShowSelected()
    {
        if (!loading && SelectedEntity is TEntity entity)
            ShowInputs(entity);
    }

    // Seçim kaldırılır; böylece boş formla yanlışlıkla kayıt güncellenmez.
    private void ResetEditor()
    {
        View.FocusedRowHandle = GridControl.InvalidRowHandle;
        ClearInputs();
    }

    private void Save(bool isNew)
    {
        try
        {
            TEntity? selected = SelectedEntity;

            if (!isNew && selected == null)
            {
                UiKit.ShowInfo("Önce tablodan bir kayıt seçin.");
                return;
            }

            TEntity entity = ReadInputs();
            entity.Id = isNew ? 0 : selected!.Id;
            entity.Validate();

            if (!ConfirmSave(entity))
                return;

            if (isNew) repository.Add(entity);
            else repository.Update(entity);

            Reload();
            UiKit.ShowInfo(isNew ? "Kayıt eklendi." : "Kayıt güncellendi.");
        }
        catch (Exception exception)
        {
            UiKit.ShowError(exception);
        }
    }

    private void DeleteSelected()
    {
        try
        {
            if (SelectedEntity is not TEntity entity)
            {
                UiKit.ShowInfo("Önce tablodan bir kayıt seçin.");
                return;
            }

            if (!UiKit.Confirm(DeleteQuestion(entity)))
                return;

            repository.Delete(entity.Id);
            Reload();
            UiKit.ShowInfo("Kayıt silindi.");
        }
        catch (Exception exception)
        {
            UiKit.ShowError(exception);
        }
    }
}
