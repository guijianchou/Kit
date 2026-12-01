namespace Kit.AiHub.UnitTests.Fixtures;

using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kit.AiHub.Engine;
using Kit.AiHub.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

internal sealed class KernelFixture : IDisposable
{
    private static readonly SemaphoreSlim TemplateGate = new(1, 1);
    private static string? _cachedTemplateExecutable;

    internal string Root { get; } = Path.Combine(Path.GetTempPath(), "KitAiHubTests", Guid.NewGuid().ToString("N"));
    internal string Executable => Path.Combine(Root, "synthetic.exe");
    internal string RequestRoot => Path.Combine(Root, "requests");
    internal KernelManagerService Manager => new(Path.Combine(Root, "kernels"));
    internal RouteDispatcher Dispatcher => new(Manager, RequestRoot);

    internal Task SetResponseAsync(string jsonTemplate) => File.WriteAllTextAsync(Path.Combine(Root, "response.json"), jsonTemplate);

    private static async Task EnsureCompiledAsync(KernelFixture fixture)
    {
        await TemplateGate.WaitAsync();
        try
        {
            if (_cachedTemplateExecutable is null || !File.Exists(_cachedTemplateExecutable))
            {
                string templateRoot = Path.Combine(Path.GetTempPath(), "KitAiHubTests", $".template-{Environment.ProcessId}");
                Directory.CreateDirectory(templateRoot);
                string source = Path.Combine(templateRoot, "synthetic.cs");
                string executable = Path.Combine(templateRoot, "synthetic.exe");
                await File.WriteAllTextAsync(source, SyntheticSource, new UTF8Encoding(false));
                string compiler = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Microsoft.NET", "Framework64", "v4.0.30319", "csc.exe");
                Assert.IsTrue(File.Exists(compiler), "The Windows .NET Framework C# compiler is required for synthetic process fixtures.");
                var start = new ProcessStartInfo { FileName = compiler, WorkingDirectory = templateRoot };
                foreach (string argument in new[] { "/nologo", "/target:exe", "/reference:System.Web.Extensions.dll", "/out:" + executable, source })
                {
                    start.ArgumentList.Add(argument);
                }

                KernelProcessResult compilation = await KernelProcessRunner.RunAsync(start, null, TimeSpan.FromSeconds(20), CancellationToken.None, 64 * 1024, 64 * 1024);
                Assert.AreEqual(KernelProcessFailure.None, compilation.Failure, "Synthetic fixture compiler did not complete.");
                Assert.AreEqual(0, compilation.ExitCode, "Synthetic fixture source did not compile: " + compilation.StandardOutput);

                var warmup = new ProcessStartInfo { FileName = executable, WorkingDirectory = templateRoot };
                warmup.ArgumentList.Add("--version");
                await KernelProcessRunner.RunAsync(warmup, null, TimeSpan.FromSeconds(20), CancellationToken.None, 4096, 4096);
                _cachedTemplateExecutable = executable;
            }

            File.Copy(_cachedTemplateExecutable, fixture.Executable, overwrite: true);
        }
        finally
        {
            TemplateGate.Release();
        }
    }

    internal static async Task<KernelFixture> CreateAsync()
    {
        var fixture = new KernelFixture();
        Directory.CreateDirectory(fixture.Root);
        await EnsureCompiledAsync(fixture);
        foreach (string kernel in new[] { "codex", "pi" })
        {
            string directory = Path.Combine(fixture.Root, "kernels", kernel);
            Directory.CreateDirectory(directory);
            File.Copy(fixture.Executable, Path.Combine(directory, kernel + ".exe"));
            if (kernel == "pi")
            {
                Directory.CreateDirectory(Path.Combine(directory, "theme"));
                await File.WriteAllTextAsync(Path.Combine(directory, "package.json"), "{}");
                await File.WriteAllTextAsync(Path.Combine(directory, "theme", "dark.json"), "{}");
                await File.WriteAllTextAsync(Path.Combine(directory, "theme", "light.json"), "{}");
            }
        }

        return fixture;
    }

