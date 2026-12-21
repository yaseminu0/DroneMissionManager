using DevExpress.Data.Filtering;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace DroneMissionManager.Forms;

// Hangi alanlara göre süzüleceğini sayfa belirler.
public sealed record FilterSpec(
    string StatusCaption, string StatusField, IEnumerable<string> Statuses, string? DateField = null);

// Yan süzme paneli: durum işaretleri ve tarih aralığı.
internal sealed class FilterPanel : CardPanel
{
    private const int RowHeight = 28;

    private readonly FilterSpec spec;
    private readonly CheckedListBoxControl statuses = new()
    {
        Dock = DockStyle.Top, CheckOnClick = true, BorderStyle = BorderStyles.NoBorder, ItemHeight = RowHeight
    };
    private readonly DateEdit from = CreateDate();
    private readonly DateEdit to = CreateDate();
    private bool clearing;

    public event Action<CriteriaOperator?>? FilterChanged;

    public FilterPanel(FilterSpec spec) : base("Filtrele")
    {
        this.spec = spec;
        Dock = DockStyle.Left;
        Width = 220;

        foreach (string status in spec.Statuses)
            statuses.Items.Add(status);
        statuses.Height = UiKit.Scale(statuses.Items.Count * RowHeight + 8);

        SimpleButton clear = UiKit.CreateButton("Filtreyi Temizle", Clear);
        clear.Dock = DockStyle.Bottom;
        Controls.Add(clear);

        // Üste yaslanan kontroller ters sırada eklenir.
        if (spec.DateField != null)
        {
            Controls.Add(to);
            Controls.Add(CreateCaption("Bitiş tarihi"));
            Controls.Add(from);
            Controls.Add(CreateCaption("Başlangıç tarihi"));
        }
        Controls.Add(statuses);
        Controls.Add(CreateCaption(spec.StatusCaption));

        statuses.ItemCheck += (sender, e) => Raise();
        from.EditValueChanged += (sender, e) => Raise();
        to.EditValueChanged += (sender, e) => Raise();
    }

    public void Clear()
    {
        clearing = true;
        statuses.UnCheckAll();
        from.EditValue = to.EditValue = null;
        clearing = false;
        Raise();
    }

    private void Raise()
    {
        if (!clearing)
            FilterChanged?.Invoke(BuildCriteria());
    }

    private CriteriaOperator? BuildCriteria()
    {
        List<CriteriaOperator> parts = new();
        object[] selected = statuses.CheckedItems.Cast<object>()
            .Select(item => (object)item.ToString()!).ToArray();
        if (selected.Length > 0)
            parts.Add(new InOperator(spec.StatusField, selected));
        if (from.EditValue is DateTime start)
            parts.Add(new BinaryOperator(spec.DateField!, start.Date, BinaryOperatorType.GreaterOrEqual));
        if (to.EditValue is DateTime end)
            parts.Add(new BinaryOperator(spec.DateField!, end.Date.AddDays(1), BinaryOperatorType.Less));
        return parts.Count == 0 ? null : GroupOperator.And(parts);
    }

    // Boş tarih "sınır yok" demektir; DateEdit kendi başına bugünü gösterir.
    private static DateEdit CreateDate()
    {
        DateEdit edit = new() { Dock = DockStyle.Top, EditValue = null };
        edit.Properties.NullValuePrompt = "Tarih seçin";
        return edit;
    }

    private static LabelControl CreateCaption(string text)
    {
        LabelControl label = new()
        {
            Text = text, Dock = DockStyle.Top, Height = 32, AutoSizeMode = LabelAutoSizeMode.None,
            Padding = new Padding(0, 10, 0, 0)
        };
        UiTheme.ConfigureLabel(label, 9F, FontStyle.Bold, UiTheme.TextSecondaryDark);
        return label;
    }
}
