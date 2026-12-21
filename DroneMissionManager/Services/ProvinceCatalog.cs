using System.Globalization;
using System.Text;
using System.Text.Json;
using DroneMissionManager.Common;
using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

public sealed record Province(string Name, double Latitude, double Longitude, List<List<(double Lat, double Lon)>> Borders);

public sealed record ProvinceMissions(Province Province, List<Mission> Missions);

// Haritadaki bir nokta: il merkezi veya Elazığ'ın bir ilçe merkezi.
public sealed record MapPlace(string Name, double Latitude, double Longitude, Province Province, bool IsDistrict)
{
    public string Label => IsDistrict ? $"{Province.Name} / {Name} ilçe merkezi" : $"{Name} il merkezi";
}

public sealed record PlaceMissions(MapPlace Place, List<Mission> Missions);

public sealed record RegionShape(string Name, List<List<(double Lat, double Lon)>> Rings)
{
    public (double Lat, double Lon)? Label { get; init; }    // adın yazılacağı iç nokta
}

// Elazığ ve çevresinin ayrıntılı haritası (OpenStreetMap). Koordinatlar ilçe ve
// göl merkezleri gibi sabit coğrafi yerlerdir; İHA konumu değildir.
public sealed record RegionMap(
    MapPlace Center, List<RegionShape> Provinces, List<RegionShape> Lakes,
    List<(bool Main, List<(double Lat, double Lon)> Line)> Roads, List<MapPlace> Districts);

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

    // Konum kutusunun önerileri: Elazığ ilçeleri ve bütün iller.
    public static IEnumerable<string> Suggestions =>
        Region.Districts.Select(d => $"Elazığ / {d.Name}").Prepend("Elazığ / Merkez")
            .Concat(All.Select(p => p.Name).Where(n => n != "Elazığ").OrderBy(n => n, StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), true)));

    // Konum metnindeki il, Elazığ için ilçe de aranır. "Maden" gibi genel bir kelime
    // ilçe sayılmak için metinde Elazığ da geçmelidir.
    public static MapPlace? Locate(string? location)
    {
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
        missions.Select(mission => (Mission: mission, Place: Locate(mission.Location)))
            .Where(item => item.Place != null)
            .GroupBy(item => (item.Place!.Name, item.Place.IsDistrict))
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
        missions.Select(mission => (Mission: mission, Province: Find(mission.Location)))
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
            new MapPlace("Elazığ", center.GetProperty("lat").GetDouble(), center.GetProperty("lon").GetDouble(), elazig, false),
            Shapes("provinces"), Shapes("lakes"),
            root.GetProperty("roads").EnumerateArray()
                .Select(item => (item.GetProperty("main").GetBoolean(), Points(item.GetProperty("line")))).ToList(),
            root.GetProperty("districts").EnumerateArray().Select(item => new MapPlace(
                item.GetProperty("name").GetString()!, item.GetProperty("lat").GetDouble(),
                item.GetProperty("lon").GetDouble(), elazig, true)).ToList());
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
