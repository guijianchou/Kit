// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NetMapLib;

namespace NetMap.UnitTests;

[TestClass]
public sealed class WorldMapTests
{
    [TestMethod]
    public async Task OverviewAndDetailPreparationShareCachedProjectedData()
    {
        var overviewTask = WorldMap.LoadOverviewAsync();
        Assert.AreSame(overviewTask, WorldMap.LoadOverviewAsync());
        var overview = await overviewTask;
        Assert.AreSame(WorldMap.Countries, overview.Countries);
        Assert.IsTrue(overview.Labels.Count > overview.Countries.Count, "Overview labels retain the small countries from the detailed source.");
        Assert.IsTrue(overview.Labels.All(country => country.Rings.Count == 0), "Country labels must not carry detailed geometry.");
        Assert.IsTrue(overview.Labels.Any(country => country.LabelRank <= 2 && !string.IsNullOrWhiteSpace(country.ChineseName)));

        var detailTask = WorldMap.LoadDetailAsync();
        Assert.AreSame(detailTask, WorldMap.LoadDetailAsync());
        var detail = await detailTask;
        CollectionAssert.AreEqual(
            detail.Countries.Select(country => (country.Code, country.Name, country.ChineseName, country.Label, country.LabelRank)).ToArray(),
            overview.Labels.Select(country => (country.Code, country.Name, country.ChineseName, country.Label, country.LabelRank)).ToArray(),
            "The lightweight labels preserve names, positions, ranking and order exactly.");

        VerifyProjection(overview.Countries.SelectMany(country => country.Rings), overview.Outlines);
        VerifyProjection(detail.Countries.SelectMany(country => country.Rings), detail.CountryOutlines);
        VerifyProjection(detail.Coastlines, detail.CoastlineOutlines);
    }

    [TestMethod]
    public void ProjectedRingCullingIncludesBoundaryAndWorldCopies()
    {
        var ring = new ProjectedMapRing([new(950, 100), new(960, 100), new(960, 110)], 950, 100, 960, 110);
        Assert.IsTrue(ring.Intersects(-MapViewport.WorldWidth, -20, 90, 0, 120), "The western date-line copy must be visible.");
        Assert.IsFalse(ring.Intersects(0, -20, 90, 0, 120), "The untranslated ring is outside that viewport.");
        Assert.IsTrue(ring.Intersects(MapViewport.WorldWidth, 1910, 100, 1920, 110), "The eastern copy must use the same cached projection.");
        Assert.IsTrue(ring.Intersects(0, 960, 110, 970, 120), "Touching bounds are retained, including polygon closure edges.");
        Assert.IsFalse(ring.Intersects(0, 950, 111, 960, 120));
    }

    private static void VerifyProjection(IEnumerable<MapCoordinate[]> source, IReadOnlyList<ProjectedMapRing> projected)
    {
        var rings = source.ToArray();
        Assert.AreEqual(rings.Length, projected.Count);
        for (int i = 0; i < rings.Length; i++)
        {
            var expected = rings[i].Select(MapViewport.Project).ToArray();
            CollectionAssert.AreEqual(expected, projected[i].Points.ToArray());
            Assert.AreEqual(expected.Min(point => point.X), projected[i].Left);
            Assert.AreEqual(expected.Max(point => point.X), projected[i].Right);
            Assert.AreEqual(expected.Min(point => point.Y), projected[i].Top);
            Assert.AreEqual(expected.Max(point => point.Y), projected[i].Bottom);
        }
    }

    [TestMethod]
    public void DetailedMapAddsRealGeometryAndSeparatelyEmbeddedCoastlines()
    {
        int overviewVertices = WorldMap.Countries.Sum(country => country.Rings.Sum(ring => ring.Length));
        int detailVertices = WorldMap.DetailedCountries.Sum(country => country.Rings.Sum(ring => ring.Length));
        Assert.IsTrue(detailVertices > overviewVertices * 3);
        Assert.IsTrue(WorldMap.DetailedCountries.Count > WorldMap.Countries.Count);
        Assert.IsTrue(WorldMap.Coastlines.Count > 1000);
        foreach (var ring in WorldMap.DetailedCountries.SelectMany(country => country.Rings))
        {
            Assert.IsTrue(ring.Length >= 4);
            Assert.AreEqual(ring[0], ring[^1], "Land rings remain closed, including islands and polygon holes.");
        }

        foreach (var point in WorldMap.DetailedCountries.SelectMany(country => country.Rings).Concat(WorldMap.Coastlines).SelectMany(line => line))
        {
            Assert.IsTrue(point.Longitude is >= -180 and <= 180 && point.Latitude is >= -90 and <= 90);
        }
    }

    [TestMethod]
    public void GeographicLabelsHaveBilingualSourceNamesAndValidCoordinates()
    {
        Assert.IsTrue(WorldMap.Cities.Count > 500);
        Assert.IsTrue(WorldMap.Cities.Any(city => city.Capital && city.CountryCode == "JP" && !string.IsNullOrWhiteSpace(city.ChineseName)));
        Assert.IsTrue(WorldMap.DetailedCountries.Any(country => country.Code == "CN" && !string.IsNullOrWhiteSpace(country.ChineseName)));
        foreach (var city in WorldMap.Cities)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(city.Name));
            Assert.IsTrue(city.Location.Longitude is >= -180 and <= 180 && city.Location.Latitude is >= -90 and <= 90);
        }

        Assert.AreSame(WorldMap.DetailedCountries, WorldMap.DetailedCountries, "Embedded geometry is parsed only once.");
    }
}
