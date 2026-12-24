using System.Globalization;
using System.Text;
using System.Text.Json;
using DroneMissionManager.Common;
using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

public sealed record Province(string Name, double Latitude, double Longitude, List<List<(double Lat, double Lon)>> Borders);

public sealed record ProvinceMissions(Province Province, List<Mission> Missions);

// Haritadaki bir nokta: il merkezi, Elazığ'ın bir ilçe merkezi, mahallesi veya önemli bir yeri.
// Koordinatlar OpenStreetMap'teki sabit yerlerdir; İHA'nın canlı konumu değildir.
public sealed record MapPlace(string Name, double Latitude, double Longitude, Province Province, bool IsDistrict)
{
    public string? District { get; init; }       // mahalle ve yerlerde ilçe adı ("Merkez", "Keban"...)
    public bool IsLandmark { get; init; }

    // Kullanıcının girdiği hedef koordinatı (yaklaşık il/ilçe merkezi değil).
    public bool IsExact { get; init; }
    public bool IsNeighborhood => District != null && !IsLandmark;

    public string Label =>
        IsExact ? $"{Latitude:0.00000}, {Longitude:0.00000} ({Province.Name})" :
        IsLandmark ? $"{Name} ({Province.Name} / {District})"
        : IsNeighborhood ? $"{Province.Name} / {District} / {Name} mahallesi"
        : IsDistrict ? $"{Province.Name} / {Name} ilçe merkezi" : $"{Name} il merkezi";

    // Konum kutusunda kullanılan yazım: "Elazığ / Merkez / Harput"
    public string? PathOverride { get; init; }   // il merkezi: "Elazığ / Merkez"

    public string Path => PathOverride ?? (District != null ? $"{Province.Name} / {District} / {Name}"
        : IsDistrict ? $"{Province.Name} / {Name}" : Name);
}

public sealed record PlaceMissions(MapPlace Place, List<Mission> Missions);

// "Kalkış → Hedef" biçimindeki konumdan çıkarılan planlanan rota (canlı GPS değildir).
public sealed record MissionRoute(Mission Mission, MapPlace Origin, MapPlace Destination);

public sealed record RegionShape(string Name, List<List<(double Lat, double Lon)>> Rings)
{
    public (double Lat, double Lon)? Label { get; init; }    // adın yazılacağı iç nokta
}

// Elazığ ve çevresinin ayrıntılı haritası (OpenStreetMap). Koordinatlar ilçe ve
// göl merkezleri gibi sabit coğrafi yerlerdir; İHA konumu değildir.
public sealed record RegionMap(
    MapPlace Center, List<RegionShape> Provinces, List<RegionShape> Lakes,
    List<(bool Main, List<(double Lat, double Lon)> Line)> Roads, List<MapPlace> Districts, List<MapPlace> Places);

// Görevlerin konumu metindir, koordinat tutulmaz. Metinde il adı geçiyorsa görev
// o ilin merkezinde gösterilir; geçmiyorsa haritaya konmaz, tahmin yürütülmez.
public static class ProvinceCatalog
{
    private static readonly Dictionary<string, string> Aliases = new()
    {
        ["afyon"] = "afyonkarahisar", ["antep"] = "gaziantep", ["urfa"] = "sanliurfa",
        ["maras"] = "kahramanmaras", ["izmit"] = "kocaeli", ["adapazari"] = "sakarya",
        ["antakya"] = "hatay", ["icel"] = "mersin", ["dersim"] = "tunceli"
    };

    private static readonly Lazy<List<Province>> Provinces = new(Load);
    private static readonly Lazy<Dictionary<string, Province>> ByName =
        new(() => Provinces.Value.ToDictionary(p => Normalize(p.Name)));

    public static IReadOnlyList<Province> All => Provinces.Value;

    private static readonly Lazy<RegionMap> LazyRegion = new(LoadRegion);
    public static RegionMap Region => LazyRegion.Value;

