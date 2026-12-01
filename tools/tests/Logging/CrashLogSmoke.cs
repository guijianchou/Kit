using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Kit.Settings.UI.Helpers;

// Compile the production CrashLog with only its path/version/logger dependencies
// replaced. No real user profile or Settings process is touched.
namespace Kit.Interop
{
    internal static class Constants
    {
        internal static string Root;

        public static string AppDataPath() => Root;
    }
}

namespace Kit.Settings.UI.Library.Utilities
{
    internal static class Helper
    {
        internal static string GetProductVersion() => "fixture";
    }
}

namespace ManagedCommon
{
    internal static class Logger
    {
        internal static void LogError(string message) { }
    }
}

internal sealed class FixtureException : Exception
{
    internal FixtureException(int hresult) : base("PRIVATE_EXCEPTION_MESSAGE") => HResult = hresult;
}

internal static class CrashLogSmoke
{
    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowBusinessException() => int.Parse("PRIVATE_PARSE_VALUE");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReadBusinessData()
    {
        try
        {
            ThrowBusinessException();
        }
        catch (FormatException)
        {
        }
    }

    private static void Observe(object sender, FirstChanceExceptionEventArgs args)
    {
        if (args.Exception is FormatException)
        {
            CrashLog.RecordFirstChance(args.Exception);
        }
    }

    private static string Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static int Main(string[] args)
    {
        try
        {
            Kit.Interop.Constants.Root = Path.GetFullPath(args[0]);
            Directory.CreateDirectory(Kit.Interop.Constants.Root);
            string path = Path.Combine(Kit.Interop.Constants.Root, "crash.log");
            CrashLog.StartSession("Smoke");
            // Disable wall-clock scheduling for deterministic hot-path assertions;
            // re-enable this same production timer below to verify background export.
            var timer = (Timer)typeof(CrashLog).GetField("_snapshotTimer", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            timer.Change(Timeout.Infinite, Timeout.Infinite);
            string initial = Read(path);
            AppDomain.CurrentDomain.FirstChanceException += Observe;
            try
            {
                ReadBusinessData();
                Parallel.For(0, 1000, _ => ReadBusinessData());
            }
            finally
            {
                AppDomain.CurrentDomain.FirstChanceException -= Observe;
            }

            Require(Read(path) == initial, "The first-chance hot path appended to the file.");
            CrashLog.FlushFirstChanceSnapshot();
            string first = Read(path);
            Require(first.Contains("count=1001 type=System.FormatException", StringComparison.Ordinal), "Concurrent observations were lost or duplicated.");
            Require(first.Contains("CrashLogSmoke.ThrowBusinessException", StringComparison.Ordinal), "The first-chance sample lost the business caller behind a framework throw helper.");
            Require(!first.Contains("CrashLogSmoke.Observe", StringComparison.Ordinal), "The diagnostic callback consumed a business-frame slot.");
            Require(!first.Contains("PRIVATE_", StringComparison.Ordinal), "First-chance messages leaked into diagnostics.");
            Require(Regex.Matches(first, @"(?m)^   at ").Count is > 0 and <= 3, "The sampled frame count was not bounded.");
            CrashLog.FlushFirstChanceSnapshot();
            Require(Read(path) == first, "Unchanged counters emitted a duplicate snapshot.");

            AppDomain.CurrentDomain.FirstChanceException += Observe;
            try { ReadBusinessData(); }
            finally { AppDomain.CurrentDomain.FirstChanceException -= Observe; }
            timer.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
            Require(SpinWait.SpinUntil(() => Read(path).Contains("count=1002 type=System.FormatException", StringComparison.Ordinal), TimeSpan.FromSeconds(5)), "The background timer did not export live counters.");

            // A failed append must remain retryable. Repeated snapshots are cumulative,
            // so the report can safely take the latest count after interrupted writes.
            using (var blocked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                CrashLog.RecordFirstChance(new FixtureException(42));
                CrashLog.FlushFirstChanceSnapshot();
            }

            CrashLog.FlushFirstChanceSnapshot();
            Require(Read(path).Contains("count=1 type=FixtureException hresult=0x0000002A", StringComparison.Ordinal), "A failed snapshot append permanently lost counters.");
            for (int i = 100; i < 310; i++)
            {
                CrashLog.RecordFirstChance(new FixtureException(i));
            }

            CrashLog.RecordFirstChance(new OperationCanceledException("PRIVATE_CANCELED"));
            CrashLog.RecordFirstChance(new FileNotFoundException("PRIVATE_RESOURCE", "fixture.resources.dll"));
            CrashLog.EndSession();
            string ended = Read(path);
            Require(ended.Contains("[FirstChanceLimit ", StringComparison.Ordinal) && ended.Contains("count=12", StringComparison.Ordinal), "The distinct-signature budget was not bounded or reported.");
            Require(!ended.Contains("OperationCanceledException", StringComparison.Ordinal) && !ended.Contains("FileNotFoundException", StringComparison.Ordinal), "Routine exceptions were recorded.");
            CrashLog.EndSession();
            Require(Read(path) == ended, "EndSession repeated summaries.");

            CrashLog.StartSession("SmokeSecond");
            timer = (Timer)typeof(CrashLog).GetField("_snapshotTimer", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            timer.Change(Timeout.Infinite, Timeout.Infinite);
            CrashLog.RecordFirstChance(new FixtureException(42));
            CrashLog.FlushFirstChanceSnapshot();
            var sessionIds = Regex.Matches(Read(path), @"\[FirstChanceSnapshot [^\]]+\] session=([a-f0-9]+)")
                .Select(match => match.Groups[1].Value).Distinct().ToArray();
            Require(sessionIds.Length == 2, "A new session reused the old counter identity.");
            try
            {
#line 1 "C:\PRIVATE_SOURCE_PATH\private.cs"
                throw new FixtureException(404);
#line default
            }
            catch (FixtureException ex)
            {
                CrashLog.RecordUnhandled("fixture", ex);
            }

            CrashLog.EndSession();
            Require(!Read(path).Contains("PRIVATE_", StringComparison.Ordinal), "Unhandled diagnostics exposed messages or symbol source paths.");
            Console.WriteLine("PASS CrashLog: concurrent counts, first business frames, no hot-path I/O, background export, retry, bounded signatures, private-data filtering, distinct sessions.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
        finally
        {
            CrashLog.EndSession();
        }
    }
}
