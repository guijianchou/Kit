// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace Kit.AiHub.UnitTests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Kit.AIHubLib.Models;
using Kit.AIHubLib.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Audit history persistence: retention, the new count cap and the atomic write.
/// </summary>
[TestClass]
public sealed class AuditHistoryStorageTests
{
    private string _directory = string.Empty;

    [TestInitialize]
    public void CreateIsolatedDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "KitAuditHistoryTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void RemoveIsolatedDirectory()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Temp cleanup is best effort.
        }
    }

    [TestMethod]
    public void EmptyStorageLoadsAsAnEmptyHistory()
    {
        var storage = new AuditHistoryStorage(_directory);

        Assert.AreEqual(0, storage.LoadHistory().Count);
        Assert.IsNull(storage.LoadLatestHistoryAsync().GetAwaiter().GetResult());
    }

    [TestMethod]
    public void SavedResultIsReturnedNewestFirst()
    {
        var storage = new AuditHistoryStorage(_directory);
        var older = new AuditResult { Timestamp = DateTime.UtcNow.AddHours(-1), HealthScore = 70 };
        var newer = new AuditResult { Timestamp = DateTime.UtcNow, HealthScore = 90 };

        storage.SaveResult(older);
        storage.SaveResult(newer);

        List<AuditResult> history = storage.LoadHistory();
        Assert.AreEqual(2, history.Count);
        Assert.AreEqual(90, history[0].HealthScore, "The newest audit must be first.");
    }

    [TestMethod]
    public void AiCompletionReplacesItsLocalSnapshotWithoutChangingOtherScanCounts()
    {
        var storage = new AuditHistoryStorage(_directory);
        DateTime scan = DateTime.UtcNow.AddMinutes(-1);
        storage.SaveResult(new AuditResult { Timestamp = scan, HealthScore = 90, AnalysisOutcome = "pending" });
        storage.SaveResult(new AuditResult { Timestamp = scan.AddSeconds(1), HealthScore = 80 });
        storage.SaveResult(new AuditResult { Timestamp = scan, HealthScore = 70, AnalysisOutcome = "partial" });
        storage.SaveResult(new AuditResult { Timestamp = scan, HealthScore = 60, AnalysisOutcome = "ok" });

        var history = storage.LoadHistory();
        Assert.AreEqual(2, history.Count);
        Assert.AreEqual(scan.AddSeconds(1), history[0].Timestamp, "Finishing old AI work must not make an older scan the newest.");
        Assert.AreEqual(60, history[1].HealthScore);
        Assert.AreEqual("ok", history[1].AnalysisOutcome);
        Assert.AreEqual(2, AuditHistoryStatistics.From(history).AuditCount);
    }

    [TestMethod]
    public async Task SaveReturnsStatisticsAfterRevisionAndRetention()
    {
        var storage = new AuditHistoryStorage(_directory);
        DateTime scan = DateTime.UtcNow.AddMinutes(-1);
        storage.SaveResult(new AuditResult { Timestamp = scan.AddDays(-3), HealthScore = 20 });
        storage.SaveResult(new AuditResult { Timestamp = scan, HealthScore = 90 });
        var revision = new AuditResult { Timestamp = scan, HealthScore = 60, Findings = [new() { Title = "Revised" }] };

        var statistics = await storage.SaveHistoryAndGetStatisticsAsync(revision, retentionDays: 1);

        Assert.AreEqual(1, statistics.AuditCount);
        Assert.AreEqual(1, statistics.ActiveDayCount);
        Assert.AreEqual(60d, statistics.AverageHealthScore);
        Assert.AreEqual(1, statistics.TotalFindings);
        Assert.AreEqual(1, statistics.LatestFindingCount);
        Assert.AreEqual(scan, statistics.LatestAuditUtc);
        Assert.AreEqual(60, new AuditHistoryStorage(_directory).LoadHistory().Single().HealthScore);
    }

    [TestMethod]
    public void PeriodOverviewAndCollectionLimitsSurviveHistoryReload()
    {
        var storage = new AuditHistoryStorage(_directory);
        DateTime now = DateTime.UtcNow;
        storage.SaveResult(new AuditResult
        {
            Timestamp = now, ScanStart = now.AddDays(-30), ScanEnd = now, HealthScore = 68, EventsScanned = 5000,
            Findings = [new() { Severity = "High", Category = "Stability", Occurrences = 100 }],
            SkippedChannels = ["Security"], LimitedChannels = ["System"], AnalysisOutcome = "partial",
        });
        var restored = new AuditHistoryStorage(_directory).LoadHistory().Single();
        var summary = AuditSummary.From(restored);
        Assert.AreEqual((int?)30, summary.RangeDays);
        Assert.AreEqual(68, summary.HealthScore);
        Assert.AreEqual(5000, summary.EventsScanned);
        Assert.AreEqual(100L, summary.Occurrences);
        CollectionAssert.AreEqual(new[] { "Security" }, restored.SkippedChannels);
        CollectionAssert.AreEqual(new[] { "System" }, restored.LimitedChannels);
        Assert.AreEqual("partial", restored.AnalysisOutcome);
    }

    [TestMethod]
    public async Task FinalAssessmentReplacesSameScanInHistoryAndArchiveButPreservesOtherDates()
    {
        var storage = new AuditHistoryStorage(_directory);
        DateTime current = DateTime.UtcNow;
        DateTime earlier = current.AddDays(-1);
        storage.SaveResult(new AuditResult
        {
            Timestamp = earlier, AnalysisOutcome = "ok",
            Findings = [new() { Key = "earlier", Title = "Earlier real observation", EventId = "42", LogName = "System", Severity = "High" }],
        });
        storage.SaveResult(new AuditResult
        {
            Timestamp = current, AnalysisOutcome = "skipped", HealthScore = 40,
            Findings = [new() { Key = "local", Title = "Current rule finding", EventId = "41", LogName = "System", Severity = "High" }],
        });
        storage.SaveResult(new AuditResult
        {
            Timestamp = current, AnalysisOutcome = "ok", HealthScore = 95, AiReportSummary = "Revised final assessment",
            Findings = [new() { Key = "ai", Title = "Reviewed current finding", EventId = "41", LogName = "System", Severity = "Low", EventRef = "item-000001" }],
        });
        Assert.AreEqual("Low", storage.LoadHistory().Single(scan => scan.Timestamp == current).Findings.Single().Severity);
        storage.SaveResult(new AuditResult { Timestamp = current, AnalysisOutcome = "ok", HealthScore = 100, AiReportSummary = "No actionable finding" });
        var history = storage.LoadHistory();
        Assert.AreEqual(2, history.Count);
        Assert.AreEqual(0, history.Single(scan => scan.Timestamp == current).Findings.Count);
        Assert.AreEqual("High", history.Single(scan => scan.Timestamp == earlier).Findings.Single().Severity);
        var archive = JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(storage.ReportsDirectory, "daily-summary.json")), AIHubLibJsonContext.Default.AuditReportArchive);
        Assert.IsNotNull(archive);
        var archived = archive.Days.SelectMany(day => day.RestoreScans()).ToList();
        Assert.AreEqual(2, archive.Days.Sum(day => day.Audits));
        Assert.AreEqual(0, archived.Single(scan => scan.Timestamp == current).Findings.Count);
        Assert.AreEqual("High", archived.Single(scan => scan.Timestamp == earlier).Findings.Single().Severity);
        var report = await storage.LoadPeriodReportAsync(DateOnly.FromDateTime(current.ToLocalTime()), TimeZoneInfo.Local, monthly: false);
        Assert.AreEqual("Earlier real observation", report.Issues.Single().Latest.Title);
    }

    [TestMethod]
    public void RetentionDropsExpiredSnapshots()
    {
        var storage = new AuditHistoryStorage(_directory);
        storage.SaveResult(new AuditResult { Timestamp = DateTime.UtcNow.AddDays(-40), HealthScore = 50 });
        storage.SaveResult(new AuditResult { Timestamp = DateTime.UtcNow, HealthScore = 90 });

        List<AuditResult> history = storage.LoadHistory();

        Assert.AreEqual(1, history.Count, "Snapshots older than the retention window must be dropped.");
        Assert.AreEqual(90, history[0].HealthScore);
    }

    [TestMethod]
    public void CountCapKeepsTheHistoryBounded()
    {
        var storage = new AuditHistoryStorage(_directory);
        DateTime now = DateTime.UtcNow;

        for (int i = 0; i < AuditHistoryStorage.MaxRetainedAudits + 25; i++)
        {
            storage.SaveResult(new AuditResult { Timestamp = now.AddSeconds(-i), HealthScore = 100 });
        }

        List<AuditResult> history = storage.LoadHistory();

        Assert.AreEqual(
            AuditHistoryStorage.MaxRetainedAudits,
            history.Count,
            "History must stay capped so the full-file rewrite stays bounded.");
    }

    [TestMethod]
    public void SaveLeavesNoTemporaryFileBehind()
    {
        var storage = new AuditHistoryStorage(_directory);
        storage.SaveResult(new AuditResult { Timestamp = DateTime.UtcNow, HealthScore = 100 });

        Assert.AreEqual(
            0,
            Directory.GetFiles(_directory, "*.tmp").Length,
            "The atomic write must not leave a .tmp file behind.");
        Assert.AreEqual(1, Directory.GetFiles(_directory, "audit_history.json").Length);
    }

    [TestMethod]
    public void CorruptHistoryDegradesToEmptyInsteadOfThrowing()
    {
        var storage = new AuditHistoryStorage(_directory);
        File.WriteAllText(Path.Combine(_directory, "audit_history.json"), "{ this is not json");

        List<AuditResult> history = storage.LoadHistory();

        Assert.AreEqual(0, history.Count, "A corrupt file must not break the audit path.");
    }

    [TestMethod]
    public async Task SelectionReturnsOwnedFindingsAndStatisticsForOneFileVersion()
    {
        var storage = new AuditHistoryStorage(_directory);
        var otherWriter = new AuditHistoryStorage(_directory);
        DateTime now = DateTime.UtcNow;
        var older = new AuditResult { Timestamp = now.AddDays(-3), HealthScore = 70, Findings = [new() { Title = "Saved" }] };
        otherWriter.SaveResult(older);
        storage.SaveResult(new AuditResult { Timestamp = now, HealthScore = 90 });

        var selection = await storage.LoadSelectionAsync(older.Timestamp.ToLocalTime().Date);
        Assert.AreEqual(2, selection.Statistics.AuditCount);
        Assert.AreEqual("Saved", selection.Snapshot!.Findings.Single().Title);
        selection.Snapshot.Findings.Clear();
        Assert.AreEqual("Saved", (await storage.LoadSelectionAsync(older.Timestamp.ToLocalTime().Date)).Snapshot!.Findings.Single().Title);
        Assert.AreEqual(90, (await storage.LoadSelectionAsync(null)).Snapshot!.HealthScore);

        older.HealthScore = 40;
        otherWriter.SaveResult(older);
        Assert.AreEqual(40, (await storage.LoadSelectionAsync(older.Timestamp.ToLocalTime().Date)).Snapshot!.HealthScore);
        Assert.IsNull((await storage.LoadSelectionAsync(now.AddDays(-5).ToLocalTime().Date)).Snapshot);
    }

    [TestMethod]
    public async Task SelectionDetectsSameSizeChangesAndRetriesAfterUnreadableHistory()
    {
        var storage = new AuditHistoryStorage(_directory);
        string path = Path.Combine(_directory, "audit_history.json");
        Assert.IsNull((await storage.LoadSelectionAsync(null)).Snapshot);
        DateTime timestamp = DateTime.UtcNow;
        string Json(int score) => JsonSerializer.Serialize(
            new List<AuditResult> { new() { Timestamp = timestamp, HealthScore = score } },
            AIHubLibJsonContext.Default.ListAuditResult);
        File.WriteAllText(path, Json(70));
        DateTime originalTime = File.GetLastWriteTimeUtc(path);
        Assert.AreEqual(70, (await storage.LoadSelectionAsync(null)).Snapshot!.HealthScore);

        string temporary = path + ".replacement";
        File.WriteAllText(temporary, Json(80));
        File.SetLastWriteTimeUtc(temporary, originalTime);
        File.Move(temporary, path, overwrite: true);
        Assert.AreEqual(80, (await storage.LoadSelectionAsync(null)).Snapshot!.HealthScore);
        File.WriteAllText(path, Json(90));
        File.SetLastWriteTimeUtc(path, originalTime);
        Assert.AreEqual(90, (await storage.LoadSelectionAsync(null)).Snapshot!.HealthScore);

        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await Assert.ThrowsAsync<IOException>(() => storage.LoadSelectionAsync(null));
        }

        File.WriteAllText(path, "{");
        await Assert.ThrowsExactlyAsync<JsonException>(() => storage.LoadSelectionAsync(null));
        Assert.AreEqual("{", File.ReadAllText(path));
        File.WriteAllText(path, Json(60));
        Assert.AreEqual(60, (await storage.LoadSelectionAsync(null)).Snapshot!.HealthScore);
        File.Delete(path);
        Assert.IsNull((await storage.LoadSelectionAsync(null)).Snapshot);
    }

    [TestMethod]
    public async Task SaveDoesNotOverwriteCorruptHistory()
    {
        const string damaged = "{ this is not json";
        string path = Path.Combine(_directory, "audit_history.json");
        File.WriteAllText(path, damaged);
        var storage = new AuditHistoryStorage(_directory);
        Assert.ThrowsExactly<JsonException>(() => storage.SaveResult(new AuditResult { Timestamp = DateTime.UtcNow }));
        await Assert.ThrowsExactlyAsync<JsonException>(() => storage.SaveHistoryAndGetStatisticsAsync(new AuditResult { Timestamp = DateTime.UtcNow }));
        Assert.AreEqual(damaged, File.ReadAllText(path));
    }

    [TestMethod]
    public async Task IndependentWritersPreserveEveryResult()
    {
        DateTime scanStart = DateTime.UtcNow.AddMinutes(-1);

        // Timestamp is the snapshot identity. Concurrent wall-clock reads are not guaranteed
        // to be unique and would intentionally update the same scan instead of adding one.
        var snapshots = Enumerable.Range(0, 32).Select(index => new AuditResult
        {
            Timestamp = scanStart.AddTicks(index),
            HealthScore = index,
        }).ToArray();
        var statistics = await Task.WhenAll(snapshots.Select(snapshot =>
            new AuditHistoryStorage(_directory).SaveHistoryAndGetStatisticsAsync(snapshot)));
        CollectionAssert.AreEquivalent(Enumerable.Range(1, snapshots.Length).ToArray(),
            statistics.Select(item => item.AuditCount).ToArray(), "Each writer must report its own committed version.");
        var history = new AuditHistoryStorage(_directory).LoadHistory();
        Assert.AreEqual(32, history.Count);
        Assert.AreEqual(32, history.Select(result => result.HealthScore).Distinct().Count());
        CollectionAssert.AreEquivalent(snapshots.Select(result => result.Timestamp).ToArray(), history.Select(result => result.Timestamp).ToArray());

        // Finishing one of these independent scans must replace exactly that stable identity.
        new AuditHistoryStorage(_directory).SaveResult(new AuditResult
        {
            Timestamp = snapshots[7].Timestamp,
            HealthScore = 99,
            AnalysisOutcome = "ok",
        });
        var updated = new AuditHistoryStorage(_directory).LoadHistory();
        Assert.AreEqual(32, updated.Count);
        var completed = updated.Single(result => result.Timestamp == snapshots[7].Timestamp);
        Assert.AreEqual(99, completed.HealthScore);
        Assert.AreEqual("ok", completed.AnalysisOutcome);
        CollectionAssert.AreEquivalent(snapshots.Select(result => result.Timestamp).ToArray(), updated.Select(result => result.Timestamp).ToArray());
    }
}
