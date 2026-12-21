namespace DroneMissionManager.Forms;

// Uygulamanın ince çizgili simge takımı (24x24 ızgara). Renk temadan gelir; aynı
// simge koyu ve açık temada ayrı ayrı üretilir.
internal static class LineIcons
{
    public static readonly IReadOnlyDictionary<string, string> Shapes = new Dictionary<string, string>
    {
        ["dashboard"] = "<rect x='3.5' y='3.5' width='7' height='7' rx='1.6'/><rect x='13.5' y='3.5' width='7' height='7' rx='1.6'/><rect x='3.5' y='13.5' width='7' height='7' rx='1.6'/><rect x='13.5' y='13.5' width='7' height='7' rx='1.6'/>",
        ["drone"] = "<rect x='9' y='9.5' width='6' height='5' rx='1.8'/><path d='M9.5 10 L6.6 7.1 M14.5 10 L17.4 7.1 M9.5 14 L6.6 16.9 M14.5 14 L17.4 16.9'/><circle cx='5.2' cy='5.7' r='2.6'/><circle cx='18.8' cy='5.7' r='2.6'/><circle cx='5.2' cy='18.3' r='2.6'/><circle cx='18.8' cy='18.3' r='2.6'/>",
        ["mission"] = "<rect x='5' y='4.5' width='14' height='16.5' rx='2'/><path d='M9 4.5 V3 H15 V4.5 M9 13 L11 15 L15.5 10.5'/>",
        ["flight"] = "<circle cx='5.5' cy='18' r='2'/><circle cx='18.5' cy='6' r='2'/><path d='M7.5 18 H15 C17 18 18.5 16.5 18.5 14.8 C18.5 13 17 11.6 15 11.6 H9 C7 11.6 5.5 10.2 5.5 8.4 C5.5 6.6 7 6 9 6 H16.5'/>",
        ["log"] = "<rect x='4.5' y='3.5' width='15' height='17' rx='2'/><path d='M8.5 8 H15.5 M8.5 12 H15.5 M8.5 16 H12.5'/>",
        ["maintenance"] = "<path d='M14.7 6.3 a1 1 0 0 0 0 1.4 l1.6 1.6 a1 1 0 0 0 1.4 0 l3.6-3.6 a6 6 0 0 1-7.9 7.9 l-6.9 6.9 a2.1 2.1 0 0 1-3-3 l6.9-6.9 a6 6 0 0 1 7.9-7.9 z'/>",
        ["search"] = "<circle cx='10.5' cy='10.5' r='6.5'/><path d='M15.5 15.5 L20.5 20.5'/>",
        ["assistant"] = "<path d='M12 3.5 L13.8 9.2 L19.5 11 L13.8 12.8 L12 18.5 L10.2 12.8 L4.5 11 L10.2 9.2 Z'/><path d='M18.5 16.5 V20.5 M16.5 18.5 H20.5'/>",
        ["report"] = "<path d='M4 3.5 V20 H20.5'/><path d='M8.5 16.5 V12 M12.5 16.5 V8 M16.5 16.5 V10.5'/>",
        ["monitor"] = "<path d='M3 12.5 H7 L9.5 5.5 L14 19 L16.5 12.5 H21'/>",
        ["settings"] = "<path d='M4 7 H12.5 M16.5 7 H20 M4 17 H7.5 M11.5 17 H20'/><circle cx='14.5' cy='7' r='2'/><circle cx='9.5' cy='17' r='2'/>",
        ["about"] = "<circle cx='12' cy='12' r='8.5'/><path d='M12 11 V16.5 M12 7.8 V8'/>",
        ["users"] = "<circle cx='9' cy='8' r='3.4'/><path d='M3 20 C3 16.5 5.7 14 9 14 C12.3 14 15 16.5 15 20'/><path d='M15.5 4.8 A3.3 3.3 0 0 1 15.5 11.2 M17.8 14.4 C19.8 15.2 21 17.3 21 20'/>",
        ["user"] = "<circle cx='12' cy='8' r='4'/><path d='M4.5 20.5 C5 16.5 8 14.2 12 14.2 C16 14.2 19 16.5 19.5 20.5'/>",
        ["bell"] = "<path d='M6 10.5 A6 6 0 0 1 18 10.5 C18 15.5 20 17 20 17 H4 C4 17 6 15.5 6 10.5 Z'/><path d='M10 20.2 H14'/>",
        ["help"] = "<circle cx='12' cy='12' r='8.5'/><path d='M9.6 9.6 A2.5 2.5 0 1 1 13.1 11.9 C12.4 12.3 12 12.8 12 13.6 M12 16.6 V16.8'/>",
        ["filter"] = "<path d='M4 5 H20 L14 12.5 V19 L10 17 V12.5 Z'/>",
        ["cards"] = "<rect x='3.5' y='5' width='7.5' height='14' rx='1.6'/><rect x='13' y='5' width='7.5' height='14' rx='1.6'/>",
        ["table"] = "<rect x='3.5' y='5' width='17' height='14' rx='1.6'/><path d='M3.5 10 H20.5 M9.5 10 V19'/>",
        ["timeline"] = "<path d='M3 12 H21'/><circle cx='7.5' cy='12' r='2.2'/><circle cx='16.5' cy='12' r='2.2'/><path d='M7.5 9.8 V5.5 M16.5 14.2 V18.5'/>",
        ["csv"] = "<path d='M6 3.5 H14 L18.5 8 V20.5 H6 Z M14 3.5 V8 H18.5'/><path d='M9 12.5 H15.5 M9 16 H15.5'/>",
        ["pdf"] = "<path d='M6 3.5 H14 L18.5 8 V20.5 H6 Z M14 3.5 V8 H18.5'/><path d='M12.2 10.5 V17 M9.5 14.5 L12.2 17.2 L14.9 14.5'/>",
        ["excel"] = "<path d='M6 3.5 H14 L18.5 8 V20.5 H6 Z M14 3.5 V8 H18.5'/><path d='M9.5 11.5 L15 17 M15 11.5 L9.5 17'/>",
        ["add"] = "<path d='M12 5 V19 M5 12 H19'/>",
        ["edit"] = "<path d='M4.5 19.5 L5.5 15.5 L15.8 5.2 A2 2 0 0 1 18.8 8.2 L8.5 18.5 Z M14.2 6.8 L17.2 9.8'/>",
        ["delete"] = "<path d='M4.5 7 H19.5 M9.5 7 V4.5 H14.5 V7 M6.5 7 L7.5 20 H16.5 L17.5 7 M10.3 11 V16 M13.7 11 V16'/>",
        ["clear"] = "<path d='M6.5 6.5 L17.5 17.5 M17.5 6.5 L6.5 17.5'/>",
        ["refresh"] = "<path d='M19.5 11 A7.5 7.5 0 0 0 6.2 6.9 L4.5 8.6 M4.5 4.5 V8.6 H8.6 M4.5 13 A7.5 7.5 0 0 0 17.8 17.1 L19.5 15.4 M19.5 19.5 V15.4 H15.4'/>",
        ["print"] = "<path d='M7 8 V3.5 H17 V8 M7 17 H4 V8.5 H20 V17 H17'/><rect x='7' y='13.5' width='10' height='7'/>",
        ["zoomin"] = "<circle cx='10.5' cy='10.5' r='6.5'/><path d='M15.5 15.5 L20.5 20.5 M10.5 7.8 V13.2 M7.8 10.5 H13.2'/>",
        ["zoomout"] = "<circle cx='10.5' cy='10.5' r='6.5'/><path d='M15.5 15.5 L20.5 20.5 M7.8 10.5 H13.2'/>",
        ["previous"] = "<path d='M14.5 5.5 L8 12 L14.5 18.5'/>",
        ["next"] = "<path d='M9.5 5.5 L16 12 L9.5 18.5'/>",
        ["sidebar"] = "<rect x='3.5' y='4.5' width='17' height='15' rx='2'/><path d='M9.5 4.5 V19.5'/>",
        ["theme"] = "<path d='M20 14.5 A8 8 0 1 1 9.5 4 A6.5 6.5 0 0 0 20 14.5 Z'/>",
        ["database"] = "<ellipse cx='12' cy='6' rx='7' ry='2.8'/><path d='M5 6 V18 C5 19.5 8 20.8 12 20.8 C16 20.8 19 19.5 19 18 V6 M5 12 C5 13.5 8 14.8 12 14.8 C16 14.8 19 13.5 19 12'/>",
        ["healthy"] = "<circle cx='12' cy='12' r='8.5'/><path d='M8.3 12.2 L10.9 14.8 L15.8 9.6'/>",
        ["offline"] = "<circle cx='12' cy='12' r='8.5'/><path d='M9 9 L15 15 M15 9 L9 15'/>",
        ["clock"] = "<circle cx='12' cy='12' r='8.5'/><path d='M12 7.5 V12 L15 14'/>",
        ["gauge"] = "<path d='M4 17 A8.5 8.5 0 1 1 20 17'/><path d='M12 14 L15.5 9.5'/><circle cx='12' cy='14.5' r='1.3'/>",
        ["key"] = "<circle cx='8' cy='15.5' r='4'/><path d='M10.9 12.6 L19 4.5 M15.8 7.7 L18.3 10.2'/>",
        ["eye"] = "<path d='M2.5 12 C4.5 8 8 5.5 12 5.5 C16 5.5 19.5 8 21.5 12 C19.5 16 16 18.5 12 18.5 C8 18.5 4.5 16 2.5 12 Z'/><circle cx='12' cy='12' r='3'/>",
        ["eyeoff"] = "<path d='M4 4 L20 20 M10 5.7 C10.6 5.6 11.3 5.5 12 5.5 C16 5.5 19.5 8 21.5 12 C20.9 13.2 20.1 14.3 19.2 15.2 M6.3 7.3 C4.7 8.5 3.4 10.1 2.5 12 C4.5 16 8 18.5 12 18.5 C13.9 18.5 15.7 17.9 17.2 16.9'/>",
        ["signout"] = "<path d='M10 4 H5.5 V20 H10 M15 8 L19 12 L15 16 M19 12 H9'/>",
        ["send"] = "<path d='M20.5 3.5 L10 14 M20.5 3.5 L14 20.5 L10 14 L3.5 10 Z'/>",
        ["copy"] = "<rect x='8.5' y='8.5' width='11' height='11' rx='1.8'/><path d='M15.5 8.5 V5.5 C15.5 4.9 15.1 4.5 14.5 4.5 H5.5 C4.9 4.5 4.5 4.9 4.5 5.5 V14.5 C4.5 15.1 4.9 15.5 5.5 15.5 H8.5'/>",
        ["target"] = "<circle cx='12' cy='12' r='7.5'/><circle cx='12' cy='12' r='2.5'/><path d='M12 2.5 V5 M12 19 V21.5 M2.5 12 H5 M19 12 H21.5'/>",
        ["map"] = "<path d='M3.5 6.5 L9 4.5 L15 6.5 L20.5 4.5 V17.5 L15 19.5 L9 17.5 L3.5 19.5 Z M9 4.5 V17.5 M15 6.5 V19.5'/>",
        ["shield"] = "<path d='M12 3 L19.5 6 V11.5 C19.5 16.2 16.3 19.5 12 21 C7.7 19.5 4.5 16.2 4.5 11.5 V6 Z'/><path d='M8.8 12 L11 14.2 L15.4 9.8'/>",
        ["battery"] = "<rect x='3' y='7.5' width='16' height='9' rx='2'/><path d='M21 10.5 V13.5 M6.5 10.5 V13.5 M9.5 10.5 V13.5'/>",
        ["calendar"] = "<rect x='4' y='5' width='16' height='15.5' rx='2'/><path d='M4 9.5 H20 M8.5 3 V6.5 M15.5 3 V6.5'/>",
        ["pin"] = "<path d='M12 21 C12 21 5 15 5 10 A7 7 0 0 1 19 10 C19 15 12 21 12 21 Z'/><circle cx='12' cy='10' r='2.5'/>",
        ["wait"] = "<path d='M7 3.5 H17 M7 20.5 H17 M8 3.5 C8 8 12 9.5 12 12 C12 14.5 8 16 8 20.5 M16 3.5 C16 8 12 9.5 12 12 C12 14.5 16 16 16 20.5'/>",
        ["check"] = "<path d='M5 12.5 L10 17.5 L19 7.5'/>",
        ["lock"] = "<rect x='5' y='10.5' width='14' height='10' rx='2'/><path d='M8 10.5 V7.5 A4 4 0 0 1 16 7.5 V10.5'/>",
        ["globe"] = "<circle cx='12' cy='12' r='8.5'/><path d='M3.5 12 H20.5 M12 3.5 C14.5 6 15.5 9 15.5 12 C15.5 15 14.5 18 12 20.5 C9.5 18 8.5 15 8.5 12 C8.5 9 9.5 6 12 3.5 Z'/>"
    };

    public static string Build(string shape, Color color, float strokeWidth = 1.7F) =>
        "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'>" +
        $"<g fill='none' stroke='{ColorTranslator.ToHtml(color)}' stroke-width='{strokeWidth.ToString(System.Globalization.CultureInfo.InvariantCulture)}' " +
        $"stroke-linecap='round' stroke-linejoin='round'>{Shapes[shape]}</g></svg>";
}
