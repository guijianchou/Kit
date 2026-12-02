// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;

namespace Kit.Settings.UI.Library;

public sealed record BackupStatusSnapshot(
    string FileName,
    bool HasManifest,
    string BackupSource,
    string CreateDateTime,
    bool Success,
    bool HadError,
    bool LastBackupExists,
    DateTime CheckedUtc);
