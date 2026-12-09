using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid.Localization;

namespace DroneMissionManager.Localization
{
    internal static class TurkishLocalization
    {
        public static void Apply()
        {
            Localizer.Active = new TurkishEditorLocalizer();
            GridLocalizer.Active = new TurkishGridLocalizer();
        }
    }

    // Kalıtım + çok biçimlilik: DevExpress sınıfının metin metodu ezilir.
    internal sealed class TurkishEditorLocalizer : Localizer
    {
        private static readonly Dictionary<StringId, string> Texts = new()
        {
            [StringId.XtraMessageBoxOkButtonText] = "Tamam",
            [StringId.XtraMessageBoxCancelButtonText] = "İptal",
            [StringId.XtraMessageBoxYesButtonText] = "Evet",
            [StringId.XtraMessageBoxNoButtonText] = "Hayır",
            [StringId.DateEditToday] = "Bugün",
            [StringId.DateEditClear] = "Temizle"
        };

        public override string GetLocalizedString(StringId id) =>
            Texts.TryGetValue(id, out string? text) ? text : base.GetLocalizedString(id);
    }

    internal sealed class TurkishGridLocalizer : GridLocalizer
    {
        private static readonly Dictionary<GridStringId, string> Texts = new()
        {
            [GridStringId.GridGroupPanelText] = "Gruplamak için bir sütun başlığını buraya sürükleyin",
            [GridStringId.FindControlFindButton] = "Bul",
            [GridStringId.FindControlClearButton] = "Temizle",
            [GridStringId.MenuColumnSortAscending] = "Artan Sırala",
            [GridStringId.MenuColumnSortDescending] = "Azalan Sırala"
        };

        public override string GetLocalizedString(GridStringId id) =>
            Texts.TryGetValue(id, out string? text) ? text : base.GetLocalizedString(id);
    }
}
