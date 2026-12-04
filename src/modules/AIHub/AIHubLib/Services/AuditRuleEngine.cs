// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

namespace Kit.AIHubLib.Services;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Kit.AIHubLib.Models;

/// <summary>Conservative, bilingual assessment of recognized Windows event evidence.</summary>
public static class AuditRuleEngine
{
    private static readonly char[] LineSeparators = ['\r', '\n'];

    /// <summary>Groups only verified event identities and affected applications/services.</summary>
    public static List<AuditIssueEnhanced> Analyze(IReadOnlyList<SecurityEvent> events)
    {
        var issues = new List<AuditIssueEnhanced>();
        var grouped = events.Select(ReadEvidence).GroupBy(item => (
            Log: (item.Event.LogName ?? string.Empty).ToUpperInvariant(),
            Provider: (item.Event.ProviderName ?? string.Empty).ToUpperInvariant(),
            item.Event.EventId,
            Subject: item.Subject.ToUpperInvariant()));

        foreach (var group in grouped)
        {
            Evidence details = group.First();
            SecurityEvent first = details.Event;
            var evidence = group.Select(item => item.Event).ToArray();
            int? observedLevel = AuditRiskPolicy.MostSevereLevel(evidence);
            int id = first.EventId;
            string provider = first.ProviderName ?? string.Empty;
            string log = first.LogName ?? string.Empty;
            string subject = string.IsNullOrWhiteSpace(details.Subject) ? provider : details.Subject;
            bool sameModule = group.All(item => string.Equals(item.Module, details.Module, StringComparison.OrdinalIgnoreCase));
            bool sameException = group.All(item => string.Equals(item.Exception, details.Exception, StringComparison.OrdinalIgnoreCase));
            string module = sameModule ? details.Module : string.Empty;
            string exception = sameException ? details.Exception : string.Empty;
            string summary = CleanMessageSummary(first.Message ?? string.Empty);
            string severity = observedLevel is 1 or 2 or 3 ? "Medium" : "Low";
            string category = log.Equals("Application", StringComparison.OrdinalIgnoreCase) ? "Application"
                : log.Equals("Setup", StringComparison.OrdinalIgnoreCase) ? "Configuration"
                : log.Equals("ForwardedEvents", StringComparison.OrdinalIgnoreCase) ? "Network" : "System";
            string title = $"{provider} (Event {id})";
            string titleZh = $"{provider}（事件 ID: {id}）";
            string rootCause = "The event records component activity. Its cause and user-visible impact are not established by the event ID or level alone.";
            string rootCauseZh = "事件记录了组件活动；仅凭事件 ID 或日志等级不能确定根因及实际影响。";

            bool Source(string channel, params string[] names) => AuditRiskPolicy.IsSource(first, channel, names);
            bool scm = Source("System", "Service Control Manager");

            if (AuditRiskPolicy.RequiresHighRisk(first))
            {
                severity = "High";
                if (id is 41 or 6008)
                {
                    category = "Stability";
                    title = "Unexpected System Shutdown";
                    titleZh = id == 41 ? "系统内核记录到未正常关机 (Kernel-Power 41)" : "系统上一次未正常关机 (EventLog 6008)";
                    rootCause = "Windows recorded an unclean shutdown or restart. The event does not establish whether power loss, a forced shutdown or a kernel crash caused it.";
                    rootCauseZh = "Windows 记录到未正常关机或重启；该事件不能单独区分断电、强制关机或内核崩溃等原因。";
                }
                else if (id == 1001)
                {
                    category = "Stability";
                    title = "System BugCheck Report";
                    titleZh = "系统内核崩溃报告 (BugCheck 1001)";
                    rootCause = "The system error reporting provider recorded a kernel bugcheck. The stop code and matching dump must be examined before naming a driver or hardware cause.";
                    rootCauseZh = "系统错误报告提供程序记录了内核蓝屏；需核对停止代码及对应转储后，才能判断驱动或硬件根因。";
                }
                else
                {
                    category = "Reliability";
                    title = id == 55 ? "File System Corruption Reported" : "Disk Bad Block Reported";
                    titleZh = id == 55 ? "文件系统报告数据结构损坏 (NTFS 55)" : "磁盘报告坏块 (Disk 7)";
                    rootCause = id == 55
                        ? "NTFS reported corrupt filesystem structures. Identify the affected volume and preserve its data; the event alone does not identify the underlying hardware or software cause."
                        : "The disk provider reported a bad block. Identify the affected device and preserve its data; the record alone does not establish which storage component caused the failure.";
                    rootCauseZh = id == 55
                        ? "NTFS 报告文件系统结构损坏。应定位受影响的卷并保护数据；单条事件不能确定底层硬件或软件原因。"
                        : "磁盘提供程序报告坏块。应定位受影响的设备并保护数据；单条事件不能确定具体故障组件。";
                }
            }
            else if (id == 1000 && Source("Application", "Application Error"))
            {
                severity = "Medium";
                category = "Application";
                title = $"Application Crash: {subject}" + (module.Length == 0 ? string.Empty : $" (faulting module {module})");
                titleZh = $"应用程序崩溃: {subject}" + (module.Length == 0 ? string.Empty : $"（故障模块 {module}）");
                rootCause = $"{subject} has a recorded application crash."
                    + (module.Length == 0 ? string.Empty : $" The records name {module} as the faulting module.")
                    + (exception.Length == 0 ? string.Empty : $" Exception code: {exception}.")
                    + (sameModule && sameException ? string.Empty : " The records contain different or incomplete module/exception details; do not assume they share one cause.")
                    + " The underlying cause is unconfirmed; this does not establish Windows corruption or system-wide failure.";
                rootCauseZh = $"{subject} 有应用崩溃记录。"
                    + (module.Length == 0 ? string.Empty : $"记录中的故障模块为 {module}。")
                    + (exception.Length == 0 ? string.Empty : $"异常代码为 {exception}。")
                    + (sameModule && sameException ? string.Empty : "这些记录的模块或异常信息不同或不完整，不能假定具有同一根因。")
                    + "根因尚未确定，不能据此认定 Windows 损坏或整机故障。";
            }
            else if (id == 1002 && Source("Application", "Application Hang"))
            {
                severity = "Medium";
                category = "Application";
                title = $"Application Hang: {subject}";
                titleZh = $"应用程序无响应: {subject}";
                rootCause = "The application stopped responding. A hang record does not establish a deadlock, resource bottleneck or system-wide outage without further evidence.";
                rootCauseZh = "应用程序停止响应；尚需其他证据才能确定是否为死锁、资源瓶颈或整机中断。";
            }
            else if (id == 1001 && Source("Application", "Windows Error Reporting"))
            {
                category = "Application";
                title = "Application Problem Report";
                titleZh = "应用程序问题报告 (Windows Error Reporting 1001)";
                rootCause = "Windows Error Reporting recorded a problem report. This application-channel report is not proof of a kernel bugcheck; inspect its problem signature and affected program.";
                rootCauseZh = "Windows 错误报告记录了问题报告；此应用日志记录不能证明发生内核蓝屏，应核对问题签名和受影响程序。";
            }
            else if (scm && id is 7000 or 7001 or 7022 or 7023 or 7024 or 7031 or 7034 or 7026)
            {
                severity = "Medium";
                category = "System";
                (title, titleZh) = id switch
                {
                    7000 or 7001 => ($"Service Start Failure: {subject}", $"服务启动失败: {subject}"),
                    7022 => ($"Service Start Timeout: {subject}", $"服务启动超时: {subject}"),
                    7026 => ("Boot Driver Load Failure", "启动驱动加载失败 (SCM 7026)"),
                    7031 or 7034 => ($"Service Terminated Unexpectedly: {subject}", $"服务意外终止: {subject}"),
                    _ => ($"Service Reported an Error: {subject}", $"服务报告错误: {subject}"),
                };
                rootCause = $"Service Control Manager recorded a failure involving {subject}. Confirm its error code, dependencies and actual feature impact; this record does not establish a system-wide failure or a root cause.";
                rootCauseZh = $"服务控制管理器记录了 {subject} 的异常。需核对具体错误码、依赖及实际功能影响，不能据此认定整机故障或根因。";
            }
            else if (scm && id == 7042)
            {
                title = $"Service Control Notification: {subject}";
                titleZh = $"服务控制通知: {subject}";
                rootCause = "Service Control Manager recorded that a service control was sent successfully. Check the control type, stated reason and service state; this does not by itself establish a crash or system-wide outage.";
                rootCauseZh = "服务控制管理器记录了成功发送服务控制指令。应核对控制类型、记录原因及服务状态；单条通知不能证明服务崩溃或整机中断。";
            }
            else if (scm && id is 7040 or 7045)
            {
                severity = id == 7040 ? "Low" : "Medium";
                category = "Configuration";
                title = id == 7040 ? $"Service Start Type Changed: {subject}" : $"New Service Installed: {subject}";
                titleZh = id == 7040 ? $"服务启动类型变更: {subject}" : $"新增服务: {subject}";
                rootCause = "A service configuration change was recorded. Compare it with expected software installation or administrator activity before treating it as a problem.";
                rootCauseZh = "记录到服务配置变更；应先与预期的软件安装或管理员操作对照，再判断是否存在问题。";
            }
            else if (id is 10016 or 10010 && Source("System", "Microsoft-Windows-DistributedCOM", "DCOM"))
            {
                severity = id == 10016 ? "Low" : "Medium";
                category = "Configuration";
                title = id == 10016 ? "DCOM Local Activation Permission Event" : "DCOM Server Registration Timeout";
                titleZh = id == 10016 ? "DCOM 本地激活权限事件" : "DCOM 服务器注册超时";
                rootCause = id == 10016 ? "DCOM recorded an activation permission event. Common instances are expected Windows behavior; confirm an affected application before changing permissions."
                    : "A DCOM server did not register within the timeout. The record does not identify why registration was delayed.";
                rootCauseZh = id == 10016 ? "DCOM 记录了激活权限事件，常见情况属于预期的 Windows 行为；修改权限前应先确认实际受影响的应用。"
                    : "DCOM 服务器未在期限内完成注册，记录本身不能确定延迟原因。";
            }
            else if (id == 219 && Source("System", "Microsoft-Windows-Kernel-PnP"))
            {
                severity = "Medium";
                category = "Configuration";
                title = "PnP Driver Load Warning";
                titleZh = "即插即用驱动加载警告";
                rootCause = "A device driver did not load at the recorded time. Verify the device's current state and whether it subsequently loaded successfully.";
                rootCauseZh = "设备驱动在记录时刻未能加载；需核对设备当前状态及随后是否已成功加载。";
            }
            else if (id == 1530 && Source("Application", "Microsoft-Windows-User Profiles Service"))
            {
                severity = "Low";
                title = "User Profile Registry Handles Still Open";
                titleZh = "用户注销时注册表句柄仍被占用";
                rootCause = "Applications retained registry hive handles during logoff. Check for a recurring user-profile problem before treating this cleanup event as a fault.";
                rootCauseZh = "注销时应用仍持有用户注册表句柄；应先确认是否反复出现用户配置问题，再将此清理记录判断为故障。";
            }
            else if (id == 1014 && Source("System", "Microsoft-Windows-DNS-Client"))
            {
                severity = "Medium";
                category = "Network";
                title = "DNS Name Resolution Timed Out";
                titleZh = "DNS 域名解析超时";
                rootCause = "The DNS client recorded a lookup timeout. The event does not determine whether the cause was local connectivity, the configured resolver or a transient remote failure.";
                rootCauseZh = "DNS 客户端记录了解析超时；仅凭该事件不能区分本地连接、配置的解析器或临时远端故障。";
            }
            else if (id is 1008 or 1020 or 2001 or 2003 && Source("Application", "Microsoft-Windows-Perflib", "Perflib"))
            {
                severity = "Low";
                title = "Performance Counter Collection Warning";
                titleZh = "性能计数器采集警告";
                rootCause = "A performance counter operation reported a problem. Confirm whether monitoring data is missing; this alone does not establish an application or system outage.";
                rootCauseZh = "性能计数器操作报告异常；应确认监控数据是否缺失，不能据此认定应用或整机中断。";
            }
            else if (id == 10 && Source("Application", "Microsoft-Windows-WMI", "WinMgmt"))
            {
                title = "WMI Event Filter Report";
                titleZh = "WMI 事件筛选器报告";
                rootCause = "WMI recorded a filter activation problem. Inspect the namespace and error code; a query error does not prove repository corruption.";
                rootCauseZh = "WMI 记录了筛选器激活问题；需查看命名空间及错误码，查询错误不能证明存储库损坏。";
            }
            else if (id is 131 or 200 or 201 or 202 && Source("Microsoft-Windows-DeviceSetupManager/Admin", "Microsoft-Windows-DeviceSetupManager"))
            {
                severity = observedLevel is 1 or 2 or 3 ? "Medium" : "Low";
                category = "Configuration";
                title = "Device Setup Status";
                titleZh = "设备安装状态记录";
                rootCause = "Device Setup Manager recorded device metadata or connectivity status. Inspect the event details and device function before attributing an installation failure.";
                rootCauseZh = "设备安装管理器记录了设备元数据或连接状态；判断安装失败前，应核对具体内容及设备功能。";
            }
            else if (id is 16384 or 16394 && Source("Application", "VSS"))
            {
                title = "Volume Shadow Copy Status";
                titleZh = "卷影复制状态记录";
                rootCause = "VSS recorded service activity. Confirm a failed backup or an explicit error before interpreting the event as a snapshot failure.";
                rootCauseZh = "VSS 记录了服务活动；应先确认备份失败或明确错误，不能仅凭此事件 ID 判定快照失败。";
            }
            else if ((id is 11 or 15 or 51 or 153 && Source("System", "disk"))
                || (id == 129 && Source("System", "storahci", "stornvme", "iaStorA", "iaStorAC")))
            {
                severity = "Medium";
                category = "Reliability";
                title = $"Storage I/O Warning: {provider}";
                titleZh = $"存储 I/O 异常: {provider}";
                rootCause = "The storage provider recorded an I/O or device availability problem. It does not by itself prove filesystem corruption, bad sectors or a failed drive.";
                rootCauseZh = "存储提供程序记录了 I/O 或设备可用性异常；单条记录不能证明文件系统损坏、坏道或硬盘故障。";
            }
            else if (id is 10000 or 10001 or 8000 && Source("Microsoft-Windows-WLAN-AutoConfig/Operational", "Microsoft-Windows-WLAN-AutoConfig"))
            {
                category = "Network";
                title = "Wireless Connection State Event";
                titleZh = "无线连接状态事件";
                rootCause = "WLAN AutoConfig recorded connection activity. The event ID alone does not establish a failed connection or interruption.";
                rootCauseZh = "WLAN 自动配置记录了连接活动；仅凭事件 ID 不能判断连接失败或中断。";
            }
            else if (observedLevel is 1 or 2)
            {
                title = $"Error Requiring Assessment: {provider} ({id})";
                titleZh = $"待核实的错误: {provider}（{id}）";
                rootCause = "The provider marked this record Error or Critical. Its root cause and scope are unknown; the log level alone does not establish high system risk.";
                rootCauseZh = "提供程序将记录标记为 Error 或 Critical；根因及影响范围尚不明确，日志等级本身不代表系统高风险。";
            }

            var issue = new AuditIssueEnhanced
            {
                Key = $"issue-{issues.Count + 1:D4}",
                LogName = log,
                Source = provider,
                EventRef = id.ToString(CultureInfo.InvariantCulture),
                EventId = id.ToString(CultureInfo.InvariantCulture),
                EventTimestamp = first.TimeCreated?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? string.Empty,
                Title = title,
                TitleZh = titleZh,
                Description = summary.Length == 0 ? $"{provider} recorded event {id} in {log}." : summary,
                DescriptionZh = summary.Length == 0 ? $"{provider} 在 {log} 中记录了事件 {id}。" : summary,
                Severity = AuditRiskPolicy.ApplySeverityFloor(severity, evidence),
                ObservedEventLevel = observedLevel,
                Category = category,
                Affected = subject,
                RootCause = rootCause,
                RootCauseZh = rootCauseZh,
                Occurrences = evidence.Length,
            };
            issue.RemediationPlan = AuditRemediationCatalog.Resolve(issue);
            issue.Recommendation = issue.RemediationPlan.ConditionalAction;
            issue.RecommendationZh = issue.RemediationPlan.ConditionalActionZh;
            issues.Add(issue);
        }

        return AuditRiskPolicy.OrderFindings(issues).ToList();
    }

