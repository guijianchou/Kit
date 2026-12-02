// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using Kit.AiHub.Storage;
using Kit.Settings.UI.Library.Utilities;
using ManagedCommon;

namespace Kit.Settings.UI.Library
{
    public class SettingsBackupAndRestoreUtils
    {
        private static readonly Lazy<SettingsBackupAndRestoreUtils> InstanceHolder = new(() => new SettingsBackupAndRestoreUtils());
        private (bool Success, string Severity, bool LastBackupExists, DateTime? LastRan) lastBackupSettingsResults;
        private static Lock backupSettingsInternalLock = new Lock();
        private static Lock removeOldBackupsLock = new Lock();

        public DateTime LastBackupStartTime { get; set; }

        private static readonly JsonSerializerOptions _serializerOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
        };

        private SettingsBackupAndRestoreUtils()
        {
            LastBackupStartTime = DateTime.MinValue;
        }

        public static SettingsBackupAndRestoreUtils Instance => InstanceHolder.Value;

        private sealed class JsonMergeHelper
        {
            // mostly from https://stackoverflow.com/questions/58694837/system-text-json-merge-two-objects
            // but with some update to prevent array item duplicates
            public static string Merge(string originalJson, string newContent)
            {
                var outputBuffer = new ArrayBufferWriter<byte>();

                using (JsonDocument jDoc1 = JsonDocument.Parse(originalJson))
                using (JsonDocument jDoc2 = JsonDocument.Parse(newContent))
                using (var jsonWriter = new Utf8JsonWriter(outputBuffer, new JsonWriterOptions { Indented = true }))
                {
                    JsonElement root1 = jDoc1.RootElement;
                    JsonElement root2 = jDoc2.RootElement;

                    if (root1.ValueKind != JsonValueKind.Array && root1.ValueKind != JsonValueKind.Object)
                    {
                        throw new InvalidOperationException($"The original JSON document to merge new content into must be a container type. Instead it is {root1.ValueKind}.");
                    }

                    if (root1.ValueKind != root2.ValueKind)
                    {
                        return originalJson;
                    }

                    if (root1.ValueKind == JsonValueKind.Array)
                    {
                        MergeArrays(jsonWriter, root1, root2, false);
                    }
                    else
                    {
                        MergeObjects(jsonWriter, root1, root2);
                    }
                }

                return Encoding.UTF8.GetString(outputBuffer.WrittenSpan);
            }

            private static void MergeObjects(Utf8JsonWriter jsonWriter, JsonElement root1, JsonElement root2)
            {
                jsonWriter.WriteStartObject();

                // Write all the properties of the first document.
                // If a property exists in both documents, either:
                // * Merge them, if the value kinds match (e.g. both are objects or arrays),
                // * Completely override the value of the first with the one from the second, if the value kind mismatches (e.g. one is object, while the other is an array or string),
                // * Or favor the value of the first (regardless of what it may be), if the second one is null (i.e. don't override the first).
                foreach (JsonProperty property in root1.EnumerateObject())
                {
                    string propertyName = property.Name;

                    JsonValueKind newValueKind;

                    if (root2.TryGetProperty(propertyName, out JsonElement newValue) && (newValueKind = newValue.ValueKind) != JsonValueKind.Null)
                    {
                        jsonWriter.WritePropertyName(propertyName);

                        JsonElement originalValue = property.Value;
                        JsonValueKind originalValueKind = originalValue.ValueKind;

                        if (newValueKind == JsonValueKind.Object && originalValueKind == JsonValueKind.Object)
                        {
                            MergeObjects(jsonWriter, originalValue, newValue); // Recursive call
                        }
                        else if (newValueKind == JsonValueKind.Array && originalValueKind == JsonValueKind.Array)
                        {
                            MergeArrays(jsonWriter, originalValue, newValue, false);
                        }
                        else
                        {
                            newValue.WriteTo(jsonWriter);
                        }
                    }
                    else
                    {
                        property.WriteTo(jsonWriter);
                    }
                }

                // Write all the properties of the second document that are unique to it.
                foreach (JsonProperty property in root2.EnumerateObject())
                {
                    if (!root1.TryGetProperty(property.Name, out _))
                    {
                        property.WriteTo(jsonWriter);
                    }
                }

                jsonWriter.WriteEndObject();
            }

            private static void MergeArrays(Utf8JsonWriter jsonWriter, JsonElement root1, JsonElement root2, bool allowDupes)
            {
                // just does one level!!!
                jsonWriter.WriteStartArray();

                if (allowDupes)
                {
                    // Write all the elements from both JSON arrays
                    foreach (JsonElement element in root1.EnumerateArray())
                    {
                        element.WriteTo(jsonWriter);
                    }

                    foreach (JsonElement element in root2.EnumerateArray())
                    {
                        element.WriteTo(jsonWriter);
                    }
                }
                else
                {
                    var arrayItems = new HashSet<string>();
                    foreach (JsonElement element in root1.EnumerateArray())
                    {
                        element.WriteTo(jsonWriter);
                        arrayItems.Add(element.ToString());
                    }

                    foreach (JsonElement element in root2.EnumerateArray())
                    {
                        if (!arrayItems.Contains(element.ToString()))
                        {
                            element.WriteTo(jsonWriter);
                        }
                    }
                }

                jsonWriter.WriteEndArray();
            }
        }

        private static bool TryCreateDirectory(string path)
        {
            try
            {
                if (!Directory.Exists(path))
                {
                    Directory.CreateDirectory(path);
                    return true;
                }
            }
            catch (Exception ex3)
            {
                Logger.LogError($"There was an error in TryCreateDirectory {path}: {ex3.Message}", ex3);
                return false;
            }

            return true;
        }

