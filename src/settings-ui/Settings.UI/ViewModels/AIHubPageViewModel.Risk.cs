// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Kit.AIHubLib.Models;
using Kit.AIHubLib.Services;
using Kit.Settings.UI.Helpers;
using ManagedCommon;

namespace Kit.Settings.UI.ViewModels;

public sealed partial class AIHubPageViewModel
{
    private async Task<AuditResult> RestoreHistoricalRiskAsync(AuditResult history)
    {
        if (history is null)
        {
            return null;
        }

        WeeklyScanSnapshot saved = null;
        if (history.ScanStart is { } start && history.ScanEnd is { } end && end - start == TimeSpan.FromDays(7))
        {
            try
            {
                // Storage only: never rescan or call a model to reconcile an old assessment.
                await _weeklyScanWriteTask.ConfigureAwait(false);
                saved = await _weeklyScanStore.LoadAsync(new DateTimeOffset(end.ToUniversalTime())).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                Logger.LogWarning($"Saved audit risk evidence is unavailable ({exception.GetType().Name}).");
            }
        }

        // LoadSelectionAsync returned a private copy of just this scan.
        return ReconcileOwnedHistoricalRisk(history, saved);
    }

    internal static AuditResult ReconcileHistoricalRisk(AuditResult history, WeeklyScanSnapshot saved = null)
    {
        var copy = JsonSerializer.Deserialize(JsonSerializer.SerializeToUtf8Bytes(history, AIHubLibJsonContext.Default.AuditResult), AIHubLibJsonContext.Default.AuditResult);
        return ReconcileOwnedHistoricalRisk(copy, saved);
    }

    private static AuditResult ReconcileOwnedHistoricalRisk(AuditResult history, WeeklyScanSnapshot saved)
    {
        // A saved seven-day file may belong to a later scan on the same day, or may
        // omit channels. Never apply its item-N references to another evidence set.
        bool exactEvidence = saved is { RawEventsAvailable: true, RawEventsTruncated: false }
            && saved.Audit.Timestamp == history.Timestamp
            && saved.Audit.ScanStart == history.ScanStart && saved.Audit.ScanEnd == history.ScanEnd
            && saved.Events.Count == history.EventsScanned
            && !string.IsNullOrEmpty(history.AiEvidenceFingerprint)
            && (string.Equals(history.AiEvidenceFingerprint, AiHubAuditAnalysisService.CreateEvidenceFingerprint(saved.Events, "en-US"), StringComparison.Ordinal)
                || string.Equals(history.AiEvidenceFingerprint, AiHubAuditAnalysisService.CreateEvidenceFingerprint(saved.Events, "zh-CN"), StringComparison.Ordinal));
        bool hasPersistedAi = HasPersistedAiAnalysis(history);
        bool outdatedPolicy = RequiresRiskPolicyRefresh(history);
        if (exactEvidence)
        {
            var rules = AuditRuleEngine.Analyze(saved.Events);

            // Older reports saved the post-floor AI grade, not its original grade.
            // Replaying those findings would perpetuate that irreversible inflation.
            history.Findings = hasPersistedAi && !outdatedPolicy
                ? MergeIssues(rules, history.Findings.Where(IsPersistedAiFinding).Cast<AuditIssue>().ToList(), saved.Events,
                    replaceReviewedEvidence: string.Equals(history.AnalysisOutcome, "ok", StringComparison.OrdinalIgnoreCase))
                : rules;
            history.RiskReassessedFromSavedEvidence = true;
            if (!hasPersistedAi)
            {
                history.RiskPolicyVersion = AuditRiskPolicy.CurrentVersion;
            }
            history.HealthScore = HealthScoreCalculator.Calculate(history.Findings);
            if (hasPersistedAi && !outdatedPolicy)
            {
                history.AiReportSummary = BuildAuditNarrative(history.Findings, history.EventsScanned,
                    Math.Min(history.EventsScanned, history.AiAnalyzedEvents + history.AiReusedEvents), PreferChinese());
            }
        }

        return history;
    }

    internal static bool RequiresRiskPolicyRefresh(AuditResult history) => history is not null
        && history.RiskPolicyVersion != AuditRiskPolicy.CurrentVersion;

    internal static bool HasCurrentRiskAssessment(AuditResult history) => history is not null
        && (!RequiresRiskPolicyRefresh(history) || history.RiskReassessedFromSavedEvidence);

    internal static string HistoricalRiskPolicyNotice(AuditResult history, bool chinese) => !RequiresRiskPolicyRefresh(history)
        ? string.Empty
        : history.RiskReassessedFromSavedEvidence
            ? chinese ? "已按当前规则重新评估保存的原始证据；旧版 AI 风险结论已停用，请更新 AI 报告。"
                : "Saved evidence was reassessed with current local rules. The old AI risk assessment is no longer applied; update the AI report."
            : chinese ? "此报告使用旧版风险规则；分数和等级仅作历史记录，当前风险未知。请重新读取证据并更新报告。"
                : "This report used an older risk policy. Its score and grades are historical; current risk is unknown. Read the evidence again and update the report.";

    private void ApplyHistoricalRiskPolicyNotice(AuditResult history)
    {
        if (!RequiresRiskPolicyRefresh(history))
        {
            return;
        }
        string notice = HistoricalRiskPolicyNotice(history, PreferChinese());
        _auditReportNeedsRefresh = true;
        AuditStatusText = AiAnalysisRanText = notice;
        if (!HasCurrentRiskAssessment(history))
        {
            HealthScoreGrade = PreferChinese() ? "未知" : "Unknown";
            HealthVerdict = PreferChinese() ? "当前风险待重新评估" : "Current risk needs reassessment";
        }
        HealthSummaryText = notice;
        if (HasAiReport)
        {
            AiReportSummaryText = notice;
        }
        RefreshAiSummary();
    }
}
