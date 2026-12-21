using System.Collections;
using System.ComponentModel;
using DevExpress.Drawing;
using DevExpress.Drawing.Printing;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Reports;

namespace DroneMissionManager.Printing;

// Report sınıflarının (veri) basılabilir A4 belgesi (görünüm).
// Tek tasarım, sütunları rapordan aldığı için beş raporun hepsine uyar.
public sealed class PrintableReport : XtraReport
{
    private const string FontName = "Segoe UI";
    private const int PortraitColumnLimit = 5;

    // Kâğıt her temada beyazdır; bu yüzden renkler ekran temasından bağımsızdır.
    private static readonly Color Ink = ColorTranslator.FromHtml("#172B46");
    private static readonly Color MutedInk = ColorTranslator.FromHtml("#64758B");
    private static readonly Color Accent = ColorTranslator.FromHtml("#1F64AE");
    private static readonly Color Line = ColorTranslator.FromHtml("#D8E1EC");
    private static readonly Color Stripe = ColorTranslator.FromHtml("#F3F6FA");

    private readonly float contentWidth;

    public PrintableReport(Report report, DataSnapshot data)
    {
        IList rows = report.BuildRows(data);
        float[] widths = ColumnWeights(report.ColumnSpecs, rows);

        DisplayName = report.Title;
        Font = new DXFont(FontName, 9F);
        PaperKind = DXPaperKind.A4;
        Landscape = report.ColumnSpecs.Count > PortraitColumnLimit;
        Margins = new DXMargins(50, 50, 45, 45);
        contentWidth = PageWidth - Margins.Left - Margins.Right;
        ExportOptions.Pdf.DocumentOptions.Title = report.Title;
        ExportOptions.Pdf.DocumentOptions.Application = "DroneMissionManager";

        XRControlStyle stripe = new() { Name = "Stripe", BackColor = Stripe };
        StyleSheet.Add(stripe);

        DataSource = rows;
        Bands.AddRange(new Band[]
        {
            new TopMarginBand { HeightF = 45 },
            CreateTitleBand(report, rows.Count, report.BuildFacts(data)),
            CreateColumnHeader(report.ColumnSpecs, widths),
            CreateDetail(report.ColumnSpecs, widths, stripe.Name),
            CreatePageFooter(),
            new BottomMarginBand { HeightF = 45 }
        });

        if (rows.Count == 0)
            Bands.Add(CreateEmptyNote());
    }

    private ReportHeaderBand CreateTitleBand(Report report, int count, IReadOnlyList<ReportFact> facts)
    {
        ReportHeaderBand band = new() { HeightF = 150 };
        band.Controls.Add(CreateLabel("DRONEMISSIONMANAGER · İHA FİLO VE GÖREV YÖNETİMİ", 0, 0, 8F, DXFontStyle.Bold, Accent));
        band.Controls.Add(CreateLabel(report.Title, 0, 18, 20F, DXFontStyle.Bold, Ink, 40));
        band.Controls.Add(CreateLabel(
            $"Oluşturulma: {DateTime.Now:dd.MM.yyyy HH:mm}   |   Kayıt sayısı: {count}",
            0, 58, 9F, DXFontStyle.Regular, MutedInk));

        if (facts.Count == 0)
        {
            band.HeightF = 90;
            return band;
        }

        // Özet kutuları: her bilgi eşit genişlikte.
        float width = contentWidth / facts.Count;
        for (int i = 0; i < facts.Count; i++)
        {
            XRPanel box = new()
            {
                LocationF = new PointF(i * width, 88),
                SizeF = new SizeF(width - (i == facts.Count - 1 ? 0 : 8), 50),
                BackColor = Stripe,
                Borders = BorderSide.Left,
                BorderColor = Accent,
                BorderWidth = 3
            };
            XRLabel value = CreateLabel(facts[i].Value, 10, 4, 13F, DXFontStyle.Bold, Ink, 24);
            XRLabel label = CreateLabel(facts[i].Label, 10, 28, 8F, DXFontStyle.Regular, MutedInk, 18);
            foreach (XRLabel text in new[] { value, label })
            {
                text.WidthF = box.WidthF - 14;
                text.Borders = BorderSide.None;
                box.Controls.Add(text);
            }
            band.Controls.Add(box);
        }
        return band;
    }

