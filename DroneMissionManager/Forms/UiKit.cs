using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DroneMissionManager.Common;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms;

// Açılır listede görünen metin ile kaydedilen değeri ayırır (generic).
public sealed record Choice<T>(T Value, string Text)
{
    public override string ToString() => Text;
}

// Tüm ekranlarda ortak DevExpress ayarları.
internal static class UiKit
{
    public static (GridControl Grid, GridView View) CreateGrid(IEnumerable<ColumnSpec> columns, bool searchable = true)
    {
        GridControl grid = new() { Dock = DockStyle.Fill };
        GridView view = new(grid);
        grid.MainView = view;
        grid.ViewCollection.Add(view);

        view.OptionsBehavior.Editable = false;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsFind.AlwaysVisible = searchable;      // arama kutusu
        view.OptionsView.ShowAutoFilterRow = searchable;  // sütun filtreleri
        view.OptionsFind.FindNullPrompt = "Aramak için yazın...";
        view.OptionsMenu.EnableColumnMenu = false;
        view.OptionsView.ShowFilterPanelMode = DevExpress.XtraGrid.Views.Base.ShowFilterPanelMode.Never;
        SetColumns(view, columns);
        return (grid, view);
    }

    public static void SetColumns(GridView view, IEnumerable<ColumnSpec> columns)
    {
        view.Columns.Clear();

        foreach (ColumnSpec spec in columns)
        {
            var column = view.Columns.AddVisible(spec.Field, spec.Caption);

            if (spec.IsDate)
            {
                column.DisplayFormat.FormatType = FormatType.DateTime;
                column.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
            }
        }
    }

    public static ComboBoxEdit CreateCombo()
    {
        ComboBoxEdit combo = new();
        combo.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        return combo;
    }

    public static ComboBoxEdit CreateCombo(IReadOnlyDictionary<string, string> options)
    {
        ComboBoxEdit combo = CreateCombo();
        Fill(combo, options.Select(o => new Choice<string>(o.Key, o.Value)));
        return combo;
    }

    public static void Fill<T>(ComboBoxEdit combo, IEnumerable<Choice<T>> choices)
    {
        combo.Properties.Items.Clear();
        foreach (Choice<T> choice in choices)
            combo.Properties.Items.Add(choice);
        combo.SelectedIndex = -1;
    }

    public static void Select<T>(ComboBoxEdit combo, T value)
    {
        combo.SelectedIndex = -1;

        for (int i = 0; i < combo.Properties.Items.Count; i++)
        {
            if (combo.Properties.Items[i] is Choice<T> choice &&
                EqualityComparer<T>.Default.Equals(choice.Value, value))
            {
                combo.SelectedIndex = i;
                return;
            }
        }
    }

    public static T? Selected<T>(ComboBoxEdit combo) =>
        combo.SelectedItem is Choice<T> choice ? choice.Value : default;

    public static DateEdit CreateDateTime()
    {
        DateEdit edit = new();
        edit.Properties.Mask.EditMask = "g";
        edit.Properties.Mask.UseMaskAsDisplayFormat = true;
        return edit;
    }

    public static DateTime? ReadDate(DateEdit edit) =>
        edit.EditValue is DateTime value ? value : null;

    public static SimpleButton CreateButton(string text, Action onClick)
    {
        SimpleButton button = new() { Text = text, Height = 36, Width = 150 };
        button.Click += (sender, e) => onClick();
        return button;
    }

    public static void ShowError(Exception exception)
    {
        System.Diagnostics.Debug.WriteLine(exception);
        XtraMessageBox.Show(ErrorMessages.From(exception), "Hata",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    public static void ShowInfo(string message) =>
        XtraMessageBox.Show(message, "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool Confirm(string message) =>
        XtraMessageBox.Show(message, "Silme Onayı",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    public static void Export(GridControl grid, string fileName, bool pdf)
    {
        string extension = pdf ? "pdf" : "xlsx";
        using SaveFileDialog dialog = new()
        {
            FileName = $"{fileName}.{extension}",
            Filter = pdf ? "PDF dosyası|*.pdf" : "Excel dosyası|*.xlsx"
        };

        if (dialog.ShowDialog() != DialogResult.OK)
            return;

        try
        {
            if (pdf) grid.ExportToPdf(dialog.FileName);
            else grid.ExportToXlsx(dialog.FileName);
            ShowInfo("Dosya kaydedildi.");
        }
        catch (IOException)
        {
            ShowInfo("Dosya yazılamadı. Dosya başka bir programda açık olabilir.");
        }
    }
}
