// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Text.Json;

namespace NetMapLib;

public sealed record MapCoordinate(double Longitude, double Latitude);

public sealed record MapCountry(string Code, string Name, MapCoordinate Label, IReadOnlyList<MapCoordinate[]> Rings, string ChineseName = "", int LabelRank = 6);

public sealed record MapCity(string Name, string ChineseName, string CountryCode, MapCoordinate Location, int Rank, bool Capital);

public sealed record ProjectedMapRing(IReadOnlyList<MapPoint> Points, double Left, double Top, double Right, double Bottom)
{
    public bool Intersects(double offset, double left, double top, double right, double bottom) =>
        Right + offset >= left && Left + offset <= right && Bottom >= top && Top <= bottom;
}

public sealed record MapOverview(IReadOnlyList<MapCountry> Countries, IReadOnlyList<MapCountry> Labels, IReadOnlyList<ProjectedMapRing> Outlines);

public sealed record MapDetail(IReadOnlyList<MapCountry> Countries, IReadOnlyList<MapCoordinate[]> Coastlines, IReadOnlyList<MapCity> Cities, IReadOnlyList<ProjectedMapRing> CountryOutlines, IReadOnlyList<ProjectedMapRing> CoastlineOutlines);

public static class WorldMap
{
    private static readonly Lazy<IReadOnlyList<MapCountry>> Data = new(Load);
    private static readonly Lazy<IReadOnlyList<MapCountry>> Labels = new(LoadLabels);
    private static readonly Lazy<MapDetail> Detail = new(LoadDetail);
    private static readonly Lazy<Task<MapOverview>> OverviewTask = new(() => Task.Run(() => new MapOverview(Data.Value, Labels.Value, Project(Data.Value.SelectMany(country => country.Rings)))));
    private static readonly Lazy<Task<MapDetail>> DetailTask = new(() => Task.Run(() => Detail.Value));

    public static IReadOnlyList<MapCountry> Countries => Data.Value;

    public static IReadOnlyList<MapCountry> DetailedCountries => Detail.Value.Countries;

    public static IReadOnlyList<MapCoordinate[]> Coastlines => Detail.Value.Coastlines;

    public static IReadOnlyList<MapCity> Cities => Detail.Value.Cities;

    // Cancellation belongs to each caller's wait, never to the shared resource load.
    public static Task<MapOverview> LoadOverviewAsync() => OverviewTask.Value;

    public static Task<MapDetail> LoadDetailAsync() => DetailTask.Value;

    public static MapCountry? FindLoadedCountry(string code) => Data.IsValueCreated ? Data.Value.FirstOrDefault(country => country.Code == code) : null;

    public static MapCoordinate? Locate(string code, GeoInfo? geography)
    {
        if (geography is { Longitude: >= -180 and <= 180, Latitude: >= -90 and <= 90 } &&
            (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(geography.CountryCode) || code == geography.CountryCode))
        {
            return new(geography.Longitude.Value, geography.Latitude.Value);
        }

        var country = Countries.FirstOrDefault(item => item.Code == code);
        return country?.Label;
    }

    private static IReadOnlyList<MapCountry> Load()
    {
        using var stream = typeof(WorldMap).Assembly.GetManifestResourceStream("NetMapLib.Data.world.json")!;
        using var document = JsonDocument.Parse(stream);
        return ReadCountries(document.RootElement);
    }

    private static IReadOnlyList<MapCountry> LoadLabels()
    {
        using var stream = typeof(WorldMap).Assembly.GetManifestResourceStream("NetMapLib.Data.world-labels.json")!;
        using var document = JsonDocument.Parse(stream);
        return ReadCountries(document.RootElement);
    }

    private static IReadOnlyList<MapCountry> ReadCountries(JsonElement entries)
    {
        var countries = new List<MapCountry>();
        foreach (var entry in entries.EnumerateArray())
        {
            var rings = new List<MapCoordinate[]>();
            if (entry.TryGetProperty("rings", out var outline))
            {
                foreach (var ring in outline.EnumerateArray())
                {
                    rings.Add(ring.EnumerateArray().Select(point => new MapCoordinate(point[0].GetDouble(), point[1].GetDouble())).ToArray());
                }
            }

            var label = entry.GetProperty("label");
            countries.Add(new(entry.GetProperty("code").GetString()!, entry.GetProperty("name").GetString()!, new(label[0].GetDouble(), label[1].GetDouble()), rings, entry.TryGetProperty("nameZh", out var chinese) ? chinese.GetString() ?? string.Empty : string.Empty, entry.TryGetProperty("rank", out var rank) ? rank.GetInt32() : 6));
        }

        return countries;
    }

    private static MapDetail LoadDetail()
    {
        using var stream = typeof(WorldMap).Assembly.GetManifestResourceStream("NetMapLib.Data.world-detail.json")!;
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        var coastlines = root.GetProperty("coastlines").EnumerateArray()
            .Select(line => line.EnumerateArray().Select(point => new MapCoordinate(point[0].GetDouble(), point[1].GetDouble())).ToArray()).ToArray();
        var cities = root.GetProperty("cities").EnumerateArray().Select(city => new MapCity(
            city.GetProperty("name").GetString()!,
            city.GetProperty("nameZh").GetString()!,
            city.GetProperty("code").GetString()!,
            new(city.GetProperty("label")[0].GetDouble(), city.GetProperty("label")[1].GetDouble()),
            city.GetProperty("rank").GetInt32(),
            city.GetProperty("capital").GetBoolean())).ToArray();
        var countries = ReadCountries(root.GetProperty("countries"));
        return new(countries, coastlines, cities, Project(countries.SelectMany(country => country.Rings)), Project(coastlines));
    }

    private static IReadOnlyList<ProjectedMapRing> Project(IEnumerable<MapCoordinate[]> rings) => rings.Select(ring =>
    {
        var points = ring.Select(MapViewport.Project).ToArray();
        return new ProjectedMapRing(points, points.Min(point => point.X), points.Min(point => point.Y), points.Max(point => point.X), points.Max(point => point.Y));
    }).ToArray();
}
