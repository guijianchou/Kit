// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Kit.AIHubLib.Models;
using Kit.AIHubLib.Services;

namespace Kit.Settings.UI.Helpers;

public static partial class WindowsStabilityDashboardRenderer
{
    private sealed record DashboardScore(int Score, int High, int Medium, int Low);

    private static DashboardScore? ReviewScore(WindowsStabilityReportData data)
    {
        if (!data.CurrentComplete || data.WeeklySource is not { Mode: WeeklyReportMode.Full } source
            || data.WeeklyReview is not { Findings: not null } review
            || string.IsNullOrWhiteSpace(review.UsedModel) || source.UsedModel != review.UsedModel
            || string.IsNullOrWhiteSpace(review.UsedRoute) || source.UsedRoute != review.UsedRoute
            || string.IsNullOrWhiteSpace(review.AssessmentZh) || string.IsNullOrWhiteSpace(review.AssessmentEn)
            || review.Findings.Any(finding => finding is null || finding.Priority is not ("High" or "Medium" or "Low")))
        {
            return null;
        }

        // Full reports reach saved data only after the service validates complete
        // review output and its route. Failed refreshes retain that older document.
        // Reuse the audit's published deductions instead of inventing a second
        // score scale. Count reviewed findings once, never raw event occurrences.
        var issues = review.Findings.Select(finding => new AuditIssueEnhanced { Severity = finding.Priority }).ToArray();
        return new(HealthScoreCalculator.Calculate(issues), issues.Count(item => item.IsHigh),
            issues.Count(item => item.IsMedium), issues.Count(item => item.IsLow));
    }

    private static string BasicEnvironment(string? machine, bool english)
    {
        // Older documents only retain a flattened Machine string. Read a small
        // allowlist; an unrecognized old format must not reproduce device details.
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string part in (machine ?? string.Empty).Split(['·', '\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            int separator = part.IndexOf(':');
            if (separator <= 0)
            {
                continue;
            }
            string key = part[..separator].Trim();
            if (key.Equals("OS", StringComparison.OrdinalIgnoreCase) || key.Equals("Architecture", StringComparison.OrdinalIgnoreCase)
                || key.Equals("CPU", StringComparison.OrdinalIgnoreCase) || key.Equals("RAM", StringComparison.OrdinalIgnoreCase))
            {
                fields.TryAdd(key, part[(separator + 1)..].Trim());
            }
        }

        var summary = new List<string>();
        if (fields.TryGetValue("OS", out string? os) && !string.IsNullOrWhiteSpace(os))
        {
            var version = WindowsNtVersion().Match(os);
            if (version.Success && int.TryParse(version.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int build))
            {
                os = $"Windows (build {build.ToString(CultureInfo.InvariantCulture)})";
            }
            summary.Add(BoundedHeaderField(os, 100));
        }
        if (fields.TryGetValue("Architecture", out string? architecture) && !string.IsNullOrWhiteSpace(architecture))
        {
            summary.Add(BoundedHeaderField(architecture, 24));
        }
        if (fields.TryGetValue("CPU", out string? cpu) && !string.IsNullOrWhiteSpace(cpu))
        {
            summary.Add("CPU: " + BoundedHeaderField(cpu, 160));
        }
        if (fields.TryGetValue("RAM", out string? ram) && !string.IsNullOrWhiteSpace(ram))
        {
            summary.Add("RAM: " + BoundedHeaderField(ram, 48));
        }
        return summary.Count == 0 ? english ? "Basic system information unavailable" : "基本系统信息未采集"
            : string.Join(" · ", summary);
    }

    private static string BoundedHeaderField(string value, int maximum)
    {
        string text = HeaderWhitespace().Replace(value, " ").Trim();
        if (text.Length <= maximum)
        {
            return text;
        }
        int wordBoundary = text.LastIndexOf(' ', maximum - 1, maximum);
        return text[..(wordBoundary >= maximum / 2 ? wordBoundary : maximum)].TrimEnd() + "…";
    }

    [GeneratedRegex(@"^(?:Microsoft )?Windows NT\s*10\.0\.(\d+)(?:\.\d+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WindowsNtVersion();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex HeaderWhitespace();
}
