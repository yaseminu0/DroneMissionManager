using DevExpress.Utils.Svg;
using DroneMissionManager.Common;

namespace DroneMissionManager.Forms;

// Vektörel (SVG) simgeler; her ekran ölçeğinde nettir.
internal static class AppIcons
{
    public const string Drone = "drone.svg";             // uygulamanın logosu
    public const string DroneImage = "drone-image.svg";  // İHA kartlarındaki standart görsel

    // İnce çizgili simgeler (LineIcons); rengi temaya göre üretilir.
    public const string Dashboard = "dashboard";
    public const string DroneLine = "drone";
    public const string Mission = "mission";
    public const string Flight = "flight";
    public const string FlightLog = "log";
    public const string Assistant = "assistant";
    public const string Report = "report";
    public const string Settings = "settings";
    public const string About = "about";
    public const string Maintenance = "maintenance";
    public const string Search = "search";
    public const string Monitor = "monitor";
    public const string Users = "users";
    public const string User = "user";
    public const string Bell = "bell";
    public const string Help = "help";
    public const string Filter = "filter";
    public const string Cards = "cards";
    public const string Table = "table";
    public const string Timeline = "timeline";
    public const string Csv = "csv";
    public const string Add = "add";
    public const string Edit = "edit";
    public const string Delete = "delete";
    public const string Clear = "clear";
    public const string Refresh = "refresh";
    public const string Print = "print";
    public const string Pdf = "pdf";
    public const string Excel = "excel";
    public const string ZoomIn = "zoomin";
    public const string ZoomOut = "zoomout";
    public const string Previous = "previous";
    public const string Next = "next";
    public const string Sidebar = "sidebar";
    public const string Theme = "theme";
    public const string Database = "database";
    public const string Healthy = "healthy";
    public const string Offline = "offline";
    public const string Waiting = "wait";
    public const string Duration = "clock";
    public const string Gauge = "gauge";
    public const string Key = "key";
    public const string Eye = "eye";
    public const string EyeOff = "eyeoff";
    public const string SignOut = "signout";
    public const string Send = "send";
    public const string Copy = "copy";
    public const string Target = "target";
    public const string Map = "map";
    public const string Shield = "shield";
    public const string Battery = "battery";
    public const string Calendar = "calendar";
    public const string Pin = "pin";
    public const string Check = "check";
    public const string Lock = "lock";
    public const string Globe = "globe";

    private static readonly Dictionary<(string, Color), SvgImage> Cache = new();

    // Varsayılan renk: koyu temada gümüş, açık temada lacivert.
    public static SvgImage Get(string name) => Get(name, UiTheme.IconColor);

    public static SvgImage Get(string name, Color color)
    {
        bool line = LineIcons.Shapes.ContainsKey(name);
        if (!line)
            color = Color.Empty;    // logo ve görseller kendi renkleriyle çizilir
        if (!Cache.TryGetValue((name, color), out SvgImage? image))
        {
            byte[] bytes = line
                ? System.Text.Encoding.UTF8.GetBytes(LineIcons.Build(name, color))
                : AppResources.Read(name);
            using MemoryStream stream = new(bytes);
            Cache[(name, color)] = image = SvgImage.FromStream(stream);
        }
        return image;
    }
}
