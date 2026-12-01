// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Kit.Interop;
using Kit.Settings.UI.Library.Utilities;
using ManagedCommon;

namespace Kit.Settings.UI.Helpers
{
    /// <summary>
    /// Records crashes and bounded exception observations in %LOCALAPPDATA%\Kit\crash.log.
    /// tools\diagnostics\Get-KitDiagnostics.ps1 summarizes the file while Settings is running.
    /// </summary>
    /// <remarks>
    /// First-chance observations are grouped by type/HResult. Only the first observation
    /// captures up to three non-framework method frames; later throws only increment a
    /// counter. Different sites with the same type/HResult share that first sample.
    /// A background timer writes cumulative snapshots, so exceptions never append files
    /// on the throwing thread. Session identity prevents double-counting snapshots.
    /// No exception messages, source filenames, argument values or private paths are recorded.
    /// </remarks>
    internal static class CrashLog
    {
        private const long MaxFileBytes = 1024 * 1024;
        private const int MaxDistinctFirstChance = 200;
        private const int MaxSampleFrames = 3;
        private const int MaxFramesInspected = 32;

        private static readonly object FileLock = new();
        private static readonly object CountsLock = new();
        private static readonly object SnapshotLock = new();
        private static readonly Dictionary<string, FirstChanceObservation> FirstChanceCounts = new();
        private static readonly string FilePath = Path.Combine(Constants.AppDataPath(), "crash.log");
        private static string _sessionId = Guid.NewGuid().ToString("N");
        private static Timer _snapshotTimer;
        private static long _snapshotSequence;
        private static long _unsampledCount;
        private static long _lastWrittenUnsampled;
        private static bool _sessionEnded;

        [ThreadStatic]
        private static bool _inHandler;

        private sealed class FirstChanceObservation
        {
            internal string TypeName { get; init; }

            internal int HResult { get; init; }

            internal long Count { get; set; }

            internal long LastWrittenCount { get; set; }

            internal string[] Frames { get; set; }
        }

        public static void StartSession(string processName)
        {
            lock (SnapshotLock)
            {
                _snapshotTimer?.Dispose();
                lock (CountsLock)
                {
                    FirstChanceCounts.Clear();
                    _sessionId = Guid.NewGuid().ToString("N");
                    _snapshotSequence = 0;
                    _unsampledCount = 0;
                    _lastWrittenUnsampled = 0;
                    _sessionEnded = false;
                }

                try
                {
                    lock (FileLock)
                    {
                        var info = new FileInfo(FilePath);
                        if (info.Exists && info.Length > MaxFileBytes)
                        {
                            File.Move(FilePath, Path.ChangeExtension(FilePath, ".1.log"), overwrite: true);
                        }
                    }
                }
                catch (Exception)
                {
                    // Rotation is best effort; appending to an oversized file is still useful.
                }

                Append($"[Session {Now}] {processName} started, pid {Environment.ProcessId}, version {Helper.GetProductVersion()}, session={_sessionId}");
                Append("FirstChance snapshots are cumulative handled-exception observations, not proof of a crash. Unhandled entries report failures.");
                _snapshotTimer = new Timer(_ => FlushFirstChanceSnapshot(), null, TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(1));
            }
        }

        public static void RecordUnhandled(string source, Exception ex)
        {
            if (ex == null)
            {
                return;
            }

            FlushFirstChanceSnapshot();
            var details = new StringBuilder();
            for (int depth = 0; ex != null && depth < 10; depth++, ex = ex.InnerException)
            {
                details.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"{ex.GetType().FullName}: HRESULT=0x{ex.HResult:X8}");

                // Format method names ourselves; Exception.StackTrace can contain private
                // source paths when symbols are available, even without the message.
                foreach (string frame in CaptureMethodFrames(ex, includeFramework: true))
                {
                    details.AppendLine("   at " + frame);
                }
            }

            Append($"[Unhandled {Now}] ({source}) {details}");
            Logger.LogError($"Unhandled exception ({source}): {details}");
        }

        public static void RecordFirstChance(Exception ex)
        {
            if (ex == null || _inHandler || IsRoutine(ex))
            {
                return;
            }

            _inHandler = true;
            try
            {
                string typeName = ex.GetType().FullName ?? "UnknownException";
                string key = $"{typeName}|{ex.HResult}";
                FirstChanceObservation observation;
                lock (CountsLock)
                {
                    if (_sessionEnded)
                    {
                        return;
                    }

                    if (FirstChanceCounts.TryGetValue(key, out observation))
                    {
                        observation.Count++;
                        return;
                    }

                    if (FirstChanceCounts.Count >= MaxDistinctFirstChance)
                    {
                        _unsampledCount++;
                        return;
                    }

                    // Reserve the entry before stack capture, so concurrent throws of
                    // the same signature cannot all walk their stacks.
                    observation = new FirstChanceObservation { TypeName = typeName, HResult = ex.HResult, Count = 1 };
                    FirstChanceCounts.Add(key, observation);
                }

                string[] frames = Array.Empty<string>();
                try
                {
                    frames = CaptureMethodFrames(ex, includeFramework: false);
                }
                finally
                {
                    // Preserve the count even if reflection cannot describe a frame.
                    lock (CountsLock)
                    {
                        observation.Frames = frames;
                    }
                }
            }
            catch (Exception)
            {
                // Diagnostic failures must not replace the original exception.
            }
            finally
            {
                _inHandler = false;
            }
        }

