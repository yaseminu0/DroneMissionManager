using System.Globalization;
using System.Text;
using System.Text.Json;
using DroneMissionManager.Common;
using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

public sealed record Province(string Name, double Latitude, double Longitude, List<List<(double Lat, double Lon)>> Borders);

public sealed record ProvinceMissions(Province Province, List<Mission> Missions);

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
