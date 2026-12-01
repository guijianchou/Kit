namespace Kit.AiHub.UnitTests;

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kit.AiHub.Contract;
using Kit.AiHub.Engine;
using Kit.AiHub.Models;
using Kit.AiHub.UnitTests.Fixtures;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public sealed class KernelExecutionTests
{
    [TestMethod]
    public async Task ProcessDrainsBothPipesBeforeWaitingForExit()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        KernelProcessResult result = await KernelProcessRunner.RunAsync(fixture.Process("drain"), null,
            TimeSpan.FromSeconds(10), CancellationToken.None, 256 * 1024, 256 * 1024);
        Assert.AreEqual(KernelProcessFailure.None, result.Failure);
        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(131072, result.StandardOutput.Length);
        Assert.AreEqual(131072, result.StandardError.Length);
    }

    [TestMethod]
    public async Task CancellationDuringBlockedInputTerminatesTheProcessTree()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        using var cancellation = new CancellationTokenSource();
        Task<KernelProcessResult> running = KernelProcessRunner.RunAsync(fixture.Process("block-stdin"), new string('x', 2 * 1024 * 1024),
            TimeSpan.FromSeconds(20), cancellation.Token);
        await fixture.WaitForFileAsync("children.json");
        var elapsed = Stopwatch.StartNew();
        cancellation.Cancel();
        KernelProcessResult result = await running;
        Assert.AreEqual(KernelProcessFailure.Cancelled, result.Failure);
        Assert.IsTrue(elapsed.Elapsed < TimeSpan.FromSeconds(5));
        fixture.AssertChildrenExited();
    }

    [TestMethod]
    public async Task TimeoutTerminatesTheProcessTree()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        KernelProcessResult result = await KernelProcessRunner.RunAsync(fixture.Process("spawn"), null,
            TimeSpan.FromSeconds(3), CancellationToken.None);
        Assert.AreEqual(KernelProcessFailure.Timeout, result.Failure);
        fixture.AssertChildrenExited();
    }

    [TestMethod]
    public async Task DetachedDescendantCannotHoldTheOutputPipesOpen()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        KernelProcessResult result = await KernelProcessRunner.RunAsync(fixture.Process("detach"), null,
            TimeSpan.FromSeconds(10), CancellationToken.None);
        Assert.AreEqual(KernelProcessFailure.None, result.Failure);
        fixture.AssertChildrenExited();
    }

    [TestMethod]
    public async Task OutputLimitsTerminateTheWriterAndPreserveExitClassification()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        foreach (string scenario in new[] { "flood-output", "flood-error" })
        {
            var elapsed = Stopwatch.StartNew();
            KernelProcessResult limited = await KernelProcessRunner.RunAsync(fixture.Process(scenario), null,
                TimeSpan.FromSeconds(10), CancellationToken.None, 1024, 1024);
            elapsed.Stop();
            string context = $"scenario={scenario}, failure={limited.Failure}, exitCode={limited.ExitCode}, elapsedMs={elapsed.Elapsed.TotalMilliseconds:F0}";
            Assert.AreEqual(KernelProcessFailure.OutputLimit, limited.Failure, context);
            Assert.IsTrue(elapsed.Elapsed < TimeSpan.FromSeconds(5), context);
        }

        var rejectedElapsed = Stopwatch.StartNew();
        KernelProcessResult rejected = await KernelProcessRunner.RunAsync(fixture.Process("nonzero"), null,
            TimeSpan.FromSeconds(10), CancellationToken.None);
        rejectedElapsed.Stop();
        string rejectedContext = $"scenario=nonzero, failure={rejected.Failure}, exitCode={rejected.ExitCode}, elapsedMs={rejectedElapsed.Elapsed.TotalMilliseconds:F0}";
        Assert.AreEqual(KernelProcessFailure.None, rejected.Failure, rejectedContext);
        Assert.AreEqual(7, rejected.ExitCode, rejectedContext);
    }

    [TestMethod]
    public async Task BothKernelsReturnTheFinalPayloadAndActualModel()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        foreach (string kernel in new[] { "codex", "pi" })
        {
            KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target(), "synthetic input", 10);
            Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
            Assert.AreEqual("{\"issues\":[]}", result.Output);
            Assert.AreEqual("fixture-actual", result.UsedModel);
            Assert.AreEqual(0, Directory.GetDirectories(fixture.RequestRoot).Length);
            using JsonDocument capture = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.RequestRoot, "capture.json")));
            Assert.IsTrue(capture.RootElement.GetProperty("KeyMatches").GetBoolean());
            Assert.IsTrue(capture.RootElement.GetProperty("InheritedKeysAbsent").GetBoolean());
            Assert.IsFalse(capture.RootElement.GetProperty("SecretInArguments").GetBoolean());
            Assert.IsFalse(capture.RootElement.GetProperty("SecretInConfig").GetBoolean());
            string config = capture.RootElement.GetProperty("Config").GetString()!;
            if (kernel == "codex")
            {
                Assert.IsTrue(config.Contains("model_reasoning_effort = \"max\"", StringComparison.Ordinal));
                Assert.IsTrue(config.Contains("\nmodel_context_window = 256000\n", StringComparison.Ordinal));
                Assert.IsTrue(config.Contains("shell_tool = false", StringComparison.Ordinal));
                StringAssert.Contains(config, "[agents]\nenabled = false\n");
                StringAssert.Contains(config, "multi_agent = false\n");
                StringAssert.Contains(config, "multi_agent_v2 = false\n");
                StringAssert.Contains(config, "\nview_image = false\n");
                StringAssert.Contains(config, "\ncode_mode = false\ncode_mode_only = false\n");
                StringAssert.Contains(config, "\ncurrent_time_reminder = false\nsleep_tool = false\n");
                StringAssert.Contains(config, "\ngoals = false\n");
                StringAssert.Contains(config, "[tools.experimental_request_user_input]\nenabled = false\n");
                StringAssert.Contains(config, "[tools.update_plan]\nenabled = false\n");
                Assert.IsFalse(config.Contains("[tools]\nview_image", StringComparison.Ordinal), "view_image is a feature, not a ToolsToml setting.");
                Assert.IsTrue(config.Contains("approval_policy = \"never\"", StringComparison.Ordinal));
                using JsonDocument catalog = JsonDocument.Parse(capture.RootElement.GetProperty("Catalog").GetString()!);
                foreach (JsonElement model in catalog.RootElement.GetProperty("models").EnumerateArray())
                {
                    Assert.IsFalse(model.GetProperty("use_responses_lite").GetBoolean());
                    Assert.AreEqual("direct", model.GetProperty("tool_mode").GetString());
                    Assert.AreEqual("disabled", model.GetProperty("shell_type").GetString());
                    Assert.AreEqual(JsonValueKind.Null, model.GetProperty("apply_patch_tool_type").ValueKind);
                    Assert.AreEqual(0, model.GetProperty("experimental_supported_tools").GetArrayLength());
                    Assert.IsFalse(model.GetProperty("supports_search_tool").GetBoolean());
                }

                Assert.AreEqual("capability", catalog.RootElement.GetProperty("models")[0].GetProperty("retained").GetString());
            }
            else
            {
                using JsonDocument models = JsonDocument.Parse(config);
                Assert.AreEqual("openai-responses", models.RootElement.GetProperty("providers").GetProperty("kit").GetProperty("api").GetString());
                Assert.AreEqual(256_000, models.RootElement.GetProperty("providers").GetProperty("kit").GetProperty("models")[0].GetProperty("contextWindow").GetInt32());
                string[] arguments = capture.RootElement.GetProperty("Args").EnumerateArray().Select(value => value.GetString()!).ToArray();
                Assert.IsTrue(arguments.Contains("--no-tools") && arguments.Contains("--no-extensions") && arguments.Contains("--no-context-files"));
                Assert.AreEqual("max", arguments[Array.IndexOf(arguments, "--thinking") + 1]);
                Assert.IsTrue(capture.RootElement.GetProperty("SessionHome").GetString()!.StartsWith(fixture.RequestRoot, StringComparison.OrdinalIgnoreCase));
            }
        }
    }

    [TestMethod]
    [DataRow("codex", "gpt-6-luna", "max")]
    [DataRow("codex", "gpt-6-astra", "high")]
    [DataRow("codex", "gpt-6.1-sol", "max")]
    [DataRow("codex", "future-provider-model", "low")]
    [DataRow("codex", "future-provider-model", "high")]
    [DataRow("codex", "future-provider-model", "max")]
    [DataRow("pi", "gpt-6-luna", "max")]
    [DataRow("pi", "gpt-6-astra", "high")]
    [DataRow("pi", "gpt-6.1-sol", "high")]
    [DataRow("pi", "future-provider-model", "low")]
    public async Task ModelAndEffortReachTheNativeKernelUnchanged(string kernel, string model, string effort)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        AiTargetSettings target = KernelFixture.Target();
        target.Model = model;
        target.Effort = effort;
        string? diagnostic = null;

        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync(kernel, target, "synthetic input", 10,
            reportDiagnostic: message =>
            {
                if (message.StartsWith("AI route configured:", StringComparison.Ordinal))
                {
                    diagnostic = message;
                }
            });

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.IsNotNull(diagnostic);
        Assert.IsFalse(diagnostic.Contains(model, StringComparison.Ordinal));
        Assert.IsFalse(diagnostic.Contains("Effort", StringComparison.Ordinal));
        Assert.IsFalse(diagnostic.Contains("mode=", StringComparison.Ordinal));
        Assert.IsFalse(diagnostic.Contains(target.ApiKey, StringComparison.Ordinal));
        Assert.IsFalse(diagnostic.Contains(target.BaseUrl, StringComparison.Ordinal));
        Assert.IsFalse(diagnostic.Contains("synthetic input", StringComparison.Ordinal));
        Assert.AreEqual(0, Directory.GetDirectories(fixture.RequestRoot).Length);
        using JsonDocument capture = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.RequestRoot, "capture.json")));
        Assert.AreEqual(model, capture.RootElement.GetProperty("Model").GetString());
        Assert.IsTrue(capture.RootElement.GetProperty("KeyMatches").GetBoolean());
        Assert.IsTrue(capture.RootElement.GetProperty("InheritedKeysAbsent").GetBoolean());
        Assert.IsFalse(capture.RootElement.GetProperty("SecretInArguments").GetBoolean());
        Assert.IsFalse(capture.RootElement.GetProperty("SecretInConfig").GetBoolean());
        string config = capture.RootElement.GetProperty("Config").GetString()!;
        if (kernel == "codex")
        {
            Assert.IsTrue(config.Contains($"model_reasoning_effort = \"{effort}\"", StringComparison.Ordinal));
            Assert.IsTrue(config.Contains("\nmodel_context_window = 256000\n", StringComparison.Ordinal));
            Assert.IsTrue(config.Contains("wire_api = \"responses\"", StringComparison.Ordinal));
            using JsonDocument catalog = JsonDocument.Parse(capture.RootElement.GetProperty("Catalog").GetString()!);
            Assert.IsFalse(catalog.RootElement.GetProperty("models")[0].GetProperty("use_responses_lite").GetBoolean());
            Assert.AreEqual("capability", catalog.RootElement.GetProperty("models")[0].GetProperty("retained").GetString());
        }
        else
        {
            string[] arguments = capture.RootElement.GetProperty("Args").EnumerateArray().Select(value => value.GetString()!).ToArray();
            Assert.AreEqual(effort, arguments[Array.IndexOf(arguments, "--thinking") + 1]);
            using JsonDocument models = JsonDocument.Parse(config);
            Assert.AreEqual("openai-responses", models.RootElement.GetProperty("providers").GetProperty("kit").GetProperty("api").GetString());
            Assert.AreEqual(256_000, models.RootElement.GetProperty("providers").GetProperty("kit").GetProperty("models")[0].GetProperty("contextWindow").GetInt32());
        }
    }

    [TestMethod]
    [DataRow("codex")]
    [DataRow("pi")]
    public async Task NativeRetryDiagnosticsRemainSafeAndDoNotTurnRecoveryIntoFailure(string kernel)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        var diagnostics = new ConcurrentQueue<string>();
        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target("recovered"),
            "synthetic input", 10, diagnostics.Enqueue);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.IsTrue(diagnostics.Any(value => value.Contains("event=error, source=stdout", StringComparison.Ordinal) && value.Contains("reason=StreamDisconnected", StringComparison.Ordinal)));
        Assert.IsTrue(diagnostics.Any(value => value.Contains("event=retry, source=stderr", StringComparison.Ordinal)));
        Assert.IsTrue(diagnostics.Any(value => value.Contains("event=completed", StringComparison.Ordinal)));
        Assert.IsTrue(diagnostics.Any(value => value.StartsWith("AI route finished:", StringComparison.Ordinal) && value.Contains("code=None", StringComparison.Ordinal) && value.Contains("exitCode=0", StringComparison.Ordinal)));
        string messages = string.Join('\n', diagnostics);
        Assert.IsFalse(messages.Contains("synthetic-fixture-secret", StringComparison.Ordinal));
        Assert.IsFalse(messages.Contains("synthetic.invalid", StringComparison.Ordinal));
        Assert.IsFalse(messages.Contains("synthetic input", StringComparison.Ordinal));
        Assert.IsFalse(messages.Contains("{\"issues\":[]}", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("codex")]
    [DataRow("pi")]
    public async Task NonzeroNativeExitRetainsSafeHttpStatusAndExitCode(string kernel)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        var diagnostics = new ConcurrentQueue<string>();
        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target("nonzero-transport"),
            "synthetic input", 10, diagnostics.Enqueue);

        Assert.AreEqual(AiErrorCode.EndpointFailed, result.ErrorCode);
        Assert.IsTrue(result.CanFailover);
        Assert.IsTrue(diagnostics.Any(value => value.Contains("httpStatus=503, reason=ServerError", StringComparison.Ordinal)));
        Assert.IsTrue(diagnostics.Any(value => value.Contains("exitCode=7", StringComparison.Ordinal)));
        Assert.IsFalse(string.Join('\n', diagnostics).Contains("synthetic-fixture-secret", StringComparison.Ordinal));
        Assert.IsFalse(string.Join('\n', diagnostics).Contains("synthetic.invalid", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("codex")]
    [DataRow("pi")]
    public async Task CancellationKeepsDiagnosticsReportedBeforeTheProcessExited(string kernel)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        using var cancellation = new CancellationTokenSource();
        var diagnostics = new ConcurrentQueue<string>();
        var observedError = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<KernelExecutionResult> running = fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target("error-then-wait"),
            "synthetic input", 10, message =>
            {
                diagnostics.Enqueue(message);
                if (message.Contains("event=error, source=stdout", StringComparison.Ordinal))
                {
                    observedError.TrySetResult(true);
                }
            }, cancellation.Token);
        await observedError.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.IsFalse(running.IsCompleted, "The native error must be reported while its process is still waiting.");
        cancellation.Cancel();
        KernelExecutionResult result = await running;

        Assert.AreEqual(AiErrorCode.Cancelled, result.ErrorCode);
        Assert.IsTrue(diagnostics.Any(value => value.Contains("reason=StreamDisconnected", StringComparison.Ordinal)));
        Assert.IsTrue(diagnostics.Any(value => value.Contains("cancellationSource=upstream", StringComparison.Ordinal)));
        Assert.AreEqual(0, Directory.GetDirectories(fixture.RequestRoot).Length);
    }

    [TestMethod]
    [DataRow("codex")]
    [DataRow("pi")]
    public async Task FailingDiagnosticSubscriberDoesNotChangeNativeResult(string kernel)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target("recovered"),
            "synthetic input", 10, _ => throw new InvalidOperationException("synthetic callback failure"));
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
    }

    [TestMethod]
    public async Task DiagnosticLinesAreBoundedWithoutChangingCapturedOutput()
    {
        string output = new string('x', 20_000) + "\nfirst\r\nlast";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(output));
        using var reader = new StreamReader(stream);
        var lines = new ConcurrentQueue<string>();
        string captured = await KernelProcessRunner.ReadBoundedAsync(reader, 32_768, CancellationToken.None, line =>
        {
            lines.Enqueue(line);
            throw new InvalidOperationException("synthetic callback failure");
        });
        Assert.AreEqual(output, captured);
        CollectionAssert.AreEqual(new[] { "first", "last" }, lines.ToArray());
    }

    [TestMethod]
    public async Task RepeatedNativeErrorsHaveABoundedDiagnosticBudget()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        var diagnostics = new ConcurrentQueue<string>();
        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync("codex", KernelFixture.Target("many-errors"),
            "synthetic input", 10, diagnostics.Enqueue);
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.IsTrue(diagnostics.Count <= 130);
        Assert.IsTrue(diagnostics.Any(value => value.StartsWith("AI route finished:", StringComparison.Ordinal) && value.Contains("suppressedEvents=131", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow("recovered", AiErrorCode.None)]
    [DataRow("exhausted", AiErrorCode.EndpointFailed)]
    [DataRow("incomplete", AiErrorCode.EndpointFailed)]
    [DataRow("auth-recovered", AiErrorCode.None)]
    [DataRow("tool-recovered", AiErrorCode.PolicyViolation)]
    public async Task PiNativeAssistantRetryCanRecoverEndpointErrorsButNotPolicyFailures(string scenario, AiErrorCode expected)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        var diagnostics = new ConcurrentQueue<string>();
        var result = await fixture.Dispatcher.ExecuteAsync("pi", KernelFixture.Target("pi-native-" + scenario), "synthetic input", 10, diagnostics.Enqueue);
        Assert.AreEqual(expected, result.ErrorCode);
        Assert.AreEqual(expected == AiErrorCode.None, result.IsSuccess);
        if (expected != AiErrorCode.PolicyViolation)
        {
            Assert.IsTrue(diagnostics.Any(value => value.Contains("event=retry, source=stdout", StringComparison.Ordinal)));
        }

        Assert.IsFalse(string.Join('\n', diagnostics).Contains("synthetic-fixture-secret", StringComparison.Ordinal));
        Assert.AreEqual(1, Directory.GetFiles(fixture.RequestRoot, "capture-*.json").Length);
    }

    [TestMethod]
    [DataRow("codex")]
    [DataRow("pi")]
    public async Task NativeActivityIsReportedBeforeCompletionWithoutStreamingPayloads(string kernel)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        using var release = new EventWaitHandle(false, EventResetMode.ManualReset,
            $"Local\\KitAiHubFixture-{Path.GetFileName(fixture.Root)}-kit-gate-activity");
        using var cancellation = new CancellationTokenSource();
        var responding = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var diagnostics = new ConcurrentQueue<string>();
        Task<KernelExecutionResult> running = fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target("activity-wait"),
            "kit-gate-activity", 15, message =>
            {
                diagnostics.Enqueue(message);
                if (message.Contains("phase=responding", StringComparison.Ordinal))
                {
                    responding.TrySetResult();
                }
            }, cancellation.Token);
        try
        {
            await responding.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.IsFalse(running.IsCompleted);
            Assert.AreEqual(3, diagnostics.Count(message => message.Contains("event=activity,", StringComparison.Ordinal)));
            Assert.IsFalse(string.Join('\n', diagnostics).Contains("synthetic-private-content", StringComparison.Ordinal));
            release.Set();
            Assert.IsTrue((await running).IsSuccess);
        }
        finally
        {
            cancellation.Cancel();
            release.Set();
            await running;
        }
    }

    [TestMethod]
    public async Task ProbeRequiresExactlyAnEmptyIssuesArray()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        foreach (string kernel in new[] { "codex", "pi" })
        {
            Assert.IsTrue((await fixture.Dispatcher.TestConnectionAsync(KernelFixture.Target(), kernel)).Success);
            foreach (string scenario in new[] { "nonempty", "missing", "wrongtype", "duplicate", "invalid-json", "incomplete", "error" })
            {
                Assert.IsFalse((await fixture.Dispatcher.TestConnectionAsync(KernelFixture.Target(scenario), kernel)).Success);
            }
        }
    }

    [TestMethod]
    public async Task OnlyEndpointFailuresMayRequestFailoverAndErrorsRemainRedacted()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        foreach (string kernel in new[] { "codex", "pi" })
        {
            foreach (string scenario in new[] { "transport", "transport-timeout", "auth", "error", "incomplete", "tool" })
            {
                var diagnostics = new ConcurrentQueue<string>();
                var elapsed = Stopwatch.StartNew();
                KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target(scenario), "synthetic input", 10, diagnostics.Enqueue);
                elapsed.Stop();
                string context = $"kernel={kernel}, scenario={scenario}, errorCode={result.ErrorCode}, success={result.IsSuccess}, canFailover={result.CanFailover}, elapsedMs={elapsed.Elapsed.TotalMilliseconds:F0}";
                Assert.IsFalse(result.IsSuccess, context);
                Assert.AreEqual(scenario is "transport" or "transport-timeout" or "auth", result.CanFailover, context);
                Assert.IsFalse(result.ErrorMessage.Contains("synthetic-fixture-secret", StringComparison.Ordinal), context);
                if (scenario == "transport-timeout")
                {
                    Assert.AreEqual(AiErrorCode.Timeout, result.ErrorCode, context);
                }

                if (scenario == "auth")
                {
                    Assert.AreEqual(AiErrorCode.EndpointFailed, result.ErrorCode, context);
                }

                if (scenario == "tool")
                {
                    Assert.AreEqual(AiErrorCode.PolicyViolation, result.ErrorCode, context);
                    Assert.IsTrue(diagnostics.Any(value => value.Contains("event=tool", StringComparison.Ordinal)), context);
                }

                if (scenario == "transport")
                {
                    Assert.IsTrue(diagnostics.Any(value => value.Contains("event=turn.failed", StringComparison.Ordinal) && value.Contains("httpStatus=503", StringComparison.Ordinal)), context);
                }
            }
        }
    }

    [TestMethod]
    public async Task NativeModeSupportIsDelegatedAndTomlConfigurationRemainsEscaped()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        Assert.IsTrue(RouteDispatcher.IsTargetCompatible("codex", KernelFixture.Target(mode: "chat")));
        Assert.IsTrue(RouteDispatcher.IsTargetCompatible("pi", KernelFixture.Target(mode: "chat")));
        var elapsed = Stopwatch.StartNew();
        KernelExecutionResult forwarded = await fixture.Dispatcher.ExecuteAsync("codex", KernelFixture.Target(mode: "chat"), "input", 10);
        elapsed.Stop();
        Assert.IsTrue(forwarded.IsSuccess, $"kernel=codex, scenario=forwarded-chat, errorCode={forwarded.ErrorCode}, canFailover={forwarded.CanFailover}, elapsedMs={elapsed.Elapsed.TotalMilliseconds:F0}");
        using JsonDocument forwardedCapture = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.RequestRoot, "capture.json")));
        StringAssert.Contains(forwardedCapture.RootElement.GetProperty("Config").GetString()!, "wire_api = \"chat\"");

        var target = KernelFixture.Target("quoted\\\"model");
        elapsed.Restart();
        KernelExecutionResult escaped = await fixture.Dispatcher.ExecuteAsync("codex", target, "input", 10);
        elapsed.Stop();
        Assert.IsTrue(escaped.IsSuccess, $"kernel=codex, scenario=escaped-model, errorCode={escaped.ErrorCode}, canFailover={escaped.CanFailover}, elapsedMs={elapsed.Elapsed.TotalMilliseconds:F0}");
        using JsonDocument capture = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.RequestRoot, "capture.json")));
        Assert.AreEqual(target.Model, capture.RootElement.GetProperty("Model").GetString());

        elapsed.Restart();
        KernelExecutionResult chat = await fixture.Dispatcher.ExecuteAsync("pi", KernelFixture.Target(mode: "chat"), "input", 10);
        elapsed.Stop();
        Assert.IsTrue(chat.IsSuccess, $"kernel=pi, scenario=forwarded-chat, errorCode={chat.ErrorCode}, canFailover={chat.CanFailover}, elapsedMs={elapsed.Elapsed.TotalMilliseconds:F0}");
        using JsonDocument piCapture = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.RequestRoot, "capture.json")));
        using JsonDocument piConfig = JsonDocument.Parse(piCapture.RootElement.GetProperty("Config").GetString()!);
        Assert.AreEqual("openai-completions", piConfig.RootElement.GetProperty("providers").GetProperty("kit").GetProperty("api").GetString());
    }

    [TestMethod]
    public async Task OutputFileLimitAndExecutionDeadlineNeverFailOver()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        KernelExecutionResult oversized = await fixture.Dispatcher.ExecuteAsync("codex", KernelFixture.Target("large-file"), "input", 10);
        Assert.AreEqual(AiErrorCode.InvalidPayload, oversized.ErrorCode);
        Assert.IsFalse(oversized.CanFailover);
        KernelExecutionResult timeout = await fixture.Dispatcher.ExecuteAsync("pi", KernelFixture.Target("timeout"), "input", 1);
        Assert.AreEqual(AiErrorCode.Timeout, timeout.ErrorCode);
        Assert.IsFalse(timeout.CanFailover);
        Assert.AreEqual(0, Directory.GetDirectories(fixture.RequestRoot).Length);
    }

    [TestMethod]
    [DataRow("codex")]
    [DataRow("pi")]
    public async Task SuccessfulResponseSurvivesRouteDeadlineDuringCleanup(string kernel)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        bool cleanupCrossedDeadline = false;
        var dispatcher = new RouteDispatcher(fixture.Manager, fixture.RequestRoot, async (root, path, deadline) =>
        {
            Assert.IsFalse(deadline.IsCancellationRequested, "The synthetic response must finish before cleanup starts.");
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, deadline);
            }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested)
            {
                cleanupCrossedDeadline = true;
            }

            await RouteDispatcher.DeleteRequestDirectoryAsync(root, path);
        });

        KernelExecutionResult result = await dispatcher.ExecuteAsync(kernel, KernelFixture.Target(), "input", 5);

        Assert.IsTrue(cleanupCrossedDeadline);
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("{\"issues\":[]}", result.Output);
        Assert.AreEqual("none", result.Diagnostics?.CancellationSource);
        Assert.IsFalse(result.CanFailover);
        Assert.AreEqual(0, Directory.GetDirectories(fixture.RequestRoot).Length);
    }

    [TestMethod]
    [DataRow("codex")]
    [DataRow("pi")]
    public async Task CompletedNativeResponseGetsBoundedTimeToExitPastRouteDeadline(string kernel)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        var messages = new ConcurrentQueue<string>();
        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target("completion-delay"),
            "input", 3, messages.Enqueue);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("{\"issues\":[]}", result.Output);
        Assert.IsFalse(result.CanFailover);
        AiRouteDiagnostics diagnostics = result.Diagnostics!;
        Assert.IsTrue(diagnostics.CompletionGraceMilliseconds is > 0 and <= 5_000);
        Assert.IsTrue(diagnostics.NativeCompletionMilliseconds is >= 0 and < 3_000);
        Assert.IsTrue(diagnostics.ProcessExitMilliseconds > 3_000);
        Assert.IsTrue(diagnostics.ProcessExitMilliseconds - diagnostics.NativeCompletionMilliseconds >= 3_000,
            "The delayed native exit must be visible separately from response validation and request cleanup.");
        Assert.IsTrue(diagnostics.PipesDrainedMilliseconds >= diagnostics.NativeCompletionMilliseconds);
        Assert.IsTrue(diagnostics.ProcessCleanupMilliseconds >= 0);
        Assert.IsTrue(diagnostics.ResponseValidationMilliseconds >= 0);
        Assert.IsTrue(diagnostics.RequestCleanupMilliseconds >= 0);
        Assert.AreEqual("none", diagnostics.CancellationSource);
        Assert.IsTrue(messages.Any(message => message.Contains("processExitedMs=", StringComparison.Ordinal)
            && message.Contains("responseValidationMs=", StringComparison.Ordinal)));
        Assert.AreEqual(0, Directory.GetDirectories(fixture.RequestRoot).Length);
    }

    [TestMethod]
    public async Task LargePiAgentEndReceivesTheSameCompletionGrace()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        string payload = "{\"text\":\"" + new string('x', 20_000) + "\"}";
        await fixture.SetResponseAsync(payload);

        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync("pi", KernelFixture.Target("completion-large"), "input", 3);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual(payload, result.Output);
        Assert.IsTrue(result.Diagnostics!.CompletionGraceMilliseconds > 0);
        Assert.IsTrue(result.Diagnostics.ProcessExitMilliseconds > 3_000);
    }

    [TestMethod]
    [DataRow("codex")]
    [DataRow("pi")]
    public async Task RepeatedCompletionsCannotKeepAHungNativeProcessAlive(string kernel)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target("completion-repeat"), "input", 3);

        Assert.AreEqual(AiErrorCode.Timeout, result.ErrorCode);
        Assert.AreEqual(string.Empty, result.Output);
        Assert.IsTrue(result.Diagnostics!.CompletionGraceMilliseconds > 0);
        Assert.IsTrue(result.Diagnostics.ElapsedMilliseconds - result.Diagnostics.NativeCompletionMilliseconds < 7_000,
            "Duplicate completion events must not renew the five second allowance.");
        Assert.AreEqual("routeDeadline", result.Diagnostics.CancellationSource);
        fixture.AssertChildrenExited();
        Assert.AreEqual(0, Directory.GetDirectories(fixture.RequestRoot).Length);
    }

    [TestMethod]
    [DataRow("codex", "failed-completion-wait")]
    [DataRow("pi", "failed-completion-wait")]
    [DataRow("codex", "empty-completion-wait")]
    [DataRow("pi", "empty-completion-wait")]
    public async Task UnsuccessfulCompletionCannotExtendTheRouteDeadline(string kernel, string scenario)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target(scenario), "input", 2);

        Assert.AreEqual(AiErrorCode.Timeout, result.ErrorCode);
        Assert.IsNull(result.Diagnostics!.NativeCompletionMilliseconds);
        Assert.AreEqual(0L, result.Diagnostics.CompletionGraceMilliseconds);
        Assert.AreEqual("routeDeadline", result.Diagnostics.CancellationSource);
        Assert.AreEqual(0, Directory.GetDirectories(fixture.RequestRoot).Length);
    }

    [TestMethod]
    [DataRow("codex")]
    [DataRow("pi")]
    public async Task CallerCancellationStillTerminatesNativeCompletionGrace(string kernel)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        using var cancellation = new CancellationTokenSource();
        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target("completion-hang"), "input", 3,
            message =>
            {
                if (message.Contains("event=completed,", StringComparison.Ordinal))
                {
                    cancellation.CancelAfter(TimeSpan.FromMilliseconds(3_200));
                }
            }, cancellation.Token);

        Assert.AreEqual(AiErrorCode.Cancelled, result.ErrorCode);
        Assert.IsFalse(result.CanFailover);
        Assert.AreEqual(string.Empty, result.Output);
        Assert.IsTrue(result.Diagnostics!.CompletionGraceMilliseconds > 0);
        Assert.IsTrue(result.Diagnostics.ElapsedMilliseconds > 3_000,
            "Cancellation must interrupt the extra allowance after the original route deadline.");
        Assert.AreEqual("upstream", result.Diagnostics.CancellationSource);
        fixture.AssertChildrenExited();
        Assert.AreEqual(0, Directory.GetDirectories(fixture.RequestRoot).Length);
    }

    [TestMethod]
    public void EarlyCompletionKeepsTheExistingRouteBudget()
    {
        var elapsed = Stopwatch.StartNew();
        using var deadline = new RouteExecutionDeadline(TimeSpan.FromSeconds(30), elapsed);
        deadline.ObserveSuccessfulCompletion();
        Assert.IsNotNull(deadline.CompletionElapsedMilliseconds);
        Assert.AreEqual(0L, deadline.ExtensionMilliseconds);
        Assert.IsFalse(deadline.IsCancellationRequested);
    }

    [TestMethod]
    public async Task LateCompletionCannotReviveAnExpiredDeadline()
    {
        var elapsed = Stopwatch.StartNew();
        using var deadline = new RouteExecutionDeadline(TimeSpan.FromMilliseconds(20), elapsed);
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, deadline.Token);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
        }

        deadline.ObserveSuccessfulCompletion();
        Assert.AreEqual(0L, deadline.ExtensionMilliseconds);
        Assert.IsTrue(deadline.IsCancellationRequested);
    }

    [TestMethod]
    [DataRow("codex")]
    [DataRow("pi")]
    public async Task CallerCancellationDuringCleanupStillDiscardsACompletedResponse(string kernel)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        using var cancellation = new CancellationTokenSource();
        var dispatcher = new RouteDispatcher(fixture.Manager, fixture.RequestRoot, async (root, path, _) =>
        {
            cancellation.Cancel();
            await RouteDispatcher.DeleteRequestDirectoryAsync(root, path);
        });

        KernelExecutionResult result = await dispatcher.ExecuteAsync(kernel, KernelFixture.Target(), "input", 10, cancellation.Token);

        Assert.AreEqual(AiErrorCode.Cancelled, result.ErrorCode);
        Assert.AreEqual(string.Empty, result.Output);
        Assert.AreEqual("upstream", result.Diagnostics?.CancellationSource);
        Assert.IsFalse(result.CanFailover);
        Assert.AreEqual(0, Directory.GetDirectories(fixture.RequestRoot).Length);
    }

    [TestMethod]
    public async Task UntrackedNativeDelegationIsRejectedWithoutReturningPayload()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        var diagnostics = new ConcurrentQueue<string>();
        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync("codex", KernelFixture.Target("collab"),
            "synthetic input", 10, diagnostics.Enqueue);

        Assert.AreEqual(AiErrorCode.PolicyViolation, result.ErrorCode);
        Assert.IsFalse(result.CanFailover);
        Assert.AreEqual(string.Empty, result.Output);
        Assert.IsTrue(diagnostics.Any(message => message.Contains("toolType=collab_tool_call", StringComparison.Ordinal)));
        Assert.IsFalse(string.Join('\n', diagnostics).Contains("synthetic-private-content", StringComparison.Ordinal));
        Assert.AreEqual(0, Directory.GetDirectories(fixture.RequestRoot).Length);
    }

    [TestMethod]
    public async Task RequestCleanupRecoversAfterAnExclusiveFileHandleIsReleased()
    {
        using var fixture = new KernelFixture();
        string request = Path.Combine(fixture.RequestRoot, $"request-{Guid.NewGuid():N}");
        Directory.CreateDirectory(request);
        using var lockedFile = new FileStream(Path.Combine(request, "cleanup-lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

        // The helper's first deletion attempt runs before its first async delay,
        // while this real handle denies deletion. Release it without a timed sleep.
        Task cleanup = RouteDispatcher.DeleteRequestDirectoryAsync(fixture.RequestRoot, request);
        Assert.IsFalse(cleanup.IsCompleted, "An exclusive handle must force cleanup to await its bounded retry.");
        lockedFile.Dispose();
        await cleanup.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsFalse(Directory.Exists(request), "Cleanup must remove the request after the transient lock is released.");
    }

    [TestMethod]
    [DataRow("codex")]
    [DataRow("pi")]
    public async Task CleanupFailureIsNotOverwrittenByRouteTimeout(string kernel)
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        FileStream? lockedFile = null;
        var cleanupDiagnostics = new ConcurrentQueue<string>();
        try
        {
            KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync(kernel, KernelFixture.Target("timeout"), "input", 3, message =>
            {
                if (message.StartsWith("AI route cleanup failed:", StringComparison.Ordinal))
                {
                    cleanupDiagnostics.Enqueue(message);
                }

                if (message.StartsWith("AI route configured:", StringComparison.Ordinal))
                {
                    string request = Directory.GetDirectories(fixture.RequestRoot).Single();
                    lockedFile = new FileStream(Path.Combine(request, "cleanup-lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
                }
            }, CancellationToken.None);

            Assert.IsNotNull(lockedFile, "The fixture must prevent request-directory deletion.");
            Assert.AreEqual(AiErrorCode.ExecutionFailed, result.ErrorCode);
            Assert.IsFalse(result.CanFailover);
            Assert.AreEqual("CleanupFailed", result.Diagnostics?.Reason);
            StringAssert.Matches(cleanupDiagnostics.Single(), new System.Text.RegularExpressions.Regex(
                "^AI route cleanup failed: type=[A-Za-z0-9]+, hresult=0x[0-9A-F]{8}$",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant));
        }
        finally
        {
            lockedFile?.Dispose();
        }
    }

    [TestMethod]
    public async Task CancellationWhileWaitingForInstallationLeaseRemainsCancellation()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        string locks = Path.Combine(fixture.Manager.KernelRoot, ".locks");
        Directory.CreateDirectory(locks);
        await using var installation = new FileStream(Path.Combine(locks, "codex.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        KernelExecutionResult result = await fixture.Dispatcher.ExecuteAsync("codex", KernelFixture.Target(), "input", 10, cancellation.Token);
        Assert.AreEqual(AiErrorCode.Cancelled, result.ErrorCode);
        Assert.IsFalse(result.CanFailover);
        Assert.IsFalse(Directory.Exists(fixture.RequestRoot));
    }

    [TestMethod]
    public async Task MissingKernelAndInvalidRequestsNeverFailOver()
    {
        using KernelFixture fixture = await KernelFixture.CreateAsync();
        File.Delete(Path.Combine(fixture.Root, "kernels", "pi", "pi.exe"));
        KernelExecutionResult missing = await fixture.Dispatcher.ExecuteAsync("pi", KernelFixture.Target(), "input", 10);
        Assert.AreEqual(AiErrorCode.KernelNotInstalled, missing.ErrorCode);
        Assert.IsFalse(missing.CanFailover);

        KernelExecutionResult deadline = await fixture.Dispatcher.ExecuteAsync("codex", KernelFixture.Target(), "input", 0);
        Assert.AreEqual(AiErrorCode.InvalidPayload, deadline.ErrorCode);
        Assert.IsFalse(deadline.CanFailover);

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        KernelExecutionResult cancellation = await fixture.Dispatcher.ExecuteAsync("codex", KernelFixture.Target(), "input", 10, cancelled.Token);
        Assert.AreEqual(AiErrorCode.Cancelled, cancellation.ErrorCode);
        Assert.IsFalse(cancellation.CanFailover);
        Assert.IsFalse(Directory.Exists(fixture.RequestRoot));
    }
}