        /// <summary>Exports changed cumulative counters, also used by the background timer.</summary>
        internal static void FlushFirstChanceSnapshot()
        {
            lock (SnapshotLock)
            {
                if (!_sessionEnded)
                {
                    WriteFirstChanceSnapshot();
                }
            }
        }

        public static void EndSession()
        {
            lock (SnapshotLock)
            {
                lock (CountsLock)
                {
                    if (_sessionEnded)
                    {
                        return;
                    }

                    _sessionEnded = true;
                }

                _snapshotTimer?.Dispose();
                _snapshotTimer = null;
                WriteFirstChanceSnapshot();
                Append($"[SessionEnd {Now}] pid {Environment.ProcessId}, session={_sessionId}");
            }
        }

        // Caller holds SnapshotLock. No file I/O happens while holding CountsLock.
        private static void WriteFirstChanceSnapshot()
        {
            bool previousHandler = _inHandler;
            _inHandler = true;
            try
            {
                var pending = new List<(FirstChanceObservation Observation, long Count, string[] Frames)>();
                long unsampled;
                long sequence;
                lock (CountsLock)
                {
                    sequence = ++_snapshotSequence;
                    unsampled = _unsampledCount;
                    foreach (var observation in FirstChanceCounts.Values)
                    {
                        if (observation.Count != observation.LastWrittenCount && observation.Frames != null)
                        {
                            pending.Add((observation, observation.Count, observation.Frames));
                        }
                    }
                }

                var text = new StringBuilder();
                foreach (var item in pending)
                {
                    text.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"[FirstChanceSnapshot {Now}] session={_sessionId} snapshot={sequence} count={item.Count} type={item.Observation.TypeName} hresult=0x{item.Observation.HResult:X8}");
                    foreach (string frame in item.Frames)
                    {
                        text.AppendLine("   at " + frame);
                    }
                }

                if (unsampled != _lastWrittenUnsampled)
                {
                    text.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"[FirstChanceLimit {Now}] session={_sessionId} snapshot={sequence} count={unsampled}");
                }

                if (text.Length > 0 && Append(text.ToString()))
                {
                    lock (CountsLock)
                    {
                        foreach (var item in pending)
                        {
                            item.Observation.LastWrittenCount = item.Count;
                        }

                        _lastWrittenUnsampled = unsampled;
                    }
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                _inHandler = previousHandler;
            }
        }

        private static string[] CaptureMethodFrames(Exception ex, bool includeFramework)
        {
            var frames = new List<string>();
            AddMethodFrames(new StackTrace(ex, false), includeFramework, frames);
            if (!includeFramework && frames.Count == 0)
            {
                // FirstChance runs before stack unwind. Exception.StackTrace can then
                // contain only a framework throw helper; the current stack still has
                // the business caller. This fallback runs only for a new signature.
                AddMethodFrames(new StackTrace(false), includeFramework: false, frames);
            }

            return frames.ToArray();
        }

        private static void AddMethodFrames(StackTrace stack, bool includeFramework, List<string> frames)
        {
            for (int index = 0; index < Math.Min(stack.FrameCount, MaxFramesInspected); index++)
            {
                var method = stack.GetFrame(index)?.GetMethod();
                var type = method?.DeclaringType;
                if (method == null || type == typeof(CrashLog) || type?.DeclaringType == typeof(CrashLog))
                {
                    continue;
                }

                if (!includeFramework && Array.Exists(method.GetParameters(), parameter =>
                    parameter.ParameterType == typeof(System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs)))
                {
                    // The AppDomain observer is instrumentation, not the thrower's caller.
                    continue;
                }

                string assembly = type?.Assembly.GetName().Name ?? string.Empty;
                bool framework = assembly == "mscorlib" || assembly == "netstandard" || assembly == "System" ||
                    assembly.StartsWith("System.", StringComparison.Ordinal) || assembly.StartsWith("Microsoft.Win", StringComparison.Ordinal) ||
                    assembly == "Microsoft.CSharp" || assembly.StartsWith("WinRT.", StringComparison.Ordinal);
                if (!includeFramework && framework)
                {
                    continue;
                }

                // FullName for a constructed generic embeds assembly-qualified argument
                // names. The generic definition retains just the diagnostic method name.
                if (type?.IsGenericType == true)
                {
                    type = type.GetGenericTypeDefinition();
                }

                string name = $"{type?.FullName ?? "unknown"}.{method.Name}";
                if (!frames.Contains(name))
                {
                    frames.Add(name);
                }

                if (!includeFramework && frames.Count >= MaxSampleFrames)
                {
                    break;
                }
            }
        }

        private static bool IsRoutine(Exception ex) =>
            ex is OperationCanceledException ||
            (ex is FileNotFoundException fnf && fnf.FileName != null && fnf.FileName.EndsWith(".resources.dll", StringComparison.OrdinalIgnoreCase));

        private static string Now => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture);

        private static bool Append(string line)
        {
            try
            {
                lock (FileLock)
                {
                    File.AppendAllText(FilePath, line + "\n\n");
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
