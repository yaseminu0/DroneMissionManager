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

        BackColor = UiTheme.Navy900;

        editor.BackColor = UiTheme.SurfaceDarkElevated;

        foreach (BaseEdit input in EnumerateInputs(editor))
        {
            UiTheme.ConfigureInput(input);
            input.Height = input is MemoEdit ? 118 : 36;
        }

        TableLayoutPanel buttons = new()
        {
            Dock = DockStyle.Bottom,
            Height = 118,
            Padding = new Padding(12, 8, 12, 8),
            ColumnCount = 2,
            RowCount = 3,
            BackColor = UiTheme.SurfaceDarkElevated
        };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        buttons.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        buttons.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        buttons.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));

        AddCrudButton(buttons, "Ekle", UiTheme.Blue600, 0, 0, () => Save(isNew: true));
        AddCrudButton(buttons, "Güncelle", UiTheme.SurfaceDarkHover, 1, 0, () => Save(isNew: false));
        AddCrudButton(buttons, "Sil", UiTheme.Red600, 0, 1, DeleteSelected);
        AddCrudButton(buttons, "Temizle", UiTheme.SurfaceDarkHover, 1, 1, ResetEditor);
        AddCrudButton(buttons, "Yenile", UiTheme.SurfaceDarkHover, 0, 2, Reload);

        PanelControl side = new()
        {
            Dock = DockStyle.Right,
            Width = 390,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };
        side.Appearance.BackColor = UiTheme.SurfaceDarkElevated;
        side.Appearance.Options.UseBackColor = true;
        side.Controls.Add(editor);
        side.Controls.Add(buttons);

        Controls.Add(grid);
        Controls.Add(side);

        View.FocusedRowChanged += (sender, e) => ShowSelected();
        View.RowClick += (sender, e) => ShowSelected();
        Load += (sender, e) => Reload();
    }

    private static IEnumerable<BaseEdit> EnumerateInputs(Control control)
    {
        foreach (Control child in control.Controls)
        {
            if (child is BaseEdit input)
                yield return input;
            foreach (BaseEdit nested in EnumerateInputs(child))
                yield return nested;
        }
    }

    private static void AddCrudButton(
        TableLayoutPanel panel,
        string text,
        Color backColor,
        int column,
        int row,
        Action action)
    {
        SimpleButton button = UiKit.CreateButton(text, action);
        button.Dock = DockStyle.Fill;
        button.Margin = new Padding(4);
        button.Height = 38;
        button.Width = 150;
        button.Appearance.BackColor = backColor;
        button.Appearance.ForeColor = UiTheme.TextPrimaryDark;
        button.Appearance.BorderColor = backColor == UiTheme.Red600
            ? UiTheme.Red600
            : UiTheme.BorderDark;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        button.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        button.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        button.Appearance.Options.UseTextOptions = true;
        panel.Controls.Add(button, column, row);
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
