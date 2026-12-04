# AI Hub execution and scan performance

Trace scan requests from `src/settings-ui/Settings.UI/Helpers/AiHubAuditAnalysisService.cs` into
`TaskAiEngine` before changing scheduling. Inspect the current diagnostics and
distinguish packing, queueing, model generation, validation and cleanup time.
Read active user scans without restarting them or rewriting their configuration.

- Follow the [Codex subagent guidance](https://developers.openai.com/codex/multi-agent):
  parallelize independent bounded inputs and merge validated worker results.
  Kit owns worker admission, shared deadlines, cancellation and result auditing.
  Native Codex delegation is a separate capability; do not turn it on to bypass
  these boundaries. Pi and Codex must retain the same host scheduling semantics.
- Batch balancing is opt-in for mergeable tasks. Honor service and task limits,
  avoid tiny extra requests, preserve opaque IDs, related evidence, packed occurrence
  groups and payload caps. Do not split correlated evidence merely to fill every
  worker slot. Keep single-record tasks on one worker. Do not change
  the user's model or effort to claim a scheduling speedup.
- Changes to scan partitioning must invalidate incompatible analysis/retry caches.
  Partial, cancelled or fallback results must not become completed primary-model
  coverage. Verify actual concurrent workers and complete, unique input coverage.
- Runtime `chains/security-audit/AGENTS.md` comes from `TaskPolicyDefaults` through
  `SecurityPolicyService`; this file is contributor guidance. Retain exact shipped
  defaults for migration, preserve edited policies byte-for-byte, and test BOM,
  line endings and repeat initialization.
- Build projects sharing outputs sequentially with `tools/build/build.ps1`, then
  run `x64/Debug/tests/AiHub/Kit.AiHub.UnitTests.exe`. Settings' full test wrapper
  temporarily replaces per-user files and requires Kit to be stopped. During a
  live scan, build it and run only inspected, isolated helper tests; do not bypass
  its stop guard to run the full suite. Report synthetic and live timings separately.

- Treat Windows event levels as evidence metadata, not a High-risk rule. Match
  provider and log as well as event ID, separate affected components, and assess
  impact and recovery. Local fallbacks and history must not override a completed
  contextual AI judgment solely because its evidence is Critical/Error. Version
  risk semantics and keep old reports explicitly pending re-audit when their
  original AI grade cannot be recovered. Test provider collisions and real examples
  such as application crashes, Windows Search and virtual-switch errors.