        private static bool TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                    return true;
                }
            }
            catch (Exception ex3)
            {
                Logger.LogError($"There was an error in TryDeleteDirectory {path}: {ex3.Message}", ex3);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Method <c>SetRegSettingsBackupAndRestoreItem</c> helper method to write to the registry.
        /// </summary>
        public static void SetRegSettingsBackupAndRestoreItem(string itemName, string itemValue)
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software\\Microsoft", true))
            {
                var kitKey = key.OpenSubKey("Kit", true);
                if (kitKey != null)
                {
                    kitKey.SetValue(itemName, itemValue);
                }
                else
                {
                    var newKitKey = key.CreateSubKey("Kit");
                    newKitKey.SetValue(itemName, itemValue);
                }
            }
        }

        /// <summary>
        /// Method <c>GetRegSettingsBackupAndRestoreRegItem</c> helper method to read from the registry.
        /// </summary>
        public static string GetRegSettingsBackupAndRestoreRegItem(string itemName)
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Kit"))
            {
                if (key != null)
                {
                    var val = key.GetValue(itemName);
                    if (val != null)
                    {
                        return val.ToString();
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Method <c>RestoreSettings</c> returns a folder that has the latest backup in it.
        /// </summary>
        /// <returns>
        /// A tuple that indicates if the backup was done or not, and a message.
        /// The message usually is a localized reference key.
        /// </returns>
        public (bool Success, string Message, string Severity) RestoreSettings(string appBasePath, string settingsBackupAndRestoreDir)
        {
            lock (backupSettingsInternalLock)
            {
                return RestoreSettingsCore(appBasePath, settingsBackupAndRestoreDir);
            }
        }

        private (bool Success, string Message, string Severity) RestoreSettingsCore(string appBasePath, string settingsBackupAndRestoreDir)
        {
            try
            {
                // verify inputs
                if (!Directory.Exists(appBasePath))
                {
                    return (false, $"Invalid appBasePath {appBasePath}", "Error");
                }

                if (string.IsNullOrEmpty(settingsBackupAndRestoreDir))
                {
                    return (false, $"General_SettingsBackupAndRestore_NoBackupSyncPath", "Error");
                }

                if (!Directory.Exists(settingsBackupAndRestoreDir))
                {
                    return (false, "General_SettingsBackupAndRestore_NoBackupsFound", "Warning");
                }

                var latestSettingsFolder = GetLatestSettingsFolder(settingsBackupAndRestoreDir);

                if (latestSettingsFolder == null)
                {
                    return (false, $"General_SettingsBackupAndRestore_NoBackupsFound", "Warning");
                }

                // get data needed for process
                var backupRestoreSettings = JsonNode.Parse(GetBackupRestoreSettingsJson());

                // Validate the complete DPAPI snapshot before any ordinary setting is changed.
                bool credentialsSkipped = false;
                var aiHubBackup = IncludesAiHubService(backupRestoreSettings, latestSettingsFolder)
                    ? AiHubSettingsStore.ReadBackup(Path.Combine(latestSettingsFolder, "AiHub"), skipUnreadableCredentials: true, out credentialsSkipped)
                    : null;
                var currentSettingsFiles = GetSettingsFiles(backupRestoreSettings, appBasePath).ToList().ToDictionary(x => x.Substring(appBasePath.Length));
                var backupSettingsFiles = GetSettingsFiles(backupRestoreSettings, latestSettingsFolder).ToList().ToDictionary(x => x.Substring(latestSettingsFolder.Length));

                if (backupSettingsFiles.Count == 0 && aiHubBackup == null)
                {
                    return (false, $"General_SettingsBackupAndRestore_NoBackupsFound", "Warning");
                }

                var pendingWrites = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var backupFile in backupSettingsFiles)
                {
                    string settingsToRestoreJson = GetExportVersion(backupRestoreSettings, backupFile.Key, backupFile.Value);
                    string destination = Path.Combine(appBasePath, backupFile.Key.Substring(1));
                    if (currentSettingsFiles.TryGetValue(backupFile.Key, out string currentPath))
                    {
                        string currentJson = GetExportVersion(backupRestoreSettings, backupFile.Key, currentPath);
                        if (JsonNormalizer.Normalize(settingsToRestoreJson) == JsonNormalizer.Normalize(currentJson))
                        {
                            continue;
                        }

                        var custom = backupRestoreSettings["CustomRestoreSettings"]?[backupFile.Key];
                        bool overwrite = custom?["overwrite"] is JsonNode overwriteNode && (bool)overwriteNode;
                        destination = currentPath;
                        if (!overwrite)
                        {
                            settingsToRestoreJson = JsonMergeHelper.Merge(File.ReadAllText(currentPath), settingsToRestoreJson);
                        }
                    }

                    // Validate every JSON payload before changing any live file.
                    using var validated = JsonDocument.Parse(settingsToRestoreJson);
                    pendingWrites[destination] = settingsToRestoreJson;
                }

                AiHubSettingsStore aiHubStore = aiHubBackup is null ? null : new AiHubSettingsStore(Path.Combine(appBasePath, "AiHub"));
                AiHubSettingsBackup currentAiHub = null;
                try
                {
                    currentAiHub = aiHubStore?.ExportBackup();
                }
                catch (Exception exception) when (exception is IOException or InvalidDataException)
                {
                    // A validated backup can repair an unreadable current service snapshot.
                }

                bool aiHubChanged = aiHubBackup != null && (credentialsSkipped || !AiHubSettingsStore.BackupContentEquals(currentAiHub, aiHubBackup));
                var originals = pendingWrites.Keys.ToDictionary(path => path, path => File.Exists(path) ? File.ReadAllBytes(path) : null, StringComparer.OrdinalIgnoreCase);
                var applied = new List<string>();
                try
                {
                    foreach (var write in pendingWrites)
                    {
                        WriteRestoreFile(write.Key, Encoding.UTF8.GetBytes(write.Value));
                        applied.Add(write.Key);
                    }

                    // AI Hub commits its own settings/secrets transaction only after ordinary files succeeded.
                    if (aiHubChanged)
                    {
                        aiHubStore.ImportBackup(aiHubBackup);
                    }
                }
                catch
                {
                    foreach (string path in applied.AsEnumerable().Reverse())
                    {
                        if (originals[path] is byte[] original)
                        {
                            WriteRestoreFile(path, original);
                        }
                        else
                        {
                            File.Delete(path);
                        }
                    }

                    throw;
                }

                bool anyFilesUpdated = pendingWrites.Count > 0 || aiHubChanged;

                if (anyFilesUpdated)
                {
                    if (credentialsSkipped)
                    {
                        return (false, "General_SettingsBackupAndRestore_CredentialsSkipped", "Warning");
                    }

                    // something was changed do we need to return true to indicate a restart is needed.
                    var restartAfterRestore = (bool?)backupRestoreSettings!["RestartAfterRestore"];
                    if (!restartAfterRestore.HasValue || restartAfterRestore.Value)
                    {
                        return (true, $"RESTART APP", "Success");
                    }
                    else
                    {
                        return (false, $"RESTART APP", "Success");
                    }
                }
                else
                {
                    return (false, $"General_SettingsBackupAndRestore_NothingToRestore", "Informational");
                }
            }
            catch (Exception ex2)
            {
                Logger.LogError("Error in RestoreSettings, " + ex2.ToString());
                return (false, $"General_SettingsBackupAndRestore_BackupError", "Error");
            }
        }

        private static void WriteRestoreFile(string destination, byte[] content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, content);
                File.Move(temporary, destination, overwrite: true);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        /// <summary>
        /// Method <c>GetSettingsBackupAndRestoreDir</c> returns the path of the backup and restore location.
        /// </summary>
        /// <remarks>
        /// Returns the dedicated local Kit backup directory when no location is set.
        /// </remarks>
        public string GetSettingsBackupAndRestoreDir()
        {
            string settingsBackupAndRestoreDir = GetRegSettingsBackupAndRestoreRegItem("SettingsBackupAndRestoreDir");
            if (string.IsNullOrWhiteSpace(settingsBackupAndRestoreDir))
            {
                settingsBackupAndRestoreDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kit", "Backup");
            }

            return settingsBackupAndRestoreDir;
        }

        private static readonly Regex BackupFileRegex = new Regex(
            @"^(?:Kit_)?settings_(?:(?<date>\d{8})_(?<time>\d{6}(?:_\d{3})?)|(?<filetime>\d{14,19}))\.ptb$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private sealed class BackupFileInfo
        {
            public string FilePath { get; set; } = string.Empty;

            public string FileName { get; set; } = string.Empty;

            public DateTime TimestampUtc { get; set; }

            public string SortableKey { get; set; } = string.Empty;
        }

        private static bool TryParseBackupFileInfo(string filePath, out BackupFileInfo info)
        {
            info = null!;
            var fileName = Path.GetFileName(filePath);
            var match = BackupFileRegex.Match(fileName);
            if (!match.Success)
            {
                return false;
            }

            DateTime timestampUtc;
            string sortableKey;

            if (match.Groups["date"].Success && match.Groups["time"].Success)
            {
                string rawTime = match.Groups["time"].Value;
                string dtStr = match.Groups["date"].Value + rawTime;
                string format = rawTime.Contains('_') ? "yyyyMMddHHmmss_fff" : "yyyyMMddHHmmss";
                if (DateTime.TryParseExact(dtStr, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var localDt))
                {
                    timestampUtc = localDt.ToUniversalTime();
                    sortableKey = dtStr;
                }
                else
                {
                    return false;
                }
            }
            else if (match.Groups["filetime"].Success && long.TryParse(match.Groups["filetime"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long ft))
            {
                try
                {
                    timestampUtc = DateTime.FromFileTimeUtc(ft);
                    sortableKey = ft.ToString(CultureInfo.InvariantCulture);
                }
                catch
                {
                    return false;
                }
            }
            else
            {
                return false;
            }

            info = new BackupFileInfo
            {
                FilePath = filePath,
                FileName = fileName,
                TimestampUtc = timestampUtc,
                SortableKey = sortableKey,
            };
            return true;
        }

        private static List<BackupFileInfo> GetSortedBackupFiles(string settingsBackupAndRestoreDir)
        {
            if (string.IsNullOrEmpty(settingsBackupAndRestoreDir) || !Directory.Exists(settingsBackupAndRestoreDir))
            {
                return new List<BackupFileInfo>();
            }

            var list = new List<BackupFileInfo>();
            var files = Directory.GetFiles(settingsBackupAndRestoreDir, "*.ptb", SearchOption.TopDirectoryOnly);
            foreach (var file in files)
            {
                if (TryParseBackupFileInfo(file, out var info))
                {
                    list.Add(info);
                }
            }

            return list.OrderByDescending(x => x.TimestampUtc).ThenByDescending(x => x.SortableKey).ToList();
        }

        private List<string> GetBackupSettingsFiles(string settingsBackupAndRestoreDir)
        {
            return GetSortedBackupFiles(settingsBackupAndRestoreDir).Select(x => x.FilePath).ToList();
        }

        /// <summary>
        /// Method <c>GetLatestSettingsFolder</c> returns a folder that has the latest backup in it.
        /// If the newest backup file is damaged, falls back to the previous backup (N=2 fallback).
        /// </summary>
        /// <remarks>
        /// The backup will usually be a backup file that has to be extracted to a temp folder. This will do that for us.
        /// </remarks>
        private string GetLatestSettingsFolder(string settingsBackupAndRestoreDir = null) =>
            GetLatestSettingsFolder(settingsBackupAndRestoreDir, out _, out _);

        private string GetLatestSettingsFolder(string settingsBackupAndRestoreDir, out string backupFileName, out JsonNode manifest)
        {
            backupFileName = null;
            manifest = null;
            settingsBackupAndRestoreDir ??= GetSettingsBackupAndRestoreDir();

            if (string.IsNullOrEmpty(settingsBackupAndRestoreDir) || !Directory.Exists(settingsBackupAndRestoreDir))
            {
                return null;
            }

            var sortedBackups = GetSortedBackupFiles(settingsBackupAndRestoreDir);
            if (sortedBackups.Count == 0)
            {
                return null;
            }

            // Keep the newest file name visible even when none of the archives can be read.
            backupFileName = sortedBackups[0].FileName;
            var tempPath = Path.GetTempPath();

            // Try each available backup starting with the newest. If the newest is damaged, fall back to the next one!
            foreach (var backup in sortedBackups)
            {
                string fullBackupDir = null;

                try
                {
                    // A timestamp alone is not an archive identity: changing backup
                    // locations or replacing a same-named archive must not restore
                    // settings from an earlier extraction. Hash the bytes as well as
                    // the normalized source path, and hold this stream through
                    // extraction so the checked archive cannot change underneath us.
                    using var archiveStream = new FileStream(backup.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    string archiveHash = Convert.ToHexString(SHA256.HashData(archiveStream));
                    string sourceIdentity = Path.GetFullPath(backup.FilePath).ToUpperInvariant() + "\0" + archiveHash;
                    string cacheIdentity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sourceIdentity)));
                    fullBackupDir = Path.Combine(tempPath, "Kit_settings_" + backup.SortableKey + "_" + cacheIdentity);

                    lock (backupSettingsInternalLock)
                    {
                        if (!Directory.Exists(fullBackupDir) || !File.Exists(Path.Combine(fullBackupDir, "manifest.json")))
                        {
                            TryDeleteDirectory(fullBackupDir);
                            archiveStream.Position = 0;
                            using var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read, leaveOpen: true);
                            archive.ExtractToDirectory(fullBackupDir);
                        }

                        string manifestFile = Path.Combine(fullBackupDir, "manifest.json");
                        if (File.Exists(manifestFile))
                        {
                            var manifestNode = JsonNode.Parse(File.ReadAllText(manifestFile));
                            if (manifestNode != null)
                            {
                                backupFileName = backup.FileName;
                                manifest = manifestNode;
                                ThreadPool.QueueUserWorkItem((x) =>
                                {
                                    try
                                    {
                                        RemoveOldBackups(tempPath, 1, TimeSpan.FromDays(7), fullBackupDir);
                                    }
                                    catch
                                    {
                                        // hmm, ok
                                    }
                                });

                                return fullBackupDir;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogWarning($"GetLatestSettingsFolder: backup {backup.FileName} appears damaged ({ex.Message}), falling back to earlier backup.");
                    TryDeleteDirectory(fullBackupDir);
                }
            }

            return null;
        }

        /// <summary>
        /// Method <c>GetLatestBackupFileName</c> returns the name of the newest backup file.
        /// </summary>
        public string GetLatestBackupFileName(string settingsBackupAndRestoreDir = null)
        {
            _ = GetLatestSettingsFolder(settingsBackupAndRestoreDir, out string backupFileName, out _);
            return backupFileName ?? string.Empty;
        }

        /// <summary>
        /// Method <c>GetLatestSettingsBackupManifest</c> gets the metadata from the latest valid backup file.
        /// </summary>
        public JsonNode GetLatestSettingsBackupManifest(string settingsBackupAndRestoreDir = null)
        {
            _ = GetLatestSettingsFolder(settingsBackupAndRestoreDir, out _, out var manifest);
            return manifest;
        }

        /// <summary>
        /// Method <c>IsIncludeFile</c> check's to see if a settings file is to be included during backup and restore.
        /// </summary>
        private static bool IsIncludeFile(JsonNode settings, string name)
        {
            foreach (var test in (JsonArray)settings["IncludeFiles"])
            {
                if (Regex.IsMatch(name, WildCardToRegular(test.ToString())))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Method <c>IsIgnoreFile</c> check's to see if a settings file is to be ignored during backup and restore.
        /// </summary>
        private static bool IsIgnoreFile(JsonNode settings, string name)
        {
            foreach (var test in (JsonArray)settings["IgnoreFiles"])
            {
                if (Regex.IsMatch(name, WildCardToRegular(test.ToString())))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Class <c>GetSettingsFiles</c> returns the effective list of settings files.
        /// </summary>
        /// <remarks>
        /// Handles all the included/exclude files.
        /// </remarks>
        private static string[] GetSettingsFiles(JsonNode settings, string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
            {
                return Array.Empty<string>();
            }

            var files = new List<string>();
            var pending = new Stack<string>();
            string backupDirectory = Path.Combine(Path.GetFullPath(path), "Backup");
            string updateDirectory = Path.Combine(Path.GetFullPath(path), "Updates");
            pending.Push(path);
            while (pending.Count > 0)
            {
                string directory = pending.Pop();
                files.AddRange(Directory.EnumerateFiles(directory, "*.json", SearchOption.TopDirectoryOnly)
                    .Where(s => (File.GetAttributes(s) & FileAttributes.ReparsePoint) == 0 && IsIncludeFile(settings, s) && !IsIgnoreFile(settings, s)
                        && !IsDedicatedAiHubServiceFile(path, s)));
                foreach (string child in Directory.EnumerateDirectories(directory))
                {
                    if (!string.Equals(Path.GetFullPath(child), backupDirectory, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(Path.GetFullPath(child), updateDirectory, StringComparison.OrdinalIgnoreCase)
                        && (File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0)
                    {
                        pending.Push(child);
                    }
                }
            }

            return files.ToArray();
        }

        private static bool IsAiHubRelativePath(string path, string fileName) =>
            string.Equals(path.TrimStart('\\', '/').Replace('/', '\\'), "AiHub\\" + fileName, StringComparison.OrdinalIgnoreCase);

        private static bool IsDedicatedAiHubServiceFile(string root, string file)
        {
            string relative = Path.GetRelativePath(root, file);
            if (IsAiHubRelativePath(relative, "service-settings.json"))
            {
                return true;
            }

            if (!IsAiHubRelativePath(relative, "settings.json"))
            {
                return false;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(file));
            return document.RootElement.ValueKind == JsonValueKind.Object &&
                !document.RootElement.TryGetProperty("properties", out _) &&
                (document.RootElement.TryGetProperty("targets", out _) || document.RootElement.TryGetProperty("targetStorageVersion", out _));
        }

        private static bool IncludesAiHubService(JsonNode settings, string root)
        {
            string path = Path.Combine(root, "AiHub", "service-settings.json");
            return IsIncludeFile(settings, path) && !IsIgnoreFile(settings, path);
        }

        private static AiHubSettingsBackup ExportAiHubService(JsonNode settings, string root)
        {
            string directory = Path.Combine(root, "AiHub");
            return Directory.Exists(directory) && IncludesAiHubService(settings, root)
                ? AiHubSettingsStore.ExportBackup(directory)
                : null;
        }

        /// <summary>
        /// Method <c>BackupSettings</c> does the backup process.
        /// </summary>
        /// <returns>
        /// A tuple that indicates if the backup was done or not, and a message.
        /// The message usually is a localized reference key.
        /// </returns>
        /// <remarks>
        /// This is a wrapper for BackupSettingsInternal, so we can check the time to run.
        /// </remarks>
        public (bool Success, string Message, string Severity, bool LastBackupExists, string OptionalMessage) BackupSettings(string appBasePath, string settingsBackupAndRestoreDir, bool dryRun) =>
            BackupSettings(appBasePath, settingsBackupAndRestoreDir, dryRun, out _);

        private (bool Success, string Message, string Severity, bool LastBackupExists, string OptionalMessage) BackupSettings(string appBasePath, string settingsBackupAndRestoreDir, bool dryRun, out (string FileName, JsonNode Manifest)? archive)
        {
            var sw = Stopwatch.StartNew();
            var results = BackupSettingsInternal(appBasePath, settingsBackupAndRestoreDir, dryRun, out archive);
            sw.Stop();
            Logger.LogInfo($"BackupSettings completed: dryRun={dryRun}, success={results.Success}, severity={results.Severity}, previousBackup={results.LastBackupExists}, elapsedMs={sw.ElapsedMilliseconds}");
            lastBackupSettingsResults = (results.Success, results.Severity, results.LastBackupExists, DateTime.UtcNow);
            return results;
        }

        // A dry run compares against the latest valid archive. Reuse that exact
        // selection for all three UI fields, including corruption fallback.
        public BackupStatusSnapshot ReadBackupStatus(string appBasePath, string settingsBackupAndRestoreDir)
        {
            var result = BackupSettings(appBasePath, settingsBackupAndRestoreDir, true, out var archive);
            if (!archive.HasValue)
            {
                // A dry run can finish early, e.g. before its settings rules exist.
                _ = GetLatestSettingsFolder(settingsBackupAndRestoreDir, out var name, out var manifest);
                archive = (name, manifest);
            }

            var (fileName, node) = archive.Value;
            var fields = node as JsonObject;
            return new BackupStatusSnapshot(fileName, node != null, fields?["BackupSource"]?.ToString(), fields?["CreateDateTime"]?.ToString(), result.Success, result.Severity == "Error", result.LastBackupExists, DateTime.UtcNow);
        }

        /// <summary>
        /// Method <c>DryRunBackup</c> wrapper function to do a dry-run backup
        /// </summary>
        public (bool Success, string Message, string Severity, bool LastBackupExists, string OptionalMessage) DryRunBackup()
        {
            var settingsUtils = SettingsUtils.Default;
            var appBasePath = Path.GetDirectoryName(settingsUtils.GetSettingsFilePath());
            string settingsBackupAndRestoreDir = GetSettingsBackupAndRestoreDir();
            var results = BackupSettings(appBasePath, settingsBackupAndRestoreDir, true);
            lastBackupSettingsResults = (results.Success, results.Severity, results.LastBackupExists, DateTime.UtcNow);
            return results;
        }

        /// <summary>
        /// Method <c>GetLastBackupSettingsResults</c> gets the results from the last backup process
        /// </summary>
        /// <returns>
        /// A tuple that indicates if the backup was done or not, and other information
        /// </returns>
        public (bool Success, bool HadError, bool LastBackupExists, DateTime? LastRan) GetLastBackupSettingsResults()
        {
            return (lastBackupSettingsResults.Success, lastBackupSettingsResults.Severity == "Error", lastBackupSettingsResults.LastBackupExists, lastBackupSettingsResults.LastRan);
        }

        /// <summary>
        /// Method <c>BackupSettingsInternal</c> does the backup process.
        /// </summary>
        /// <returns>
        /// A tuple that indicates if the backup was done or not, and a message.
        /// The message usually is a localized reference key.
        /// </returns>
        private (bool Success, string Message, string Severity, bool LastBackupExists, string OptionalMessage) BackupSettingsInternal(string appBasePath, string settingsBackupAndRestoreDir, bool dryRun, out (string FileName, JsonNode Manifest)? archive)
        {
            archive = null;
            var lastBackupExists = false;

            lock (backupSettingsInternalLock)
            {
                // simulated delay to validate behavior
                // Thread.Sleep(1000);
                KeyValuePair<string, string> tempFile = default(KeyValuePair<string, string>);

                try
                {
                    // verify inputs
                    if (!Directory.Exists(appBasePath))
                    {
                        return (false, $"Invalid appBasePath {appBasePath}", "Error", lastBackupExists, string.Empty);
                    }

                    if (string.IsNullOrEmpty(settingsBackupAndRestoreDir))
                    {
                        return (false, $"General_SettingsBackupAndRestore_NoBackupSyncPath", "Error", lastBackupExists, "\n" + settingsBackupAndRestoreDir);
                    }

                    if (!Path.IsPathRooted(settingsBackupAndRestoreDir))
                    {
                        return (false, $"Invalid settingsBackupAndRestoreDir, not rooted", "Error", lastBackupExists, "\n" + settingsBackupAndRestoreDir);
                    }

                    appBasePath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(appBasePath));
                    settingsBackupAndRestoreDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(settingsBackupAndRestoreDir));
                    string backupDirectory = Path.Combine(appBasePath, "Backup");
                    bool insideApp = settingsBackupAndRestoreDir.StartsWith(appBasePath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                    bool insideBackup = string.Equals(settingsBackupAndRestoreDir, backupDirectory, StringComparison.OrdinalIgnoreCase)
                        || settingsBackupAndRestoreDir.StartsWith(backupDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                    if (string.Equals(settingsBackupAndRestoreDir, appBasePath, StringComparison.OrdinalIgnoreCase) || (insideApp && !insideBackup))
                    {
                        Logger.LogWarning("BackupSettings: locations inside the app data directory must use its dedicated Backup folder.");
                        return (false, "General_SettingsBackupAndRestore_InvalidBackupLocation", "Error", lastBackupExists, "\n" + appBasePath);
                    }

                    // Only create the backup directory if this is not a dry run
                    if (!dryRun)
                    {
                        var dirExists = TryCreateDirectory(settingsBackupAndRestoreDir);
                        if (!dirExists)
                        {
                            Logger.LogError($"Failed to create dir {settingsBackupAndRestoreDir}");
                            return (false, $"General_SettingsBackupAndRestore_BackupError", "Error", lastBackupExists, "\n" + settingsBackupAndRestoreDir);
                        }
                    }

                    // get data needed for process
                    JsonNode backupRestoreSettings;
                    try
                    {
                        backupRestoreSettings = JsonNode.Parse(GetBackupRestoreSettingsJson());
                    }
                    catch (FileNotFoundException fnf) when (dryRun)
                    {
                        Logger.LogInfo($"BackupSettings: dry-run skipped as backup_restore_settings.json was not found: {fnf.Message}");
                        return (true, string.Empty, "None", lastBackupExists, string.Empty);
                    }

                    var aiHubBackup = ExportAiHubService(backupRestoreSettings, appBasePath);
                    var currentSettingsFiles = GetSettingsFiles(backupRestoreSettings, appBasePath).ToList().ToDictionary(x => x.Substring(appBasePath.Length));
                    var now = DateTime.Now;
                    string timestampStr = now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                    var fullBackupDir = Path.Combine(Path.GetTempPath(), $"Kit_settings_{timestampStr}");
                    var latestSettingsFolder = GetLatestSettingsFolder(settingsBackupAndRestoreDir, out var latestFileName, out var latestManifest);
                    archive = (latestFileName, latestManifest);
                    var lastBackupSettingsFiles = GetSettingsFiles(backupRestoreSettings, latestSettingsFolder).ToList().ToDictionary(x => x.Substring(latestSettingsFolder.Length));
                    AiHubSettingsBackup previousAiHubBackup = null;
                    if (latestSettingsFolder != null && IncludesAiHubService(backupRestoreSettings, latestSettingsFolder))
                    {
                        try
                        {
                            previousAiHubBackup = AiHubSettingsStore.ReadBackup(Path.Combine(latestSettingsFolder, "AiHub"));
                        }
                        catch (InvalidDataException)
                        {
                            // Preserve a usable current snapshot even if the previous archive's
                            // protected endpoint pair is damaged or belongs to another account.
                            Logger.LogWarning("The previous AI service backup could not be validated; creating a fresh encrypted snapshot.");
                        }
                    }

                    bool aiHubChanged = aiHubBackup != null && !AiHubSettingsStore.BackupContentEquals(aiHubBackup, previousAiHubBackup);

                    lastBackupExists = lastBackupSettingsFiles.Count > 0 || previousAiHubBackup != null;

                    if (currentSettingsFiles.Count == 0 && aiHubBackup == null)
                    {
                        return (false, "General_SettingsBackupAndRestore_NoSettingsFilesFound", "Error", lastBackupExists, string.Empty);
                    }

                    var anyFileBackedUp = aiHubChanged;
                    var skippedSettingsFiles = new Dictionary<string, (string Path, string Settings)>();
                    var updatedSettingsFiles = new Dictionary<string, string>();

                    foreach (var currentFile in currentSettingsFiles)
                    {
                        tempFile = currentFile;

                        // need to check and back this up;
                        var currentSettingsFileToBackup = GetExportVersion(backupRestoreSettings, currentFile.Key, currentFile.Value);

                        var doBackup = false;
                        if (lastBackupSettingsFiles.TryGetValue(currentFile.Key, out string value))
                        {
                            // there is a previous backup for this, get an export version of it.
                            var lastSettingsFileDoc = GetExportVersion(backupRestoreSettings, currentFile.Key, value);

                            // check to see if the new export version would be same as last export version.
                            if (JsonNormalizer.Normalize(currentSettingsFileToBackup) != JsonNormalizer.Normalize(lastSettingsFileDoc))
                            {
                                doBackup = true;
                                Logger.LogDebug($"BackupSettings: {currentFile.Key} differs from the previous backup.");
                            }
                        }
                        else
                        {
                            // this has never been backed up, we need to do it now.
                            Logger.LogDebug($"BackupSettings: no previous backup entry for {currentFile.Key}.");
                            doBackup = true;
                        }

                        if (doBackup)
                        {
                            // add to list of files we noted as needing backup
                            updatedSettingsFiles.Add(currentFile.Key, currentFile.Value);

                            // mark overall flag that a backup will be made
                            anyFileBackedUp = true;

                            // write the export version of the settings file to backup location.
                            var relativePath = currentFile.Value.Substring(appBasePath.Length + 1);
                            var backupFullPath = Path.Combine(fullBackupDir, relativePath);

                            Logger.LogDebug($"BackupSettings: {(dryRun ? "would include" : "including")} {currentFile.Key}.");
                            if (!dryRun)
                            {
                                TryCreateDirectory(fullBackupDir);
                                TryCreateDirectory(Path.GetDirectoryName(backupFullPath));
                                File.WriteAllText(backupFullPath, currentSettingsFileToBackup);
                            }
                        }
                        else
                        {
                            // if we found no reason to backup this settings file, record that in this collection
                            skippedSettingsFiles.Add(currentFile.Key, (currentFile.Value, currentSettingsFileToBackup));
                        }
                    }

                    if (!anyFileBackedUp)
                    {
                        // nothing was done!
                        return (false, $"General_SettingsBackupAndRestore_NothingToBackup", "Informational", lastBackupExists, "\n" + tempFile.Value);
                    }

                    // add skipped.
                    foreach (var currentFile in skippedSettingsFiles)
                    {
                        // if we did do a backup, we need to copy in all the settings files we skipped so the backup is complete.
                        // this is needed since we might use the backup on another machine/
                        var relativePath = currentFile.Value.Path.Substring(appBasePath.Length + 1);
                        var backupFullPath = Path.Combine(fullBackupDir, relativePath);

                        Logger.LogDebug($"BackupSettings: {(dryRun ? "would include" : "including")} unchanged {currentFile.Key}.");
                        if (!dryRun)
                        {
                            TryCreateDirectory(fullBackupDir);
                            TryCreateDirectory(Path.GetDirectoryName(backupFullPath));

                            File.WriteAllText(backupFullPath, currentFile.Value.Settings);
                        }
                    }

                    // add manifest
                    string[] aiHubFiles = aiHubBackup == null ? Array.Empty<string>() : new[] { "\\AiHub\\service-settings.json", "\\AiHub\\secrets.dat" };
                    if (!dryRun && aiHubBackup != null)
                    {
                        string aiHubDirectory = Path.Combine(fullBackupDir, "AiHub");
                        Directory.CreateDirectory(aiHubDirectory);
                        File.WriteAllBytes(Path.Combine(aiHubDirectory, "service-settings.json"), aiHubBackup.SettingsJson);
                        File.WriteAllBytes(Path.Combine(aiHubDirectory, "secrets.dat"), aiHubBackup.EncryptedSecrets);
                    }

                    var manifestData = new
                    {
                        CreateDateTime = DateTime.UtcNow.ToString("u", CultureInfo.InvariantCulture),
                        @Version = Helper.GetProductVersion(),
                        UpdatedFiles = updatedSettingsFiles.Keys.Concat(aiHubChanged ? aiHubFiles : Array.Empty<string>()).ToList(),
                        BackupSource = Environment.MachineName,
                        UnchangedFiles = skippedSettingsFiles.Keys.Concat(aiHubChanged ? Array.Empty<string>() : aiHubFiles).ToList(),
                    };

                    var manifest = JsonSerializer.Serialize(manifestData, _serializerOptions);

                    if (!dryRun)
                    {
                        File.WriteAllText(Path.Combine(fullBackupDir, "manifest.json"), manifest);

                        // compress the backup
                        var zipName = Path.Combine(settingsBackupAndRestoreDir, $"Kit_settings_{timestampStr}.ptb");
                        if (File.Exists(zipName))
                        {
                            timestampStr = now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
                            zipName = Path.Combine(settingsBackupAndRestoreDir, $"Kit_settings_{timestampStr}.ptb");
                        }

                        ZipFile.CreateFromDirectory(fullBackupDir, zipName);
                        TryDeleteDirectory(fullBackupDir);

                        // clean up: retain newest N=2 backups for corruption fallback
                        RemoveOldBackups(settingsBackupAndRestoreDir, 2, TimeSpan.FromDays(60));
                    }

                    return (true, $"General_SettingsBackupAndRestore_BackupComplete", "Success", lastBackupExists, string.Empty);
                }
                catch (Exception ex2)
                {
                    string fileContext = !string.IsNullOrEmpty(tempFile.Value) ? tempFile.Value : (!string.IsNullOrEmpty(tempFile.Key) ? tempFile.Key : "settings backup");
                    Logger.LogError($"There was an error in {fileContext} : {ex2.Message}", ex2);
                    return (false, $"General_SettingsBackupAndRestore_SettingsFormatError", "Error", lastBackupExists, "\n" + fileContext);
                }
            }
        }

        /// <summary>
        /// Searches for the config file (Json) in possible paths and returns its content.
        /// </summary>
        /// <returns>Returns the content of the config file (Json) as string.</returns>
        /// <exception cref="FileNotFoundException">Thrown if file is not found.</exception>
        /// <remarks>If the settings window is launched from an installed instance of PT we need the path "...\Settings\\backup_restore_settings.json" and if the settings window is launched from a local VS build of PT we need the path "...\backup_restore_settings.json".</remarks>
        private static string GetBackupRestoreSettingsJson()
        {
            string[] candidatePaths = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "backup_restore_settings.json"),
                Path.Combine(AppContext.BaseDirectory, "Settings", "backup_restore_settings.json"),
                "backup_restore_settings.json",
                Path.Combine("Settings", "backup_restore_settings.json"),
            };

            foreach (var path in candidatePaths)
            {
                if (File.Exists(path))
                {
                    return File.ReadAllText(path);
                }
            }

            throw new FileNotFoundException($"The backup_restore_settings.json could not be found at {AppContext.BaseDirectory} or {Environment.CurrentDirectory}");
        }

        /// <summary>
        /// Method <c>WildCardToRegular</c> is so we can use 'normal' wildcard syntax and instead of regex
        /// </summary>
        private static string WildCardToRegular(string value)
        {
            return "^" + Regex.Escape(value).Replace("\\*", ".*") + "$";
        }

        /// <summary>
        /// Method <c>GetExportVersion</c> gets the version of the settings file that we want to backup.
        /// It will be formatted and all problematic settings removed from it.
        /// </summary>
        public static string GetExportVersion(JsonNode backupRestoreSettings, string settingFileKey, string settingsFileName)
        {
            var ignoredSettings = GetIgnoredSettings(backupRestoreSettings, settingFileKey);
            using var settingsFile = JsonDocument.Parse(File.ReadAllText(settingsFileName));
            bool aiHubPlugin = IsAiHubRelativePath(settingFileKey, "settings.json");

            var outputBuffer = new ArrayBufferWriter<byte>();

            using (var jsonWriter = new Utf8JsonWriter(outputBuffer, new JsonWriterOptions { Indented = true }))
            {
                jsonWriter.WriteStartObject();
                foreach (var property in settingsFile.RootElement.EnumerateObject().OrderBy(p => p.Name))
                {
                    if (!ignoredSettings.Contains(property.Name) &&
                        !(aiHubPlugin && property.Name is "targets" or "targetStorageVersion" or "targetStorageId"))
                    {
                        property.WriteTo(jsonWriter);
                    }
                }

                jsonWriter.WriteEndObject();
            }

            return JsonNode.Parse(Encoding.UTF8.GetString(outputBuffer.WrittenSpan)).ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }

        /// <summary>
        /// Method <c>GetIgnoredSettings</c> gets the 'top-level' settings we should ignore because they are problematic to backup/restore.
        /// </summary>
        private static string[] GetIgnoredSettings(JsonNode backupRestoreSettings, string settingFileKey)
        {
            ArgumentNullException.ThrowIfNull(backupRestoreSettings);

            if (settingFileKey.StartsWith("\\", StringComparison.OrdinalIgnoreCase))
            {
                settingFileKey = settingFileKey.Substring(1);
            }

            if (backupRestoreSettings["IgnoredSettings"] != null)
            {
                if (backupRestoreSettings["IgnoredSettings"][settingFileKey] != null)
                {
                    var settingsArray = (JsonArray)backupRestoreSettings["IgnoredSettings"][settingFileKey];

                    Console.WriteLine("settingsArray " + settingsArray.GetType().FullName);

                    var settingsList = new List<string>();

                    foreach (var setting in settingsArray)
                    {
                        settingsList.Add(setting.ToString());
                    }

                    return settingsList.ToArray();
                }
                else
                {
                    return Array.Empty<string>();
                }
            }

            return Array.Empty<string>();
        }

        /// <summary>
        /// Method <c>RemoveOldBackups</c> cleans up excess backups and temporary directories.
        /// Retains the newest minNumberToKeep backups (default N=2 for corruption fallback) and prunes older ones.
        /// </summary>
        private static void RemoveOldBackups(string location, int minNumberToKeep, TimeSpan deleteIfOlderThanTs, string activeDirectory = null)
        {
            if (!removeOldBackupsLock.TryEnter(1000))
            {
                return;
            }

            try
            {
                if (string.IsNullOrEmpty(location) || !Directory.Exists(location))
                {
                    return;
                }

                DateTime deleteIfOlder = DateTime.UtcNow.Subtract(deleteIfOlderThanTs);

                var tempDirs = Directory.GetDirectories(location, "*settings_*", SearchOption.TopDirectoryOnly)
                    .Where(d => Path.GetFileName(d).StartsWith("Kit_settings_", StringComparison.OrdinalIgnoreCase)
                             || Path.GetFileName(d).StartsWith("settings_", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                foreach (var dir in tempDirs)
                {
                    if (string.Equals(dir, activeDirectory, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    try
                    {
                        var dirInfo = new DirectoryInfo(dir);
                        if (dirInfo.LastWriteTimeUtc < deleteIfOlder || dirInfo.CreationTimeUtc < deleteIfOlder)
                        {
                            Logger.LogInfo($"RemoveOldBackups deleting temp dir {dir}");
                            Directory.Delete(dir, true);
                        }
                    }
                    catch (Exception ex2)
                    {
                        Logger.LogError($"Failed to remove setting backup temp folder ({dir}), because: ({ex2.Message})");
                    }
                }

                var backupFiles = GetSortedBackupFiles(location);
                if (backupFiles.Count > minNumberToKeep)
                {
                    var toDelete = backupFiles.Skip(minNumberToKeep).ToList();
                    foreach (var item in toDelete)
                    {
                        try
                        {
                            Logger.LogInfo($"RemoveOldBackups deleting excess backup {item.FilePath}");
                            File.Delete(item.FilePath);
                        }
                        catch (Exception ex2)
                        {
                            Logger.LogError($"Failed to remove old backup file ({item.FilePath}): {ex2.Message}");
                        }
                    }
                }
            }
            finally
            {
                removeOldBackupsLock.Exit();
            }
        }

        /// <summary>
        /// Class <c>JsonNormalizer</c> is a utility class to 'normalize' a JSON file so that it can be compared to another JSON file.
        /// This really just means to fully sort it. This does not work for any JSON file where the order of the node is relevant.
        /// </summary>
        private sealed class JsonNormalizer
        {
            public static string Normalize(string json)
            {
                var doc1 = JsonNormalizer.Deserialize(json);
                var newJson1 = JsonSerializer.Serialize(doc1, _serializerOptions);
                return newJson1;
            }

            private static List<object> DeserializeArray(string json)
            {
                var result = JsonSerializer.Deserialize<List<object>>(json);

                var updates = new List<object>();

                foreach (var item in result)
                {
                    if (item != null)
                    {
                        var currentItem = (JsonElement)item;

                        if (currentItem.ValueKind == JsonValueKind.Object)
                        {
                            updates.Add(Deserialize(currentItem.ToString()));
                        }
                        else if (((JsonElement)item).ValueKind == JsonValueKind.Array)
                        {
                            updates.Add(DeserializeArray(currentItem.ToString()));
                        }
                        else
                        {
                            updates.Add(item);
                        }
                    }
                    else
                    {
                        updates.Add(item);
                    }
                }

                return updates.OrderBy(x => JsonSerializer.Serialize(x)).ToList();
            }

            private static Dictionary<string, object> Deserialize(string json)
            {
                var doc = JsonSerializer.Deserialize<Dictionary<string, object>>(json);

                var updates = new Dictionary<string, object>();

                foreach (var item in doc)
                {
                    if (item.Value != null)
                    {
                        if (((JsonElement)item.Value).ValueKind == JsonValueKind.Object)
                        {
                            updates.Add(item.Key, Deserialize(((JsonElement)item.Value).ToString()));
                        }
                        else if (((JsonElement)item.Value).ValueKind == JsonValueKind.Array)
                        {
                            updates.Add(item.Key, DeserializeArray(((JsonElement)item.Value).ToString()));
                        }
                    }
                }

                foreach (var item in updates)
                {
                    doc.Remove(item.Key);
                    doc.Add(item.Key, item.Value);
                }

                var ordered = new Dictionary<string, object>();

                foreach (var item in doc.Keys.OrderBy(x => x))
                {
                    ordered.Add(item, doc[item]);
                }

                return ordered;
            }
        }
    }
}
