namespace Kit.AiHub.UnitTests;

using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Kit.AiHub.Security;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public sealed class PolicyTemplateMigrationTests
{
    [TestMethod]
    [DataRow(false, "\n")]
    [DataRow(true, "\r\n")]
    public async Task AuditVersion5MigratesContextualRiskAndPreservesCustomPolicy(bool bom, string newline)
    {
        using var fixture = new FixtureDirectory();
        string data = fixture.PathFor("data");
        string path = Path.Combine(data, "chains", "security-audit", "AGENTS.md");
        Write(path, TaskPolicyDefaults.Version5SecurityAuditInstructions, bom, newline);
        var service = new SecurityPolicyService(data, fixture.PathFor("modules"));
        string migrated = await service.LoadTaskAgentsPolicyAsync("aihub", "security-audit");
        Assert.AreEqual(TaskPolicyDefaults.DefaultSecurityAuditInstructions, migrated);
        StringAssert.Contains(migrated, "version 6");
        StringAssert.Contains(migrated, "Windows event level is source metadata, not audit risk");
        StringAssert.Contains(migrated, "exact provider and log");
        StringAssert.Contains(migrated, "Windows Search/indexing errors");
        StringAssert.Contains(migrated, "For every High, state the supplied fact");
        byte[] firstMigration = File.ReadAllBytes(path);
        service.EnsureDefaultPolicyExists();
        CollectionAssert.AreEqual(firstMigration, File.ReadAllBytes(path));

        Write(path, TaskPolicyDefaults.Version5SecurityAuditInstructions + "!", bom, newline);
        byte[] customized = File.ReadAllBytes(path);
        service.EnsureDefaultPolicyExists();
        CollectionAssert.AreEqual(customized, File.ReadAllBytes(path), "Edited v5 policies must remain byte-for-byte intact.");
    }

    [TestMethod]
    [DataRow(false, "\n")]
    [DataRow(true, "\r\n")]
    public async Task AuditVersion4MigratesParallelWorkerPolicyAndPreservesCustomPolicy(bool bom, string newline)
    {
        using var fixture = new FixtureDirectory();
        string data = fixture.PathFor("data");
        string path = Path.Combine(data, "chains", "security-audit", "AGENTS.md");
        Write(path, TaskPolicyDefaults.Version4SecurityAuditInstructions, bom, newline);

        var service = new SecurityPolicyService(data, fixture.PathFor("modules"));
        string migrated = await service.LoadTaskAgentsPolicyAsync("aihub", "security-audit");
        Assert.AreEqual(TaskPolicyDefaults.DefaultSecurityAuditInstructions, migrated);
        StringAssert.Contains(migrated, "version 6");
        StringAssert.Contains(migrated, "host-assigned worker's evidence slice");
        StringAssert.Contains(migrated, "Review every supplied record");
        StringAssert.Contains(migrated, "do not spawn agents");

        byte[] firstMigration = File.ReadAllBytes(path);
        service.EnsureDefaultPolicyExists();
        CollectionAssert.AreEqual(firstMigration, File.ReadAllBytes(path));

        Write(path, TaskPolicyDefaults.Version4SecurityAuditInstructions.Replace("at most 80 characters", "at most 79 characters", StringComparison.Ordinal), bom, newline);
        byte[] customized = File.ReadAllBytes(path);
        service.EnsureDefaultPolicyExists();
        CollectionAssert.AreEqual(customized, File.ReadAllBytes(path), "An edited v4 AGENTS.md must survive migration byte-for-byte.");
    }

    [TestMethod]
    [DataRow(false, "\n")]
    [DataRow(true, "\r\n")]
    public async Task StructuredAuditPolicyMigratesCompactGroupedEvidenceAndPreservesCustomPolicy(bool bom, string newline)
    {
        using var fixture = new FixtureDirectory();
        string data = fixture.PathFor("data");
        string path = Path.Combine(data, "chains", "security-audit", "AGENTS.md");
        Write(path, TaskPolicyDefaults.StructuredSecurityAuditInstructions, bom, newline);
        var service = new SecurityPolicyService(data, fixture.PathFor("modules"));
        string migrated = await service.LoadTaskAgentsPolicyAsync("aihub", "security-audit");
        Assert.AreEqual(TaskPolicyDefaults.DefaultSecurityAuditInstructions, migrated);
        StringAssert.Contains(migrated, "occurrenceTimesUtc");
        StringAssert.Contains(migrated, "do not deduplicate times");
        StringAssert.Contains(migrated, "AI may dismiss them");
        StringAssert.Contains(migrated, "Host validation and execution boundaries remain authoritative");
        StringAssert.Contains(migrated, "one-sentence next-step summary");
        StringAssert.Contains(migrated, "Never omit a distinct actionable finding to save space");
        foreach (string required in new[] { "remediationPlan", "expectedResultZh", "conditionalActionZh", "riskAndRecoveryZh", "verificationZh", "how to verify recovery", "verification comes before", "never executable actions" })
        {
            StringAssert.Contains(migrated, required);
        }

        byte[] firstMigration = File.ReadAllBytes(path);
        service.EnsureDefaultPolicyExists();
        CollectionAssert.AreEqual(firstMigration, File.ReadAllBytes(path));

        Write(path, TaskPolicyDefaults.StructuredSecurityAuditInstructions.Replace("at most 80 characters", "at most 70 characters", StringComparison.Ordinal), bom, newline);
        byte[] customized = File.ReadAllBytes(path);
        service.EnsureDefaultPolicyExists();
        CollectionAssert.AreEqual(customized, File.ReadAllBytes(path), "A customized structured audit policy must survive migration byte-for-byte.");
    }

    [TestMethod]
    [DataRow(false, "\n")]
    [DataRow(true, "\r\n")]
    public async Task AuditVersion3MigratesStructuredPlansAndPreservesCustomPolicy(bool bom, string newline)
    {
        using var fixture = new FixtureDirectory();
        string data = fixture.PathFor("data");
        string path = Path.Combine(data, "chains", "security-audit", "AGENTS.md");
        Write(path, TaskPolicyDefaults.Version3SecurityAuditInstructions, bom, newline);
        var service = new SecurityPolicyService(data, fixture.PathFor("modules"));
        string migrated = await service.LoadTaskAgentsPolicyAsync("aihub", "security-audit");
        Assert.AreEqual(TaskPolicyDefaults.DefaultSecurityAuditInstructions, migrated);
        StringAssert.Contains(migrated, "remediationPlan");
        StringAssert.Contains(migrated, "expectedResultZh");
        byte[] firstMigration = File.ReadAllBytes(path);
        service.EnsureDefaultPolicyExists();
        CollectionAssert.AreEqual(firstMigration, File.ReadAllBytes(path));
        Write(path, TaskPolicyDefaults.Version3SecurityAuditInstructions + "\nCustom user rule.", bom, newline);
        byte[] customized = File.ReadAllBytes(path);
        service.EnsureDefaultPolicyExists();
        CollectionAssert.AreEqual(customized, File.ReadAllBytes(path));
    }

    [TestMethod]
    [DataRow(false, "\n")]
    [DataRow(true, "\r\n")]
    public async Task OptimizationVersion2MigratesPicturesButPreservesCustomizedPolicies(bool bom, string newline)
    {
        using var fixture = new FixtureDirectory();
        string data = fixture.PathFor("data");
        string path = Path.Combine(data, "chains", "system-optimization", "AGENTS.md");
        Write(path, TaskPolicyDefaults.Version2SystemOptimizationInstructions, bom, newline);
        var service = new SecurityPolicyService(data, fixture.PathFor("modules"));
        string migrated = await service.LoadTaskAgentsPolicyAsync("aihub", "system-optimization");
        Assert.AreEqual(TaskPolicyDefaults.DefaultSystemOptimizationInstructions, migrated);
        StringAssert.Contains(migrated, "Pictures subfolder of Downloads");
        StringAssert.Contains(migrated, "extensions, case-insensitively");
        byte[] firstMigration = File.ReadAllBytes(path);
        service.EnsureDefaultPolicyExists();
        CollectionAssert.AreEqual(firstMigration, File.ReadAllBytes(path));

        Write(path, TaskPolicyDefaults.Version2SystemOptimizationInstructions + "\nKeep my custom rule.", bom, newline);
        byte[] customized = File.ReadAllBytes(path);
        service.EnsureDefaultPolicyExists();
        CollectionAssert.AreEqual(customized, File.ReadAllBytes(path), "Custom policies must never be overwritten by the category migration.");
    }

    [TestMethod]
    [DataRow(false, "\n")]
    [DataRow(true, "\r\n")]
    public async Task OptimizationVersion3MigratesOthersFallbackAndResiduals(bool bom, string newline)
    {
        using var fixture = new FixtureDirectory();
        string data = fixture.PathFor("data");
        string path = Path.Combine(data, "chains", "system-optimization", "AGENTS.md");
        Write(path, TaskPolicyDefaults.Version3SystemOptimizationInstructions, bom, newline);
        var service = new SecurityPolicyService(data, fixture.PathFor("modules"));
        string migrated = await service.LoadTaskAgentsPolicyAsync("aihub", "system-optimization");
        Assert.AreEqual(TaskPolicyDefaults.DefaultSystemOptimizationInstructions, migrated);
        StringAssert.Contains(migrated, "Others subfolder of");
        StringAssert.Contains(migrated, "download-fallback");
        StringAssert.Contains(migrated, "temp-residual");
        StringAssert.Contains(migrated, "automatically skipped");
    }

    [TestMethod]
    [DataRow(false, "\n")]
    [DataRow(true, "\r\n")]
    public async Task OptimizationVersion4MigratesSemanticTempBucketsAndPreservesCustomPolicies(bool bom, string newline)
    {
        using var fixture = new FixtureDirectory();
        string data = fixture.PathFor("data");
        string path = Path.Combine(data, "chains", "system-optimization", "AGENTS.md");
        Write(path, TaskPolicyDefaults.Version4SystemOptimizationInstructions, bom, newline);
        var service = new SecurityPolicyService(data, fixture.PathFor("modules"));
        string migrated = await service.LoadTaskAgentsPolicyAsync("aihub", "system-optimization");
        Assert.AreEqual(TaskPolicyDefaults.DefaultSystemOptimizationInstructions, migrated);
        StringAssert.Contains(migrated, "version 5");
        StringAssert.Contains(migrated, "documents-credentials");
        StringAssert.Contains(migrated, "build-binaries-cache");

        Write(path, TaskPolicyDefaults.Version4SystemOptimizationInstructions + "\nCustom user rule.", bom, newline);
        byte[] customized = File.ReadAllBytes(path);
        service.EnsureDefaultPolicyExists();
        CollectionAssert.AreEqual(customized, File.ReadAllBytes(path));
    }

    [TestMethod]
    [DataRow(false, "\n")]
    [DataRow(true, "\r\n")]
    public async Task ShippedDefaultsMigrateTogetherAndAreIdempotent(bool bom, string newline)
    {
        using var fixture = new FixtureDirectory();
        string data = fixture.PathFor("data");
        Write(Path.Combine(data, "security.md"), PreviousGlobalPolicy(), bom, newline);
        Write(Path.Combine(data, "chains", "security-audit", "AGENTS.md"), TaskPolicyDefaults.PreviousSecurityAuditInstructions, bom, newline);
        Write(Path.Combine(data, "chains", "system-optimization", "AGENTS.md"), TaskPolicyDefaults.SnapshotSystemOptimizationInstructions, bom, newline);
        Write(Path.Combine(data, "chains", SelfTestPolicy.TaskId, "AGENTS.md"), SelfTestPolicy.PreviousInstructions, bom, newline);

        var service = new SecurityPolicyService(data, fixture.PathFor("modules"));
        Assert.AreEqual(SecurityPolicyService.GetDefaultPolicyContent(), await service.LoadGlobalPolicyAsync());
        foreach (string taskId in new[] { "security-audit", "system-optimization", SelfTestPolicy.TaskId })
        {
            Assert.AreEqual(SecurityPolicyService.GetDefaultTaskPolicy(taskId), await service.LoadTaskAgentsPolicyAsync("aihub", taskId));
        }

        string[] paths = [service.GlobalSecurityPolicyPath, service.GetTaskPolicyPath("security-audit"), service.GetTaskPolicyPath("system-optimization"), service.GetTaskPolicyPath(SelfTestPolicy.TaskId)];
        byte[][] firstMigration = paths.Select(File.ReadAllBytes).ToArray();
        service.EnsureDefaultPolicyExists();
        for (int index = 0; index < paths.Length; index++)
        {
            CollectionAssert.AreEqual(firstMigration[index], File.ReadAllBytes(paths[index]), paths[index]);
        }
    }

    [TestMethod]
    public async Task OneCharacterCustomizationsArePreservedByteForByte()
    {
        using var fixture = new FixtureDirectory();
        string data = fixture.PathFor("data");
        string[] paths =
        [
            Path.Combine(data, "security.md"),
            Path.Combine(data, "chains", "security-audit", "AGENTS.md"),
            Path.Combine(data, "chains", "system-optimization", "AGENTS.md"),
            Path.Combine(data, "chains", SelfTestPolicy.TaskId, "AGENTS.md"),
        ];
        string[] contents = [PreviousGlobalPolicy(), TaskPolicyDefaults.PreviousSecurityAuditInstructions, TaskPolicyDefaults.SnapshotSystemOptimizationInstructions, SelfTestPolicy.PreviousInstructions];
        for (int index = 0; index < paths.Length; index++)
        {
            Write(paths[index], contents[index] + "!", bom: true, "\r\n");
        }

        byte[][] original = paths.Select(File.ReadAllBytes).ToArray();
        var service = new SecurityPolicyService(data, fixture.PathFor("modules"));
        service.EnsureDefaultPolicyExists();
        Assert.IsTrue((await service.LoadGlobalPolicyAsync()).EndsWith('!'));
        for (int index = 0; index < paths.Length; index++)
        {
            CollectionAssert.AreEqual(original[index], File.ReadAllBytes(paths[index]), paths[index]);
        }
    }

    [TestMethod]
    public async Task SelfTestSupportsFallbackAndExplicitReset()
    {
        using var fixture = new FixtureDirectory();
        var service = new SecurityPolicyService(fixture.PathFor("data"), fixture.PathFor("modules"));
        File.Delete(service.GetTaskPolicyPath(SelfTestPolicy.TaskId));
        Assert.AreEqual(SelfTestPolicy.Instructions, await service.LoadTaskAgentsPolicyAsync("aihub", SelfTestPolicy.TaskId));
        Assert.AreEqual(SelfTestPolicy.Instructions, await service.LoadTaskAgentsPolicyAsync("kit", SelfTestPolicy.TaskId));
        Assert.AreEqual(string.Empty, await service.LoadTaskAgentsPolicyAsync("external-plugin", SelfTestPolicy.TaskId));

        await service.SaveTaskPolicyAsync(SelfTestPolicy.TaskId, "custom self-test policy");
        Assert.AreEqual("custom self-test policy", await service.LoadTaskAgentsPolicyAsync("aihub", SelfTestPolicy.TaskId));
        service.ResetTaskPolicy(SelfTestPolicy.TaskId);
        Assert.AreEqual(SelfTestPolicy.Instructions, await service.LoadTaskAgentsPolicyAsync("aihub", SelfTestPolicy.TaskId));
    }

    private static string PreviousGlobalPolicy()
    {
        var assembly = typeof(PolicyTemplateMigrationTests).Assembly;
        string resource = assembly.GetManifestResourceNames().Single(name => name.EndsWith("Fixtures.Policies.global-v1.md", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static void Write(string path, string content, bool bom, string newline)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content.ReplaceLineEndings(newline), new UTF8Encoding(bom));
    }
}
