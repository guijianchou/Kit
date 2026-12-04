namespace Kit.AiHub.UnitTests;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kit.AIHubLib.Models;
using Kit.AIHubLib.Services;
using Kit.AIHubLib.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public sealed class AuditLegacyRiskReportTests
{
    [TestMethod]
    public void LegacyGradesRemainVisibleWithoutCurrentAiCompletionOrScoreComparison()
    {
        var baseline = Scan(12, AuditRiskPolicy.CurrentVersion);
        var legacy = Scan(20, 0);
        var report = AuditPeriodReport.From([baseline, legacy], new(2026, 11, 22), TimeZoneInfo.Utc, false);

        Assert.AreEqual("High", legacy.Findings.Single().Severity, "Reporting must not silently downgrade archived evidence.");
        Assert.AreEqual("High", report.Issues.Single().Latest.Severity);
        Assert.IsTrue(report.Issues.Single().LegacyRiskPolicy);
        Assert.AreEqual(1, report.CurrentCoverage.LegacyRiskPolicyScans);
        Assert.AreEqual("legacy-risk-policy", report.Coverage.ScoreComparisonReason);
        Assert.IsFalse(report.CanCompareScores);
        Assert.AreEqual(0, report.CompletedAiAudits);
        Assert.AreEqual(0, report.Models.Count);
        Assert.IsTrue(report.TrendDays.Single(day => day.Scans > 0).MetadataUnknown);
        StringAssert.Contains(report.FormatOverview(false), "Archived health score average");
        StringAssert.Contains(report.FormatOverview(false), "older risk policy");
        StringAssert.Contains(report.FormatOverview(true), "旧风险规则");
        StringAssert.Contains(report.Highlights(false).Assessment, "reassessment");
        StringAssert.Contains(report.Highlights(false).Changes, "not compared");
        StringAssert.Contains(report.Highlights(false).Priorities.Single().Context, "Archived grade");
    }

    [TestMethod]
    public void CurrentAssessmentSupersedesLegacyGradeWithoutRewritingTheArchive()
    {
        var legacy = Scan(20, 0);
        var current = Scan(21, AuditRiskPolicy.CurrentVersion);
        current.Findings[0].Severity = "Medium";
        var report = AuditPeriodReport.From([legacy, current], new(2026, 11, 22), TimeZoneInfo.Utc, false);

        Assert.AreEqual("Medium", report.Issues.Single().Latest.Severity);
        Assert.IsFalse(report.Issues.Single().LegacyRiskPolicy);
        Assert.AreEqual("High", legacy.Findings[0].Severity);
        Assert.AreEqual(1, report.CompletedAiAudits);
        Assert.AreEqual(1, report.CurrentCoverage.LegacyRiskPolicyScans);
        Assert.AreEqual(2, report.Issues.Single().ObservedDays);
    }

    [TestMethod]
    public async Task LegacyWeeklyEvidenceRemainsReadableButCannotBecomeACompletedAiReference()
    {
        using var fixture = new FixtureDirectory();
        var end = new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
        var legacy = Scan(22, 0);
        var store = new WeeklyScanSnapshotStore(Path.Combine(fixture.RootPath, "scans"), () => [legacy], () => end);
        await store.SaveAsync(legacy, [new(1000, "Application", "Application Error", 2, end.AddHours(-1).UtcDateTime, "fixture")]);

        var retained = await store.LoadAsync(end);
        Assert.IsNotNull(retained);
        Assert.AreEqual(1, retained.Events.Count, "UI reassessment still needs the saved raw evidence.");
        Assert.AreEqual(0, retained.Audit.RiskPolicyVersion);
        Assert.IsNull(await store.LoadReferenceAsync(end));

        legacy.RiskPolicyVersion = AuditRiskPolicy.CurrentVersion;
        var current = await store.LoadReferenceAsync(end);
        Assert.IsNotNull(current);
        Assert.AreEqual(AuditRiskPolicy.CurrentVersion, current.Audit.RiskPolicyVersion);
        Assert.AreEqual(0, (await store.LoadAsync(end))!.Audit.RiskPolicyVersion, "A history reference must not rewrite the older raw snapshot.");
    }

    private static AuditResult Scan(int day, int policy) => new()
    {
        RiskPolicyVersion = policy,
        Timestamp = new DateTime(2026, 11, day, 12, 0, 0, DateTimeKind.Utc),
        ScanStart = new DateTime(2026, 11, day, 12, 0, 0, DateTimeKind.Utc).AddDays(-7),
        ScanEnd = new DateTime(2026, 11, day, 12, 0, 0, DateTimeKind.Utc),
        HealthScore = 60,
        AnalysisOutcome = "ok",
        UsedModel = "fixture-model",
        CollectionProfile = "fixture-collection",
        Findings = [new() { Key = "same-issue", Source = "Application Error", EventId = "1000", Category = "Application", Affected = "fixture", Severity = "High", Title = "Archived application failure" }],
    };
}
