using DevExpress.Images;
using DevExpress.Utils.Svg;
using DroneMissionManager.Common;

namespace DroneMissionManager.Forms;

// DevExpress ile gelen vektörel (SVG) simgeler; her ekran ölçeğinde nettir.
internal static class AppIcons
{
    private const string Builder = "svgimages/icon%20builder/";
    private const string Business = "svgimages/business%20objects/";

    public const string Dashboard = Business + "bo_dashboard.svg";
    public const string Drone = "drone.svg";             // uygulamaya özel simge
    public const string DroneImage = "drone-image.svg";  // tüm İHA kartlarındaki standart görsel
    public const string Mission = Business + "bo_task.svg";
    public const string Flight = Business + "bo_scheduler.svg";
    public const string FlightLog = Business + "bo_audit_changehistory.svg";
    public const string Assistant = Builder + "actions_question.svg";
    public const string Report = Business + "bo_report.svg";
    public const string Settings = Builder + "actions_settings.svg";
    public const string About = Builder + "actions_info.svg";

    public const string Maintenance = "maintenance.svg";
    public const string Search = "svgimages/find/find.svg";
    public const string Monitor = "svgimages/dashboards/gauges.svg";
    public const string Bell = Builder + "actions_bell.svg";
    public const string Help = "svgimages/outlook%20inspired/about.svg";
    public const string Filter = "svgimages/dashboards/filterquery.svg";
    public const string Cards = "svgimages/dashboards/cards.svg";
    public const string Table = "svgimages/dashboards/grid.svg";
    public const string Timeline = "svgimages/scheduling/timelineview.svg";
    public const string Csv = "svgimages/export/exporttocsv.svg";

    public const string Add = Builder + "actions_add.svg";
    public const string Edit = Builder + "actions_edit.svg";
    public const string Delete = Builder + "actions_trash.svg";
    public const string Clear = Builder + "actions_clear.svg";
    public const string Refresh = Builder + "actions_refresh.svg";
    public const string Print = Builder + "actions_print.svg";
    public const string Pdf = "svgimages/export/exporttopdf.svg";
    public const string Excel = "svgimages/export/exporttoxlsx.svg";
    public const string ZoomIn = "svgimages/diagramicons/zoomin.svg";
    public const string ZoomOut = "svgimages/diagramicons/zoomout.svg";
    public const string Previous = Builder + "actions_arrow1left.svg";
    public const string Next = Builder + "actions_arrow1right.svg";
    public const string Theme = "svgimages/diagramicons/colors.svg";
    public const string Database = Builder + "actions_database.svg";
    public const string Healthy = Builder + "actions_checkcircled.svg";
    public const string Waiting = "svgimages/scheduling/time.svg";
    public const string Duration = Builder + "actions_clock.svg";

    private static readonly Dictionary<string, SvgImage> Own = new();

    public static SvgImage Get(string name)
    {
        if (name.Contains('/'))
            return ImageResourceCache.Default.GetSvgImage(name);   // DevExpress simgesi

        if (!Own.TryGetValue(name, out SvgImage? image))
        {
            using MemoryStream stream = new(AppResources.Read(name));
            Own[name] = image = SvgImage.FromStream(stream);
        }
        return image;
    }
}
