using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Kit.AIHubLib.Models;

namespace Kit.AIHubLib.Services;

/// <summary>
/// Packs exact repeated event messages without losing their occurrence times or source references.
/// The analysis cache and retry checkpoints continue to use individual evidence records.
/// </summary>
public sealed class AuditEvidencePacking
{
    public const int BatchSize = 64;
    public const int SummaryCharacterLimit = 1_024;
    private readonly int[][] _sourceIndices;

    private AuditEvidencePacking(List<EventAnalysisInput> items, int[][] sourceIndices)
    {
        Items = items;
        _sourceIndices = sourceIndices;
    }

    public IReadOnlyList<EventAnalysisInput> Items { get; }

    /// <summary>
    /// Returns counts after which the host may introduce a new batch boundary without
    /// separating a source, a known cross-source finding, or a five-minute group of
    /// observed event times. Existing record/byte limits remain authoritative when
    /// a related group is too large.
    /// </summary>
    public IReadOnlySet<int> CreateIndependentBatchBoundaries(IReadOnlyList<string[]>? correlatedContexts = null)
    {
        var boundaries = Enumerable.Range(1, Math.Max(0, Items.Count - 1)).ToHashSet();
        var sources = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var observations = new List<(DateTimeOffset Time, int Index)>();
        for (int index = 0; index < Items.Count; index++)
        {
            EventAnalysisInput item = Items[index];
            if (string.IsNullOrWhiteSpace(item.LogName) || string.IsNullOrWhiteSpace(item.Provider)
                || !AddTime(item.TimeUtc, index) || item.OccurrenceTimesUtc is { Length: 0 })
            {
                return new HashSet<int>();
            }

            foreach (string time in item.OccurrenceTimesUtc ?? [])
            {
                if (!AddTime(time, index))
                {
                    return new HashSet<int>();
                }
            }

            string source = item.LogName + "\0" + item.Provider;
            if (sources.TryGetValue(source, out int previous))
            {
                KeepTogether(previous, index);
            }
            sources[source] = index;
        }

        var contextParents = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string[] group in correlatedContexts ?? [])
        {
            string? first = null;
            foreach (string context in group)
            {
                string root = FindContext(context);
                if (first is not null)
                {
                    contextParents[root] = FindContext(first);
                }
                first = context;
            }
        }

        // Keep the complete known relationship graph even when its bridging source
        // no longer appears in this window (A-B and B-C still connect A with C).
        var componentSources = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in sources)
        {
            string root = FindContext(source.Key);
            if (componentSources.TryGetValue(root, out int previous))
            {
                KeepTogether(previous, source.Value);
            }
            componentSources[root] = source.Value;
        }

        // Adjacent observations join the whole temporal component, including secondary
        // packed occurrences. This only constrains partitioning; it adds no evidence.
        observations.Sort((left, right) => left.Time.CompareTo(right.Time));
        for (int index = 1; index < observations.Count; index++)
        {
            var previous = observations[index - 1];
            var current = observations[index];
            if (current.Time - previous.Time <= TimeSpan.FromMinutes(5))
            {
                KeepTogether(previous.Index, current.Index);
            }
        }

        return boundaries;

        string FindContext(string context)
        {
            if (!contextParents.TryGetValue(context, out string? parent))
            {
                contextParents[context] = context;
                return context;
            }
            if (!StringComparer.OrdinalIgnoreCase.Equals(context, parent))
            {
                contextParents[context] = parent = FindContext(parent);
            }
            return parent;
        }

        bool AddTime(string text, int index)
        {
            if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset time))
            {
                return false;
            }
            observations.Add((time, index));
            return true;
        }

        void KeepTogether(int left, int right)
        {
            for (int boundary = Math.Min(left, right) + 1; boundary <= Math.Max(left, right); boundary++)
            {
                boundaries.Remove(boundary);
            }
        }
    }

    public static AuditEvidencePacking Create(IReadOnlyList<EventAnalysisInput> inputs)
    {
        var groups = new List<List<int>>();
        var identities = new Dictionary<(int Id, string Log, string Provider, int? Level, string Summary), int>();
        for (int index = 0; index < inputs.Count; index++)
        {
            EventAnalysisInput input = inputs[index];
            var identity = (input.EventId, input.LogName, input.Provider, input.Level, input.Summary);

            // Truncated or missing messages cannot establish that the original records were identical.
            bool canPack = input.Summary.Length is > 0 and < SummaryCharacterLimit && input.OccurrenceTimesUtc is null;
            if (canPack && identities.TryGetValue(identity, out int existing))
            {
                groups[existing].Add(index);
            }
            else
            {
                if (canPack)
                {
                    identities.Add(identity, groups.Count);
                }
                groups.Add([index]);
            }
        }

        var items = new List<EventAnalysisInput>(groups.Count);
        foreach (List<int> group in groups)
        {
            EventAnalysisInput primary = inputs[group[0]];
            items.Add(new EventAnalysisInput
            {
                EventId = primary.EventId,
                LogName = primary.LogName,
                Provider = primary.Provider,
                Level = primary.Level,
                TimeUtc = primary.TimeUtc,
                Summary = primary.Summary,
                OccurrenceTimesUtc = group.Count > 1 ? group.Select(index => inputs[index].TimeUtc).ToArray() : primary.OccurrenceTimesUtc,
            });
        }

        return new(items, groups.Select(group => group.ToArray()).ToArray());
    }

    public HashSet<string> ExpandReferences(IEnumerable<string> references) => references
        .SelectMany(reference => _sourceIndices[Parse(reference)].Select(Format))
        .ToHashSet(StringComparer.Ordinal);

    public AuditIssue RestoreIssue(AuditIssue issue)
    {
        var restored = AuditAnalysisCache.Project(issue, reference => Format(_sourceIndices[Parse(reference)][0]));
        restored.RelatedEventRefs = ExpandReferences(issue.RelatedEventRefs.Append(issue.EventRef)
            .Concat(AuditAnalysisCache.GetNarrativeReferences(issue))).Order(StringComparer.Ordinal).ToList();
        restored.Occurrences = restored.RelatedEventRefs.Count;
        return restored;
    }

    public AuditIssueContainer RestoreBatch(AuditIssueContainer batch) => new()
    {
        Issues = batch.Issues.Select(RestoreIssue).ToList(),
    };

    private int Parse(string reference)
    {
        if (reference is not null && reference.StartsWith("item-", StringComparison.Ordinal)
            && int.TryParse(reference.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out int index)
            && index > 0 && index <= _sourceIndices.Length
            && string.Equals(reference, Format(index - 1), StringComparison.Ordinal))
        {
            return index - 1;
        }

        throw new ArgumentException("The reference is not assigned to a packed input.", nameof(reference));
    }

    private static string Format(int index) => "item-" + (index + 1).ToString("D6", CultureInfo.InvariantCulture);
}
