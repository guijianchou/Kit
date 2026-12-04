// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace Kit.AiHub.UnitTests;

using System;
using System.Linq;
using Kit.AIHubLib.Models;
using Kit.AIHubLib.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public sealed class AuditRiskEvidenceTests
{
    private static SecurityEvent Event(int id, string provider, string log = "System", int level = 2, string? message = null, string? xml = null)
        => new(id, log, provider, level, DateTime.UtcNow, message, xml);

    [DataTestMethod]
    [DataRow(41, "Microsoft-Windows-Kernel-Power")]
    [DataRow(6008, "EventLog")]
    [DataRow(1001, "BugCheck")]
    [DataRow(1001, "Microsoft-Windows-WER-SystemErrorReporting")]
    [DataRow(55, "Ntfs")]
    [DataRow(55, "Microsoft-Windows-Ntfs")]
    [DataRow(7, "disk")]
    public void HighRiskRequiresTheRecognizedProviderAndChannel(int id, string provider)
    {
        var real = Event(id, provider, level: 4);
        Assert.IsTrue(AuditRiskPolicy.RequiresHighRisk(real));
        Assert.AreEqual("High", AuditRuleEngine.Analyze([real]).Single().Severity);
        foreach (var collision in new[] { Event(id, "Other-" + provider), Event(id, provider, "Application") })
        {
            Assert.IsFalse(AuditRiskPolicy.RequiresHighRisk(collision));
            Assert.AreEqual("Medium", AuditRuleEngine.Analyze([collision]).Single().Severity);
        }
    }

    [DataTestMethod]
    [DataRow(41)]
    [DataRow(6008)]
    [DataRow(1000)]
    [DataRow(1001)]
    [DataRow(1002)]
    [DataRow(7000)]
    [DataRow(7001)]
    [DataRow(7022)]
    [DataRow(7023)]
    [DataRow(7024)]
    [DataRow(7031)]
    [DataRow(7034)]
    [DataRow(7026)]
    [DataRow(7040)]
    [DataRow(7042)]
    [DataRow(7045)]
    [DataRow(10016)]
    [DataRow(10010)]
    [DataRow(219)]
    [DataRow(1530)]
    [DataRow(1014)]
    [DataRow(1008)]
    [DataRow(1020)]
    [DataRow(2001)]
    [DataRow(2003)]
    [DataRow(10)]
    [DataRow(131)]
    [DataRow(200)]
    [DataRow(201)]
    [DataRow(202)]
    [DataRow(16384)]
    [DataRow(16394)]
    [DataRow(7)]
    [DataRow(13)]
    [DataRow(15)]
    [DataRow(16)]
    [DataRow(55)]
    [DataRow(10000)]
    [DataRow(10001)]
    [DataRow(8000)]
    public void ASharedEventNumberDoesNotInventAnotherProvidersFailure(int id)
    {
        var issue = AuditRuleEngine.Analyze([Event(id, "UnrelatedProvider")]).Single();
        Assert.AreEqual("Medium", issue.Severity);
        StringAssert.Contains(issue.Title, "UnrelatedProvider");
        StringAssert.Contains(issue.RootCause, "unknown");
        Assert.AreEqual("System", issue.Category);
    }

    [TestMethod]
    public void HyperVSwitch15IsNotDiskCorruption()
    {
        var issue = AuditRuleEngine.Analyze([Event(15, "Microsoft-Windows-Hyper-V-VmSwitch")]).Single();
        Assert.AreEqual("Medium", issue.Severity);
        Assert.IsFalse(issue.Title.Contains("Disk", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(issue.RootCauseZh.Contains("坏道", StringComparison.Ordinal));
        StringAssert.Contains(issue.RootCauseZh, "尚不明确");
    }

    [TestMethod]
    public void WowCrashIsApplicationRiskAndNamesItsActualTarget()
    {
        var issue = AuditRuleEngine.Analyze([Event(1000, "Application Error", "Application", message:
            "Faulting application name: Wow.exe, version: 1.0\nFaulting module name: D3D12Core.dll, version: 2.0\nException code: 0xc0000005")]).Single();
        Assert.AreEqual("Medium", issue.Severity);
        Assert.AreEqual("Wow.exe", issue.Affected);
        StringAssert.Contains(issue.Title, "D3D12Core.dll");
        StringAssert.Contains(issue.RootCause, "unconfirmed");
        StringAssert.Contains(issue.RootCause, "0xc0000005");
    }

    [TestMethod]
    public void ApplicationWerReportIsNotAKernelBugCheck()
    {
        var issue = AuditRuleEngine.Analyze([Event(1001, "Windows Error Reporting", "Application")]).Single();
        Assert.AreEqual("Medium", issue.Severity);
        Assert.AreEqual("Application", issue.Category);
        StringAssert.Contains(issue.RootCause, "not proof of a kernel bugcheck");
        Assert.IsFalse(issue.Title.Contains("BugCheck", StringComparison.OrdinalIgnoreCase));
    }

    [DataTestMethod]
    [DataRow(7000)]
    [DataRow(7001)]
    [DataRow(7022)]
    [DataRow(7023)]
    [DataRow(7024)]
    [DataRow(7031)]
    [DataRow(7034)]
    public void OrdinaryServiceFailureDoesNotProveSystemFailure(int id)
    {
        var issue = AuditRuleEngine.Analyze([Event(id, "Service Control Manager", xml: ServiceXml("Windows Search"))]).Single();
        Assert.AreEqual("Medium", issue.Severity);
        Assert.AreEqual("Windows Search", issue.Affected);
        StringAssert.Contains(issue.Title, "Windows Search");
        Assert.IsFalse(issue.TitleZh.Contains("核心服务", StringComparison.Ordinal));
    }

    [TestMethod]
    public void SearchControlNoticeDoesNotInventAStopOrCrash()
    {
        var issue = AuditRuleEngine.Analyze([Event(7042, "Service Control Manager", xml: ServiceXml("Windows Search"))]).Single();
        Assert.AreEqual("Medium", issue.Severity);
        Assert.AreEqual("Windows Search", issue.Affected);
        StringAssert.Contains(issue.Title, "Control Notification");
        Assert.IsFalse(issue.Title.Contains("Stop", StringComparison.Ordinal));
        StringAssert.Contains(issue.RootCause, "does not by itself establish a crash");
    }

    [DataTestMethod]
    [DataRow(11)]
    [DataRow(15)]
    [DataRow(51)]
    [DataRow(153)]
    public void StorageTimeoutsDoNotProveDataCorruption(int id)
    {
        var issue = AuditRuleEngine.Analyze([Event(id, "disk")]).Single();
        Assert.AreEqual("Medium", issue.Severity);
        StringAssert.Contains(issue.RootCause, "does not by itself prove");
    }

    [TestMethod]
    public void DifferentApplicationsAndServicesKeepTheirOwnOccurrences()
    {
        var wow = Event(1000, "Application Error", "Application", xml: AppXml("Wow.exe"));
        var other = Event(1000, "Application Error", "Application", xml: AppXml("Editor.exe"));
        var search = Event(7031, "Service Control Manager", xml: ServiceXml("Windows Search"));
        var service = Event(7031, "Service Control Manager", xml: ServiceXml("Other Service"));
        var issues = AuditRuleEngine.Analyze([wow, other, wow, search, service, search]);
        Assert.AreEqual(4, issues.Count);
        Assert.AreEqual(2, issues.Single(issue => issue.Affected == "Wow.exe").Occurrences);
        Assert.AreEqual(1, issues.Single(issue => issue.Affected == "Editor.exe").Occurrences);
        Assert.AreEqual(2, issues.Single(issue => issue.Affected == "Windows Search").Occurrences);
        Assert.IsTrue(AuditRuleEngine.MatchesEvidence(issues.Single(issue => issue.Affected == "Wow.exe"), wow));
        Assert.IsFalse(AuditRuleEngine.MatchesEvidence(issues.Single(issue => issue.Affected == "Wow.exe"), other));
        Assert.IsFalse(AuditRuleEngine.MatchesEvidence(issues.Single(issue => issue.Affected == "Windows Search"), service));
    }

    [TestMethod]
    public void StructuredNamesAreUsedAcrossLocalizedDescriptions()
    {
        var localized = Event(1000, "Application Error", "Application", message: "本地化消息。", xml: AppXml("C:\\Games\\Wow.exe"));
        var english = Event(1000, "Application Error", "Application", message: "Faulting application name: WOW.EXE, version: 1");
        var issue = AuditRuleEngine.Analyze([localized, english]).Single();
        Assert.AreEqual("Wow.exe", issue.Affected);
        Assert.AreEqual(2, issue.Occurrences);
        Assert.AreEqual("Wow.exe", AuditRuleEngine.GetAffectedSubject(Event(1000, "Application Error", "Application", message: "故障应用程序名称：Wow.exe，版本：1")));
    }

    [TestMethod]
    [DataRow("Faulting module name: Other.dll\nException code: 0xc0000005")]
    [DataRow("")]
    public void OneApplicationsDifferentOrMissingCrashDetailsDoNotBecomeASingleCause(string otherDetails)
    {
        var issue = AuditRuleEngine.Analyze([
            Event(1000, "Application Error", "Application", message: "Faulting application name: Wow.exe\nFaulting module name: D3D12Core.dll\nException code: 0xc0000005"),
            Event(1000, "Application Error", "Application", message: "Faulting application name: Wow.exe\n" + otherDetails)]).Single();
        Assert.AreEqual("Wow.exe", issue.Affected);
        Assert.AreEqual(2, issue.Occurrences);
        Assert.AreEqual("Application Crash: Wow.exe", issue.Title);
        Assert.IsFalse(issue.RootCause.Contains("D3D12Core.dll", StringComparison.Ordinal));
        StringAssert.Contains(issue.RootCause, "do not assume they share one cause");
    }

    [TestMethod]
    public void MixedExceptionCodesAreNotAttributedToEveryCrashOfTheSameApplication()
    {
        var issue = AuditRuleEngine.Analyze([
            Event(1000, "Application Error", "Application", message: "Faulting application name: Wow.exe\nFaulting module name: D3D12Core.dll\nException code: 0xc0000005"),
            Event(1000, "Application Error", "Application", message: "Faulting application name: Wow.exe\nFaulting module name: D3D12Core.dll\nException code: 0xc0000374")]).Single();
        StringAssert.Contains(issue.Title, "D3D12Core.dll");
        Assert.IsFalse(issue.RootCause.Contains("0xc0000005", StringComparison.Ordinal));
        Assert.IsFalse(issue.RootCause.Contains("0xc0000374", StringComparison.Ordinal));
        StringAssert.Contains(issue.RootCauseZh, "不能假定具有同一根因");
    }

    [TestMethod]
    public void ArbitraryMessageTextCannotCreateAnAffectedIdentity()
    {
        var issue = AuditRuleEngine.Analyze([
            Event(1000, "UnrelatedProvider", "Application", message: "Faulting application name: A.exe"),
            Event(1000, "UnrelatedProvider", "Application", message: "Faulting application name: B.exe")]).Single();
        Assert.AreEqual("UnrelatedProvider", issue.Affected);
        Assert.AreEqual(2, issue.Occurrences);
        var unknown = Event(7031, "Service Control Manager", message: "The first arbitrary sentence names a service.");
        Assert.AreEqual(string.Empty, AuditRuleEngine.GetAffectedSubject(unknown));
    }

    [TestMethod]
    [DataRow(7000, "The Windows Search service failed to start due to the following error:")]
    [DataRow(7001, "The Windows Search service depends on the Dependency service which failed to start because of the following error:")]
    [DataRow(7022, "The Windows Search service hung on starting.")]
    [DataRow(7023, "The Windows Search service terminated with the following error:")]
    [DataRow(7024, "The Windows Search service terminated with the following service-specific error:")]
    [DataRow(7031, "The Windows Search service terminated unexpectedly.  It has done this 1 time(s).  The following corrective action will be taken in 30000 milliseconds: Restart the service.")]
    [DataRow(7034, "The Windows Search service terminated unexpectedly.  It has done this 1 time(s).")]
    [DataRow(7040, "The start type of the Windows Search service was changed from auto start to demand start.")]
    [DataRow(7042, "The Windows Search service was successfully sent a stop control.")]
    [DataRow(7045, "A service was installed in the system.\n\nService Name:  Windows Search\nService File Name: C:\\Windows\\Search.exe")]
    public void OfficialScmMessageTemplatesRetainServiceIdentityWithoutXml(int id, string message)
    {
        var evidence = Event(id, "Service Control Manager", message: message);
        Assert.AreEqual("Windows Search", AuditRuleEngine.GetAffectedSubject(evidence));
        Assert.AreEqual("Windows Search", AuditRuleEngine.Analyze([evidence]).Single().Affected);
        Assert.AreEqual(string.Empty, AuditRuleEngine.GetAffectedSubject(evidence with { ProviderName = "Other Provider" }));
        Assert.AreEqual(string.Empty, AuditRuleEngine.GetAffectedSubject(evidence with { LogName = "Application" }));
    }

    [TestMethod]
    public void ActualSavedScmMessagesKeepDifferentServicesSeparateWithoutXml()
    {
        // Minimal first lines from a real weekly scan; neither record has RawXml.
        var issues = AuditRuleEngine.Analyze([
            Event(7023, "Service Control Manager", message: "The Downloaded Maps Manager service terminated with the following error: "),
            Event(7023, "Service Control Manager", message: "The Microsoft Usage and Quality Insights service terminated with the following error: ")]);
        Assert.AreEqual(2, issues.Count);
        CollectionAssert.AreEquivalent(new[] { "Downloaded Maps Manager", "Microsoft Usage and Quality Insights" }, issues.Select(issue => issue.Affected).ToArray());
        Assert.IsTrue(issues.All(issue => issue.Severity == "Medium"));
    }

    [TestMethod]
    public void ApplicationHangTemplateIdentifiesTheProgramWithoutXml()
    {
        var evidence = Event(1002, "Application Hang", "Application", message:
            "The program Wow.exe version 1.0 stopped interacting with Windows and was closed. To see if more information about the problem is available, check the problem history in the Security and Maintenance control panel.");
        Assert.AreEqual("Wow.exe", AuditRuleEngine.GetAffectedSubject(evidence));
        Assert.AreEqual("Application Hang: Wow.exe", AuditRuleEngine.Analyze([evidence]).Single().Title);
        Assert.AreEqual(string.Empty, AuditRuleEngine.GetAffectedSubject(evidence with { ProviderName = "Application Error" }));
        Assert.AreEqual(string.Empty, AuditRuleEngine.GetAffectedSubject(evidence with { Message = "The program Wow.exe version 1.0 started normally." }));
        Assert.AreEqual(string.Empty, AuditRuleEngine.GetAffectedSubject(Event(7000, "Service Control Manager", message: "The Windows Search service terminated unexpectedly.")));
    }

    [TestMethod]
    public void MalformedXmlFallsBackToRecognizedMessageFields()
    {
        var issue = AuditRuleEngine.Analyze([Event(1000, "Application Error", "Application", message: "Faulting application name: Wow.exe", xml: "<Event>")]).Single();
        Assert.AreEqual("Wow.exe", issue.Affected);
    }

    [TestMethod]
    public void InformationalConnectionAndVssEventsDoNotBecomeFailures()
    {
        var issues = AuditRuleEngine.Analyze([
            Event(8000, "Microsoft-Windows-WLAN-AutoConfig", "Microsoft-Windows-WLAN-AutoConfig/Operational", 4),
            Event(16384, "VSS", "Application", 4)]);
        Assert.IsTrue(issues.All(issue => issue.Severity == "Low"));
        Assert.IsTrue(issues.All(issue => !issue.Title.Contains("Failure", StringComparison.OrdinalIgnoreCase)));
    }

    private static string AppXml(string name) => $"<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><EventData><Data Name='AppName'>{name}</Data><Data Name='ModuleName'>D3D12Core.dll</Data><Data Name='ExceptionCode'>c0000005</Data></EventData></Event>";

    private static string ServiceXml(string name) => $"<Event><EventData><Data Name='param1'>{name}</Data></EventData></Event>";
}