    private PageHeaderBand CreateColumnHeader(IReadOnlyList<ColumnSpec> columns, float[] widths)
    {
        XRTable table = CreateTable(columns, widths, (cell, column) => cell.Text = column.Caption);
        table.BackColor = Accent;
        table.ForeColor = Color.White;
        table.Font = new DXFont(FontName, 9F, DXFontStyle.Bold);

        PageHeaderBand band = new() { HeightF = table.HeightF };   // her sayfada yinelenir
        band.Controls.Add(table);
        return band;
    }

    private DetailBand CreateDetail(IReadOnlyList<ColumnSpec> columns, float[] widths, string oddStyle)
    {
        XRTable table = CreateTable(columns, widths, (cell, column) =>
        {
            cell.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", $"[{column.Field}]"));
            if (column.IsDate)
                cell.TextFormatString = "{0:dd.MM.yyyy HH:mm}";
        });
        table.ForeColor = Ink;
        table.Borders = BorderSide.Bottom;
        table.BorderColor = Line;
        table.OddStyleName = oddStyle;

        DetailBand band = new() { HeightF = table.HeightF, KeepTogether = true };
        band.Controls.Add(table);
        return band;
    }

    private PageFooterBand CreatePageFooter()
    {
        PageFooterBand band = new() { HeightF = 28 };
        band.Controls.Add(CreateLabel(
            "İHA Görev Planlama ve Uçuş Kayıt Yönetimi", 0, 8, 8F, DXFontStyle.Regular, MutedInk));
        band.Controls.Add(new XRPageInfo
        {
            PageInfo = PageInfo.NumberOfTotal,
            TextFormatString = "Sayfa {0} / {1}",
            LocationF = new PointF(contentWidth - 200, 8),
            SizeF = new SizeF(200, 18),
            Font = new DXFont(FontName, 8F),
            ForeColor = MutedInk,
            TextAlignment = TextAlignment.MiddleRight
        });
        return band;
    }

    private ReportFooterBand CreateEmptyNote()
    {
        ReportFooterBand band = new() { HeightF = 50 };
        band.Controls.Add(CreateLabel(
            "Bu rapor için henüz kayıt bulunmuyor.", 0, 14, 10F, DXFontStyle.Regular, MutedInk));
        return band;
    }

    private XRTable CreateTable(
        IReadOnlyList<ColumnSpec> columns, float[] weights, Action<XRTableCell, ColumnSpec> fill)
    {
        XRTableRow row = new() { HeightF = 26 };
        for (int i = 0; i < columns.Count; i++)
        {
            XRTableCell cell = new()
            {
                Weight = weights[i],
                Padding = new PaddingInfo(6, 6, 4, 4, 100),
                TextAlignment = TextAlignment.MiddleLeft,
                Multiline = true
            };
            fill(cell, columns[i]);
            row.Cells.Add(cell);
        }

        XRTable table = new();
        table.BeginInit();
        table.LocationF = new PointF(0, 0);
        table.SizeF = new SizeF(contentWidth, 26);
        table.Rows.Add(row);
        table.EndInit();
        return table;
    }

    private XRLabel CreateLabel(
        string text, float x, float y, float size, DXFontStyle style, Color color, float height = 18) => new()
    {
        Text = text,
        LocationF = new PointF(x, y),
        SizeF = new SizeF(contentWidth - 210, height),
        Font = new DXFont(FontName, size, style),
        ForeColor = color,
        TextAlignment = TextAlignment.MiddleLeft,
        CanGrow = false
    };

    // Sütun genişliği, başlık ve verinin en uzun metnine göre paylaştırılır.
    private static float[] ColumnWeights(IReadOnlyList<ColumnSpec> columns, IList rows)
    {
        const int MinimumLength = 8;
        const int MaximumLength = 30;
        const int DateLength = 17;

        PropertyDescriptorCollection? properties =
            rows.Count == 0 ? null : TypeDescriptor.GetProperties(rows[0]!);

        return columns.Select(column =>
        {
            int longest = column.Caption.Length;
            if (column.IsDate)
                longest = DateLength;
            else if (properties?[column.Field] is PropertyDescriptor property)
                longest = Math.Max(longest, rows.Cast<object>()
                    .Max(row => property.GetValue(row)?.ToString()?.Length ?? 0));
            return (float)Math.Clamp(longest, MinimumLength, MaximumLength);
        }).ToArray();
    }
}