    /// <summary>Returns an identity only from documented fields of a recognized application/service event.</summary>
    public static string GetAffectedSubject(SecurityEvent evidence) => ReadEvidence(evidence).Subject;

    /// <summary>Matches a local rule finding to evidence without merging unrelated application/service targets.</summary>
    public static bool MatchesEvidence(AuditIssue finding, SecurityEvent evidence)
    {
        if (!string.Equals(finding.LogName, evidence.LogName, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(finding.Source, evidence.ProviderName, StringComparison.OrdinalIgnoreCase)
            || !int.TryParse(finding.EventId, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)
            || id != evidence.EventId)
        {
            return false;
        }

        string subject = GetAffectedSubject(evidence);
        return string.Equals(finding.Affected, subject.Length == 0 ? evidence.ProviderName : subject, StringComparison.OrdinalIgnoreCase);
    }

    private static Evidence ReadEvidence(SecurityEvent evidence)
    {
        bool crash = AuditRiskPolicy.IsEvent(evidence, "Application", 1000, "Application Error");
        bool hang = AuditRiskPolicy.IsEvent(evidence, "Application", 1002, "Application Hang");
        bool service = AuditRiskPolicy.IsSource(evidence, "System", "Service Control Manager")
            && evidence.EventId is 7000 or 7001 or 7022 or 7023 or 7024 or 7031 or 7034 or 7040 or 7042 or 7045;
        if (!crash && !hang && !service)
        {
            return new(evidence, string.Empty, string.Empty, string.Empty);
        }

        var data = ReadEventData(evidence.RawXml);
        string Field(params string[] names) => names.Select(name => data.GetValueOrDefault(name)).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;
        string message = evidence.Message ?? string.Empty;
        string subject = service ? Field("ServiceName", "param1") : Field("AppName", "ApplicationName", "ExeFileName");
        if (subject.Length == 0)
        {
            subject = service ? ExtractLabel(message, "Service name", "服务名称")
                : ExtractLabel(message, "Faulting application name", "Application name", "故障应用程序名称", "错误应用程序名称", "应用程序名称");
        }

        // Live collection and saved snapshots retain FormatDescription even when XML is absent.
        // These templates belong only to the recognized provider/channel/event above.
        if (subject.Length == 0 && service) subject = ExtractServiceSubject(message, evidence.EventId);
        if (subject.Length == 0 && hang) subject = ExtractHangSubject(message);

        string module = crash ? Field("ModuleName") : string.Empty;
        if (crash && module.Length == 0) module = ExtractLabel(message, "Faulting module name", "故障模块名称", "错误模块名称");
        string exception = crash ? Field("ExceptionCode") : string.Empty;
        if (crash && exception.Length == 0) exception = ExtractLabel(message, "Exception code", "异常代码");
        return new(evidence, LimitField(subject, filename: !service), LimitField(module, filename: true), LimitField(exception, filename: false));
    }

    private static string ExtractServiceSubject(string message, int eventId)
    {
        string line = message.Split(LineSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? string.Empty;
        (string prefix, string separator, string suffix) = eventId switch
        {
            7000 => ("The ", " service failed to start due to the following error:", string.Empty),
            7001 => ("The ", " service depends on the ", " service which failed to start because of the following error:"),
            7022 => ("The ", " service hung on starting.", string.Empty),
            7023 => ("The ", " service terminated with the following error:", string.Empty),
            7024 => ("The ", " service terminated with the following service-specific error:", string.Empty),
            7031 or 7034 => ("The ", " service terminated unexpectedly.", "It has done this "),
            7040 => ("The start type of the ", " service was changed from ", " to "),
            7042 => ("The ", " service was successfully sent a ", " control."),
            _ => (string.Empty, string.Empty, string.Empty),
        };
        return ExtractTemplateSubject(line, prefix, separator, suffix);
    }

    private static string ExtractHangSubject(string message)
    {
        string line = message.Split(LineSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? string.Empty;
        return ExtractTemplateSubject(line, "The program ", " version ", " stopped interacting with Windows and was closed.");
    }

    private static string ExtractTemplateSubject(string line, string prefix, string separator, string suffix)
    {
        if (prefix.Length == 0 || separator.Length == 0 || !line.StartsWith(prefix, StringComparison.Ordinal)) return string.Empty;
        int split = line.IndexOf(separator, prefix.Length, StringComparison.Ordinal);
        if (split <= prefix.Length) return string.Empty;
        string rest = line[(split + separator.Length)..];
        if (suffix.Length == 0 ? rest.Trim().Length != 0 : !rest.Contains(suffix, StringComparison.Ordinal)) return string.Empty;
        return line[prefix.Length..split].Trim();
    }

    private static Dictionary<string, string> ReadEventData(string? rawXml)
    {
        var data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(rawXml) || rawXml.Length > 1_048_576) return data;
        try
        {
            using var input = new StringReader(rawXml);
            using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1_048_576 });
            var document = XDocument.Load(reader);
            var root = document.Root;
            if (root?.Name.LocalName != "Event") return data;
            foreach (var item in root.Elements().Where(element => element.Name.LocalName == "EventData")
                .Elements().Where(element => element.Name.LocalName == "Data"))
            {
                string? name = item.Attribute("Name")?.Value;
                if (!string.IsNullOrWhiteSpace(name)) data.TryAdd(name, item.Value.Trim());
            }
        }
        catch (XmlException)
        {
            // An unavailable/malformed event payload must not prevent the remaining evidence from being assessed.
        }

        return data;
    }

    private static string ExtractLabel(string message, params string[] labels)
    {
        foreach (string line in message.Split(LineSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int separator = line.IndexOfAny([':', '：']);
            if (separator < 0 || !labels.Any(label => string.Equals(line[..separator].Trim(), label, StringComparison.OrdinalIgnoreCase))) continue;
            string value = line[(separator + 1)..].Trim();
            int comma = value.IndexOfAny([',', '，']);
            return comma < 0 ? value : value[..comma].Trim();
        }

        return string.Empty;
    }

    private static string LimitField(string value, bool filename)
    {
        value = value.Trim();
        if (filename)
        {
            int slash = Math.Max(value.LastIndexOf('\\'), value.LastIndexOf('/'));
            if (slash >= 0) value = value[(slash + 1)..];
        }

        return value.Length <= 128 && !value.Any(char.IsControl) ? value : string.Empty;
    }

    private static string CleanMessageSummary(string raw)
    {
        string first = raw.Split(LineSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? string.Empty;
        return first.Length > 280 ? first[..280] + "..." : first;
    }

    private sealed record Evidence(SecurityEvent Event, string Subject, string Module, string Exception);
}
