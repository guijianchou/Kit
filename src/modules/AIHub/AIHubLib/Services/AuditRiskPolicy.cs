using System;
using System.Collections.Generic;
using System.Linq;
using Kit.AIHubLib.Models;

namespace Kit.AIHubLib.Services;

/// <summary>Separate observed event levels from evidence of system-wide impact.</summary>
public static class AuditRiskPolicy
{
    public const int CurrentVersion = 1;

    /// <summary>Only recognized channel/provider/event combinations establish a High floor.</summary>
    public static bool RequiresHighRisk(SecurityEvent evidence) =>
        IsEvent(evidence, "System", 41, "Microsoft-Windows-Kernel-Power")
        || IsEvent(evidence, "System", 6008, "EventLog")
        || IsEvent(evidence, "System", 1001, "BugCheck", "Microsoft-Windows-WER-SystemErrorReporting")
        || IsEvent(evidence, "System", 55, "Ntfs", "Microsoft-Windows-Ntfs")
        || IsEvent(evidence, "System", 7, "disk");

    /// <summary>Unanalyzed errors must stay visible without automatically becoming High risk.</summary>
    public static bool ShouldRetainEvidence(SecurityEvent evidence) =>
        evidence.Level is 1 or 2 || RequiresHighRisk(evidence);

    internal static bool IsEvent(SecurityEvent evidence, string log, int id, params string[] providers) =>
        evidence.EventId == id && IsSource(evidence, log, providers);

    internal static bool IsSource(SecurityEvent evidence, string log, params string[] providers) =>
        string.Equals(evidence.LogName, log, StringComparison.OrdinalIgnoreCase)
        && providers.Any(provider => string.Equals(evidence.ProviderName, provider, StringComparison.OrdinalIgnoreCase));

    public static string ApplySeverityFloor(string severity, IEnumerable<SecurityEvent> evidence) =>
        evidence.Any(RequiresHighRisk) ? "High" : severity;

    public static int? MostSevereLevel(IEnumerable<SecurityEvent> evidence) =>
        evidence.Select(item => item.Level).Where(level => level is >= 1 and <= 5).Min();

    public static IOrderedEnumerable<AuditIssueEnhanced> OrderFindings(IEnumerable<AuditIssueEnhanced> findings) =>
        findings.OrderByDescending(issue => issue.IsHigh).ThenByDescending(issue => issue.IsMedium)
            .ThenByDescending(issue => issue.ObservedEventLevel == 1).ThenByDescending(issue => issue.Occurrences);
}