    public const string RouteArrow = " → ";
    private static readonly StringComparer Turkish = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), true);

    // Konum kutusunun önerileri: il / ilçe / mahalle ve önemli yerler, sonra bütün iller.
    public static IEnumerable<string> Suggestions =>
        Region.Districts.Select(d => $"Elazığ / {d.Name}").Prepend("Elazığ / Merkez")
            .Concat(Region.Places.Where(p => p.IsLandmark).Select(p => p.Path))
            .Concat(Region.Places.Where(p => p.IsNeighborhood).OrderBy(p => p.District != "Merkez").ThenBy(p => p.Path, Turkish).Select(p => p.Path))
            .Concat(All.Select(p => p.Name).Where(n => n != "Elazığ").OrderBy(n => n, Turkish));

    // "Kalkış → Hedef" biçimi; ok yoksa konumun tamamı hedeftir.
    public static (string? Origin, string Destination) SplitRoute(string? location)
    {
        string text = location ?? "";
        foreach (string arrow in new[] { "→", "->", "=>" })
        {
            int index = text.IndexOf(arrow, StringComparison.Ordinal);
            if (index > 0)
                return (text[..index].Trim(), text[(index + arrow.Length)..].Trim());
        }
        return (null, text.Trim());
    }

    public static string JoinRoute(string? origin, string destination) =>
        string.IsNullOrWhiteSpace(origin) ? destination.Trim() : origin.Trim() + RouteArrow + destination.Trim();

    // Görevin haritadaki hedef noktası: girilen koordinat varsa o, yoksa konum metninden
    // bulunan il/ilçe/yer. Hiçbiri yoksa null (tahmin yürütülmez).
    public static MapPlace? Locate(Mission mission) =>
        mission.HasCoordinates ? Exact(mission.Latitude!.Value, mission.Longitude!.Value) : Locate(mission.Location);

    // Koordinatı içeren il (sınır çokgeni), bulunamazsa en yakın il merkezi.
    public static MapPlace? Exact(double latitude, double longitude)
    {
        Province? province = Provinces.Value.FirstOrDefault(p => p.Borders.Any(ring => Contains(ring, latitude, longitude)))
            ?? Provinces.Value.OrderBy(p => Math.Pow(p.Latitude - latitude, 2) + Math.Pow(p.Longitude - longitude, 2)).FirstOrDefault();
        return province == null ? null : new MapPlace("Hedef koordinatı", latitude, longitude, province, false) { IsExact = true };
    }

    private static bool Contains(List<(double Lat, double Lon)> ring, double lat, double lon)
    {
        bool inside = false;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
        {
            if ((ring[i].Lat > lat) != (ring[j].Lat > lat) &&
                lon < (ring[j].Lon - ring[i].Lon) * (lat - ring[i].Lat) / (ring[j].Lat - ring[i].Lat) + ring[i].Lon)
                inside = !inside;
        }
        return inside;
    }

    // Kalkış ve hedefin ikisi de haritada bulunursa planlanan rota döner (düz çizgi, canlı GPS değildir).
    public static MissionRoute? Route(Mission mission)
    {
        (string? origin, string destination) = SplitRoute(mission.Location);
        if (origin == null)
            return null;
        MapPlace? from = LocatePoint(origin), to = mission.HasCoordinates ? Locate(mission) : LocatePoint(destination);
        return from != null && to != null && from.Path != to.Path ? new MissionRoute(mission, from, to) : null;
    }

    // Görevin haritadaki yeri hedef noktasıdır.
    public static MapPlace? Locate(string? location) => LocatePoint(SplitRoute(location).Destination);

    // Konum metnindeki il; Elazığ için ilçe, mahalle ve önemli yer de aranır. "Maden" veya
    // "Cumhuriyet" gibi genel kelimeler için metinde Elazığ da geçmelidir. Önemli yerlerin
    // adları (Harput Kalesi, Keban Barajı...) tek başına da tanınır.
    private static MapPlace? LocatePoint(string? location)
    {
        string text = " " + Normalize(location ?? "") + " ";
        bool mentionsElazig = text.Contains(" elazig ");
        MapPlace? place = Region.Places
            .Where(p => text.Contains(" " + Normalize(p.Name).Trim() + " ") && (p.IsLandmark || mentionsElazig))
            .OrderByDescending(p => p.District != null && text.Contains(" " + Normalize(p.District).Trim() + " "))
            .ThenByDescending(p => p.IsLandmark)
            .ThenByDescending(p => p.Name.Length)
            .FirstOrDefault();
        if (place != null)
            return place;

        Province? province = Find(location);
        string[] words = Normalize(location ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool elazig = province?.Name == Region.Center.Province.Name;
        if (province == null || elazig)
        {
            MapPlace? district = Region.Districts.FirstOrDefault(d =>
                words.Contains(Normalize(d.Name).Trim()) && (elazig || Normalize(d.Name).Trim() != "maden"));
            if (district != null)
                return district;
        }
        if (elazig)
            return Region.Center;     // il merkezi için OpenStreetMap koordinatı kullanılır
        return province == null ? null : new MapPlace(province.Name, province.Latitude, province.Longitude, province, false);
    }

    public static List<PlaceMissions> GroupByPlace(IEnumerable<Mission> missions) =>
        missions.Select(mission => (Mission: mission, Place: Locate(mission)))
            .Where(item => item.Place != null)
            .GroupBy(item => item.Place!.Label)
            .Select(group => new PlaceMissions(group.First().Place!, group.Select(item => item.Mission).ToList()))
            .ToList();

    public static Province? Find(string? location)
    {
        foreach (string word in Normalize(location ?? "")
                     .Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (ByName.Value.TryGetValue(Aliases.GetValueOrDefault(word, word), out Province? province))
                return province;
        }
        return null;
    }

    public static List<ProvinceMissions> Group(IEnumerable<Mission> missions) =>
        missions.Select(mission => (Mission: mission, Province: mission.HasCoordinates ? Locate(mission)?.Province : Find(SplitRoute(mission.Location).Destination)))
            .Where(item => item.Province != null)
            .GroupBy(item => item.Province!)
            .Select(group => new ProvinceMissions(group.Key, group.Select(item => item.Mission).ToList()))
            .ToList();

    // "İzmir/Çeşme" -> "izmir cesme"
    private static string Normalize(string text)
    {
        string lower = text.ToLower(CultureInfo.GetCultureInfo("tr-TR")).Replace('ı', 'i');
        StringBuilder result = new();
        foreach (char letter in lower.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
                result.Append(char.IsLetter(letter) ? letter : ' ');
        }
        return result.ToString();
    }

    private static List<(double, double)> Points(JsonElement ring) =>
        ring.EnumerateArray().Select(point => (point[1].GetDouble(), point[0].GetDouble())).ToList();

    private static RegionMap LoadRegion()
    {
        using JsonDocument document = JsonDocument.Parse(AppResources.Read("elazig.json"));
        JsonElement root = document.RootElement;
        Province elazig = All.First(p => Normalize(p.Name).Trim() == "elazig");
        JsonElement center = root.GetProperty("center");
        List<RegionShape> Shapes(string name) => root.GetProperty(name).EnumerateArray().Select(item =>
            new RegionShape(item.GetProperty("name").GetString()!,
                item.GetProperty("rings").EnumerateArray().Select(Points).ToList())
            {
                Label = item.TryGetProperty("label", out JsonElement label)
                    ? (label[0].GetDouble(), label[1].GetDouble()) : null
            }).ToList();

        return new RegionMap(
            new MapPlace("Elazığ", center.GetProperty("lat").GetDouble(), center.GetProperty("lon").GetDouble(), elazig, false)
                { PathOverride = "Elazığ / Merkez" },
            Shapes("provinces"), Shapes("lakes"),
            root.GetProperty("roads").EnumerateArray()
                .Select(item => (item.GetProperty("main").GetBoolean(), Points(item.GetProperty("line")))).ToList(),
            root.GetProperty("districts").EnumerateArray().Select(item => new MapPlace(
                item.GetProperty("name").GetString()!, item.GetProperty("lat").GetDouble(),
                item.GetProperty("lon").GetDouble(), elazig, true)).ToList(),
            root.TryGetProperty("places", out JsonElement places)
                ? places.EnumerateArray().Select(item => new MapPlace(
                    item.GetProperty("name").GetString()!, item.GetProperty("lat").GetDouble(),
                    item.GetProperty("lon").GetDouble(), elazig, false)
                {
                    District = item.GetProperty("district").GetString(),
                    IsLandmark = item.GetProperty("kind").GetString() == "yer"
                }).ToList()
                : new List<MapPlace>());
    }

    private static List<Province> Load()
    {
        using JsonDocument document = JsonDocument.Parse(AppResources.Read("turkey.json"));
        return document.RootElement.EnumerateArray().Select(item => new Province(
            item.GetProperty("name").GetString()!,
            item.GetProperty("lat").GetDouble(),
            item.GetProperty("lon").GetDouble(),
            item.GetProperty("rings").EnumerateArray()
                .Select(ring => ring.EnumerateArray()
                    .Select(point => (point[1].GetDouble(), point[0].GetDouble())).ToList())
                .ToList())).ToList();
    }
}
