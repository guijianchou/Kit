# NetMap maintenance

Trace performance through `NetMapLib/RouteProbe.cs` and `NetMapSession.cs` before
changing timing constants or the Settings UI. Keep discovery, continuous MTR
sampling, and asynchronous map enrichment distinct in measurements.

- Preserve the 24-hop limit, bounded ICMP concurrency, per-probe timeout, and one
  active sampling round. Publish completed replies in TTL order without waiting
  for earlier unanswered hops; pending rows must not count as packet loss.
- Cancel and drain speculative probes beyond the first reached destination.
  Preserve shorter/longer route discovery, per-router statistics, and the rule
  that an ICMP timeout alone does not prove the route has grown.
- Keep session and egress generation checks around every diagnostic publication.
  Stop, restart, and egress changes must cancel all probes and prevent stale data
  from replacing the current route. Do not make a callback concurrent merely to
  parallelize network I/O.
- Map enrichment must remain asynchronous and cached. Preserve public-address
  filtering, provider rate limits, and local MMDB precedence; do not trade remote
  query volume for faster ICMP discovery.
- Use deterministic asynchronous probe gates for scheduling/cancellation tests.
  Run the NetMap unit test executable after building the project. Separate
  synthetic timing results from real ICMP and external GeoIP timings.
- Build projects that share native/ManagedCommon outputs sequentially. From the
  repository root, use `tools/build/build.ps1 -Platform x64 -Configuration Debug
  -Path src/modules/NetMap/NetMap.UnitTests /restore`, then run
  `x64/Debug/tests/NetMap/NetMap.UnitTests.exe --report-trx`.