    internal ProcessStartInfo Process(string scenario)
    {
        var start = new ProcessStartInfo { FileName = Executable, WorkingDirectory = Root };
        start.ArgumentList.Add("--fixture");
        start.ArgumentList.Add(scenario);
        start.ArgumentList.Add(Root);
        return start;
    }

    internal static AiTargetSettings Target(string scenario = "success", string mode = "responses") => new()
    {
        Name = "Synthetic",
        IsActive = true,
        BaseUrl = "https://synthetic.invalid",
        ApiKey = "synthetic-fixture-secret",
        Mode = mode,
        Model = "fixture-" + scenario,
        Effort = "max",
    };

    internal async Task WaitForFileAsync(string name)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!File.Exists(Path.Combine(Root, name)))
        {
            await Task.Delay(20, timeout.Token);
        }
    }

    internal void AssertChildrenExited()
    {
        using JsonDocument document = ReadChildrenSnapshot(Path.Combine(Root, "children.json"));
        foreach (JsonElement value in document.RootElement.EnumerateArray())
        {
            try
            {
                using var process = System.Diagnostics.Process.GetProcessById(value.GetInt32());
                Assert.IsTrue(process.HasExited, "A synthetic descendant survived process cancellation.");
            }
            catch (ArgumentException)
            {
                // Windows already reaped the terminated synthetic process.
            }
        }
    }

    private static JsonDocument ReadChildrenSnapshot(string path)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                // The child manifest is atomically published after its writer closes.
                // Allow scanner handles and retry sharing locks without relaxing JSON
                // validation or the assertion that every descendant has already exited.
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                return JsonDocument.Parse(stream);
            }
            catch (IOException exception) when (attempt < 10 && unchecked((uint)exception.HResult) is 0x80070020u or 0x80070021u)
            {
                Thread.Sleep(50);
            }
        }
    }

    public void Dispose()
    {
        string root = Path.GetFullPath(Root);
        string boundary = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "KitAiHubTests")) + Path.DirectorySeparatorChar;
        if (!root.StartsWith(boundary, StringComparison.OrdinalIgnoreCase) || !Guid.TryParseExact(Path.GetFileName(root), "N", out _))
        {
            throw new InvalidOperationException("Fixture cleanup escaped its generated directory.");
        }

        if (Directory.Exists(root))
        {
            string childrenPath = Path.Combine(root, "children.json");
            if (File.Exists(childrenPath))
            {
                using JsonDocument children = ReadChildrenSnapshot(childrenPath);
                foreach (JsonElement value in children.RootElement.EnumerateArray())
                {
                    try
                    {
                        using var process = System.Diagnostics.Process.GetProcessById(value.GetInt32());
                        if (!process.HasExited && process.MainModule?.FileName is { } executable &&
                            Path.GetFullPath(executable).StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        {
                            process.Kill(entireProcessTree: true);
                            process.WaitForExit(5000);
                        }
                    }
                    catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
                    {
                        // Cleanup only targets synthetic processes whose executable is inside this fixture.
                    }
                }
            }

            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    if (!Directory.Exists(root))
                    {
                        break;
                    }

                    foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            File.SetAttributes(file, FileAttributes.Normal);
                        }
                        catch
                        {
                        }
                    }

                    Directory.Delete(root, recursive: true);
                    break;
                }
                catch (Exception) when (attempt < 4)
                {
                    Thread.Sleep(150 * (attempt + 1));
                }
            }
        }
    }

    private const string SyntheticSource = """
        using System;
        using System.Collections.Generic;
        using System.Diagnostics;
        using System.IO;
        using System.Linq;
        using System.Text;
        using System.Text.RegularExpressions;
        using System.Threading;
        using System.Web.Script.Serialization;

        internal static class SyntheticKernel
        {
            private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 16000000 };
            private static string Arg(string[] args, string key)
            {
                int index = Array.IndexOf(args, key);
                return index >= 0 && index + 1 < args.Length ? args[index + 1] : string.Empty;
            }

            private static void Emit(object value)
            {
                Console.WriteLine(Json.Serialize(value));
                Console.Out.Flush();
            }

            private static void SpawnChild(string directory)
            {
                var start = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,
                    "--fixture sleep \"" + directory + "\"") { UseShellExecute = false, CreateNoWindow = true };
                var child = Process.Start(start);
                File.WriteAllText(Path.Combine(directory, "children.tmp"), Json.Serialize(new[] { Process.GetCurrentProcess().Id, child.Id }));
                File.Move(Path.Combine(directory, "children.tmp"), Path.Combine(directory, "children.json"));
            }

            private static void TrackConcurrentProcess(string directory)
            {
                using (var activity = new Mutex(false, "Local\\KitAiHubFixture-" + Path.GetFileName(directory) + "-activity"))
                {
                    activity.WaitOne();
                    try
                    {
                        File.WriteAllText(Path.Combine(directory, "active-" + Process.GetCurrentProcess().Id + ".txt"), Process.GetCurrentProcess().Id.ToString());
                        int active = 0;
                        foreach (string path in Directory.GetFiles(directory, "active-*.txt"))
                        {
                            try
                            {
                                using (var process = Process.GetProcessById(int.Parse(File.ReadAllText(path))))
                                {
                                    if (!process.HasExited) active++;
                                }
                            }
                            catch (ArgumentException) { }
                        }
                        string maximumPath = Path.Combine(directory, "maximum-active.txt");
                        int maximum = File.Exists(maximumPath) ? int.Parse(File.ReadAllText(maximumPath)) : 0;
                        File.WriteAllText(maximumPath, Math.Max(active, maximum).ToString());
                        if (active >= 2) File.WriteAllText(Path.Combine(directory, "two-active.ready"), string.Empty);
                    }
                    finally { activity.ReleaseMutex(); }
                }
            }

            private static bool WaitForTestRelease(string directory, string input)
            {
                string marker = Regex.Match(input, @"\bkit-gate-[a-z0-9]+\b").Value;
                if (marker.Length == 0) return false;
                using (var release = new EventWaitHandle(false, EventResetMode.ManualReset,
                    "Local\\KitAiHubFixture-" + Path.GetFileName(directory) + "-" + marker))
                {
                    string ready = Path.Combine(directory, marker + ".ready");
                    string temporary = ready + "." + Process.GetCurrentProcess().Id + ".tmp";
                    File.WriteAllText(temporary, Process.GetCurrentProcess().Id.ToString());
                    try { File.Move(temporary, ready); }
                    catch (IOException) { if (!File.Exists(ready)) throw; File.Delete(temporary); }
                    return release.WaitOne(TimeSpan.FromSeconds(30));
                }
            }

            private static int Main(string[] args)
            {
                Console.OutputEncoding = new UTF8Encoding(false);
                if (args.Length > 0 && args[0] == "--fixture")
                {
                    string scenario = args[1];
                    string root = args[2];
                    if (scenario == "flood-output" || scenario == "flood-error")
                    {
                        TextWriter writer = scenario == "flood-output" ? Console.Out : Console.Error;
                        for (int index = 0; index < 4096; index++) writer.Write(new string('x', 4096));
                        writer.Flush();
                        return 0;
                    }
                    if (scenario == "drain")
                    {
                        Console.Out.Write(new string('o', 131072));
                        Console.Error.Write(new string('e', 131072));
                        return 0;
                    }
                    if (scenario == "nonzero") { Console.Error.Write("synthetic rejection"); return 7; }
                    if (scenario == "spawn" || scenario == "block-stdin" || scenario == "detach") SpawnChild(root);
                    if (scenario == "detach") return 0;
                    Thread.Sleep(Timeout.Infinite);
                    return 0;
                }
                if (args.Contains("--version")) { Console.WriteLine("codex-cli 1.2.3"); return 0; }
                if (args.Contains("--bundled"))
                {
                    string nativeConfig = File.ReadAllText(Path.Combine(Environment.GetEnvironmentVariable("CODEX_HOME"), "config.toml"));
                    if (nativeConfig.Contains("wire_api = \"fixture-unsupported\""))
                    {
                        Console.Error.WriteLine("Error loading config: unknown variant fixture-unsupported synthetic-fixture-secret https://synthetic.invalid/private");
                        return 9;
                    }
                    if (nativeConfig.Contains("wire_api = \"fixture-malformed-catalog\""))
                    {
                        Console.WriteLine("not a catalog");
                        return 0;
                    }
                    if (nativeConfig.Contains("model = \"fixture-catalog-denied\""))
                    {
                        Console.Error.WriteLine("permission denied synthetic-fixture-secret");
                        return 5;
                    }
                    Emit(new { models = new[] { new { slug = "fixture-success", use_responses_lite = true, retained = "capability" } } });
                    return 0;
                }

                bool codex = args.Length > 0 && args[0] == "exec";
                string home = Environment.GetEnvironmentVariable(codex ? "CODEX_HOME" : "PI_CODING_AGENT_DIR");
                string config = File.ReadAllText(Path.Combine(home, codex ? "config.toml" : "models.json"));
                string model = codex
                    ? Json.Deserialize<string>(Regex.Match(config, "(?m)^model = (\"(?:\\\\.|[^\"\\\\])*\")$").Groups[1].Value)
                    : Arg(args, "--model");
                string captureRoot = Directory.GetParent(Environment.CurrentDirectory).FullName;
                string input = codex ? Console.In.ReadToEnd() : File.ReadAllText(args.Last().Substring(1));
                string capture = Json.Serialize(new
                {
                    ProcessId = Process.GetCurrentProcess().Id,
                    StartedAtUtcTicks = DateTime.UtcNow.Ticks,
                    Args = args,
                    Config = config,
                    Model = model,
                    Input = input,
                    Home = home,
                    SessionHome = Environment.GetEnvironmentVariable("PI_CODING_AGENT_SESSION_DIR"),
                    InheritedKeysAbsent = Environment.GetEnvironmentVariable("OPENAI_API_KEY") == null && Environment.GetEnvironmentVariable("CODEX_API_KEY") == null,
                    KeyMatches = Environment.GetEnvironmentVariable("KIT_AI_API_KEY") == "synthetic-fixture-secret",
                    SecretInArguments = args.Any(value => value.Contains("synthetic-fixture-secret")),
                    SecretInConfig = config.Contains("synthetic-fixture-secret"),
                    Catalog = codex ? File.ReadAllText(Path.Combine(home, "models.json")) : string.Empty
                });
                File.WriteAllText(Path.Combine(captureRoot, "capture-" + Process.GetCurrentProcess().Id + ".json"), capture);
                try { File.WriteAllText(Path.Combine(captureRoot, "capture.json"), capture); }
                catch (IOException) { }

                if (!codex && config.Contains("\"api\":\"fixture-unsupported\""))
                {
                    Console.Error.WriteLine("unknown API fixture-unsupported synthetic-fixture-secret https://synthetic.invalid/private");
                    return 9;
                }

                if (model == "fixture-native-usage")
                {
                    if (codex)
                    {
                        for (int attempt = 1; attempt <= 2; attempt++)
                        {
                            string retry = "Reconnecting... " + attempt + "/3 HTTP 503 synthetic-fixture-secret https://synthetic.invalid/private";
                            Emit(new { type = "error", message = retry });
                            Console.Error.WriteLine(retry);
                        }
                    }
                    else
                    {
                        Emit(new { type = "auto_retry_start", attempt = 1, maxAttempts = 3, errorMessage = "HTTP 503 synthetic-fixture-secret" });
                        Emit(new { type = "auto_retry_end", success = true, attempt = 1 });
                    }
                }

                if (model == "fixture-account-unavailable" || model == "fixture-model-not-found" || model == "fixture-rate-limit" || model == "fixture-quota")
                {
                    string rejection = model == "fixture-account-unavailable" ? "HTTP 404 Model secret-model is not supported by any configured account in this group" :
                        model == "fixture-model-not-found" ? "HTTP 404 model_not_found secret-model" :
                        model == "fixture-quota" ? "HTTP 429 insufficient_quota secret-account" : "HTTP 429 rate limit secret-account";
                    if (codex) Emit(new { type = "turn.failed", error = new { message = rejection } });
                    else Emit(new { type = "message_end", message = new { role = "assistant", stopReason = "error", errorMessage = rejection } });
                    return 0;
                }

                if (model == "fixture-handshake" || model == "fixture-tracked-success")
                {
                    string fixtureRoot = Directory.GetParent(captureRoot).FullName;
                    TrackConcurrentProcess(fixtureRoot);
                    if (model == "fixture-handshake" && !WaitForTestRelease(fixtureRoot, input)) return 9;
                }

                if (model == "fixture-timeout-child")
                {
                    SpawnChild(Directory.GetParent(captureRoot).FullName);
                    Thread.Sleep(Timeout.Infinite);
                    return 0;
                }
                if (model == "fixture-completion-repeat" || model == "fixture-completion-hang")
                {
                    SpawnChild(Directory.GetParent(captureRoot).FullName);
                }
                if (model == "fixture-failed-completion-wait")
                {
                    if (codex) Emit(new { type = "turn.failed", error = new { message = "HTTP 503 synthetic failure" } });
                    else
                    {
                        var failed = new { role = "assistant", stopReason = "error", errorMessage = "HTTP 503 synthetic failure" };
                        Emit(new { type = "message_end", message = failed });
                        Emit(new { type = "agent_end", messages = new[] { failed } });
                    }
                    Thread.Sleep(Timeout.Infinite);
                    return 0;
                }
                if (model == "fixture-empty-completion-wait")
                {
                    if (codex) Emit(new { type = "turn.completed" });
                    else Emit(new { type = "agent_end", messages = new object[0] });
                    Thread.Sleep(Timeout.Infinite);
                    return 0;
                }
                if (model == "fixture-timeout" || (model == "fixture-mixed-timeout" && input.Contains("item-000016")))
                {
                    Thread.Sleep(Timeout.Infinite);
                    return 0;
                }
                if (model == "fixture-nonzero-transport")
                {
                    Console.Error.WriteLine("HTTP 503 https://synthetic.invalid/private synthetic-fixture-secret synthetic input");
                    return 7;
                }
                if (model == "fixture-recovered" || model == "fixture-error-then-wait" || model == "fixture-many-errors")
                {
                    int errors = model == "fixture-many-errors" ? 256 : 1;
                    for (int index = 0; index < errors; index++)
                    {
                        Emit(new { type = "error", message = "stream disconnected before response.completed https://synthetic.invalid/private synthetic-fixture-secret synthetic input" });
                    }
                    Console.Error.WriteLine("Reconnecting: stream disconnected https://synthetic.invalid/private synthetic-fixture-secret synthetic input");
                    if (model == "fixture-error-then-wait") { Thread.Sleep(Timeout.Infinite); return 0; }
                }
                string detail = model == "fixture-auth" ? "HTTP 401 synthetic-fixture-secret" :
                    model == "fixture-forbidden" ? "HTTP 403 synthetic-fixture-secret" :
                    model == "fixture-transport-timeout" ? "HTTP 504 synthetic-fixture-secret" :
                    model == "fixture-transport" ? "HTTP 503 synthetic-fixture-secret" : "synthetic configuration rejection synthetic-fixture-secret";
                if (model == "fixture-auth" || model == "fixture-forbidden" || model == "fixture-transport-timeout" || model == "fixture-transport" || model == "fixture-error")
                {
                    if (codex) Emit(new { type = "turn.failed", error = new { message = detail } });
                    else Emit(new { type = "message_end", message = new { role = "assistant", stopReason = "error", errorMessage = detail } });
                    return 0;
                }

                if (model.StartsWith("fixture-pi-native-"))
                {
                    if (model == "fixture-pi-native-tool-recovered") Emit(new { type = "tool_execution_start" });
                    var failedMessage = new { role = "assistant", stopReason = "error", errorMessage =
                        model == "fixture-pi-native-auth-recovered" ? "HTTP 401 synthetic-fixture-secret" : "HTTP 503 synthetic-fixture-secret" };
                    Emit(new { type = "message_end", message = failedMessage });
                    Emit(new { type = "agent_end", messages = new[] { failedMessage } });
                    Emit(new { type = "auto_retry_start", attempt = 1, maxAttempts = 3, delayMs = 2000, errorMessage = failedMessage.errorMessage });
                    if (model == "fixture-pi-native-exhausted")
                    {
                        Emit(new { type = "auto_retry_end", success = false, attempt = 3, finalError = failedMessage.errorMessage });
                        return 0;
                    }
                    Emit(new { type = "auto_retry_end", success = true, attempt = 1 });
                    if (model == "fixture-pi-native-incomplete") return 0;
                }
                if (model == "fixture-activity-wait")
                {
                    Emit(new { type = codex ? "turn.started" : "agent_start" });
                    for (int index = 0; index < 300; index++)
                    {
                        if (codex) Emit(new { type = "item.updated", item = new { type = "reasoning", text = "synthetic-private-content" } });
                        else Emit(new { type = "message_update", assistantMessageEvent = new { type = "thinking_delta", delta = "synthetic-private-content" } });
                    }
                    if (codex) Emit(new { type = "item.started", item = new { type = "agent_message", text = "synthetic-private-content" } });
                    else Emit(new { type = "message_update", assistantMessageEvent = new { type = "text_delta", delta = "synthetic-private-content" } });
                    if (!WaitForTestRelease(Directory.GetParent(captureRoot).FullName, input)) return 9;
                }

                string payload = model == "fixture-nonempty" ? "{\"issues\":[{}]}" :
                    model == "fixture-missing" ? "{}" : model == "fixture-wrongtype" ? "{\"issues\":null}" :
                    model == "fixture-duplicate" ? "{\"issues\":[],\"issues\":[]}" :
                    model == "fixture-invalid-json" ? "not JSON" : "{\"issues\":[]}";
                string responsePath = Path.Combine(Directory.GetParent(captureRoot).FullName, "response.json");
                if (File.Exists(responsePath))
                {
                    string itemId = Regex.Match(input, "\\\"itemId\\\"\\s*:\\s*\\\"([^\\\"]+)\\\"").Groups[1].Value;
                    payload = File.ReadAllText(responsePath).Replace("{{itemId}}", itemId);
                }
                if (model == "fixture-mixed-batches" && input.Contains("item-000016"))
                {
                    payload = payload.Contains("item-000016")
                        ? payload.Replace("item-000016", "item-invalid-reference")
                        : "{\"issues\":[{\"itemId\":\"item-invalid-reference\"}]}";
                }
                if (codex)
                {
                    if (model == "fixture-tool") Emit(new { type = "item.completed", item = new { type = "command_execution" } });
                    if (model == "fixture-collab") Emit(new { type = "item.completed", item = new { type = "collab_tool_call",
                        tool = "spawn_agent", sender_thread_id = "synthetic-parent", receiver_thread_ids = new[] { "synthetic-child" },
                        prompt = "synthetic-private-content" } });
                    Emit(new { type = "item.completed", item = new { type = "agent_message", text = payload } });
                    File.WriteAllText(Arg(args, "--output-last-message"), model == "fixture-large-file" ? new string('x', 9000000) : payload);
                    if (model != "fixture-incomplete") Emit(new { type = "turn.completed", model = "fixture-actual",
                        usage = model == "fixture-native-usage" ? new { input_tokens = 1000, output_tokens = 100, cached_input_tokens = 250 } : null });
                }
                else
                {
                    var completedMessage = new
                    {
                        role = "assistant", model = "fixture-actual",
                        stopReason = model == "fixture-incomplete" ? "length" : model == "fixture-tool" ? "toolUse" : "stop",
                        content = new[] { new { type = "text", text = payload } },
                        usage = model == "fixture-native-usage" ? new { input = 750, output = 100, cacheRead = 250, cacheWrite = 50 } : null
                    };
                    if (model != "fixture-completion-large") Emit(new { type = "message_end", message = completedMessage });
                    Emit(new { type = "agent_end", messages = model == "fixture-native-usage" || model == "fixture-completion-large"
                        ? new object[] { completedMessage } : new object[0] });
                }
                if (model == "fixture-completion-delay" || model == "fixture-completion-large") Thread.Sleep(3500);
                if (model == "fixture-completion-hang") Thread.Sleep(Timeout.Infinite);
                if (model == "fixture-completion-repeat")
                {
                    while (true)
                    {
                        Thread.Sleep(200);
                        if (codex) Emit(new { type = "turn.completed" });
                        else Emit(new { type = "agent_end", messages = new object[0] });
                    }
                }
                return 0;
            }
        }
        """;
}
