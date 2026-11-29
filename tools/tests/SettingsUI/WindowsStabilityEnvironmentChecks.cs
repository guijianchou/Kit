using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Kit.AIHubLib.Models;
using Kit.Settings.UI.Helpers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Windows.Foundation;

internal static class WindowsStabilityEnvironmentChecks
{
    internal static async Task RunAsync(Panel renderHost, string output)
    {
        var end = DateTimeOffset.Now;
        const string machine = "OS: Microsoft Windows NT 10.0.26100.0 · Architecture: X64 · SystemManufacturer: Fixture vendor"
            + " · BIOSVersion: Private BIOS detail · BaseBoardProduct: Fixture board · CPU: Synthetic processor · RAM: 32 GB"
            + " · RegisteredDisplayDrivers: Fixture GPU 123.4 · DefaultAudioRenderEndpoint: Private audio device";
        var source = new WeeklyReportSource(WeeklyReportMode.Full, "fixture", "evidence", "", null, null, false, false,
            "fixture-model", "primary", "fixture-identity");
        var review = new WeeklyReportReview
        {
            AssessmentZh = "合成复核结论", AssessmentEn = "Synthetic complete review", UsedModel = "fixture-model", UsedRoute = "primary",
            Findings = [new() { Priority = "High" }, new() { Priority = "Medium" }, new() { Priority = "Low" }],
        };
        var data = new WindowsStabilityReportData("Synthetic layout check", "Investigate", "Fixture only", machine,
            end.AddDays(-7), end, end.AddDays(-14), end.AddDays(-7), [], [], [], [], [], [], [], [], [], [])
        { CurrentComplete = true, WeeklySource = source, WeeklyReview = review };
        var build = typeof(WindowsStabilityDashboardRenderer).GetMethod("Build", BindingFlags.Static | BindingFlags.NonPublic);
        foreach (bool english in new[] { false, true })
        {
            foreach (string cpu in new[] { new string('W', 720), string.Concat(Enumerable.Repeat("合成处理器名称", 60)) })
            {
                string longMachine = machine.Replace("Synthetic processor", cpu, StringComparison.Ordinal);
                var canvas = Build(data with { Machine = longMachine }, english);
                Attach(canvas);
                try
                {
                    var environment = canvas.Children.OfType<TextBlock>().Single(item => item.Name == "EnvironmentInformation");
                    Check(environment.Text.StartsWith("Windows (build 26100) · X64 · CPU: ", StringComparison.Ordinal)
                        && environment.Text.EndsWith("… · RAM: 32 GB", StringComparison.Ordinal)
                        && !environment.Text.Contains("BIOS", StringComparison.Ordinal)
                        && !environment.Text.Contains("audio", StringComparison.Ordinal)
                        && !environment.Text.Contains("GPU", StringComparison.Ordinal)
                        && !environment.IsTextTrimmed,
                        "Only bounded OS, architecture, CPU and existing RAM belong in the header; device details must stay out.");
                    var last = environment.ContentEnd.GetCharacterRect(LogicalDirection.Backward);
                    Check(last.Bottom <= environment.ActualHeight + 1,
                        "The last environment line must fit within the measured text height.");
                    for (int offset = 0; offset < environment.Text.Length; offset++)
                    {
                        var position = environment.ContentStart.GetPositionAtOffset(offset, LogicalDirection.Forward);
                        if (position is null) continue;
                        var bounds = position.GetCharacterRect(LogicalDirection.Forward);
                        Check(bounds.Left >= -1 && bounds.Right <= environment.ActualWidth + 1,
                            "Basic information, including a CPU name without spaces, must stay inside its right boundary.");
                    }
                    double environmentBottom = Canvas.GetTop(environment) + environment.ActualHeight;
                    double headerBottom = ((Border)canvas.Children[0]).ActualHeight;
                    Check(environmentBottom + 20 < headerBottom && canvas.Height > WindowsStabilityDashboardRenderer.ImageHeight,
                        "The header and image must still grow when the bounded basic information needs extra lines.");
                    double firstChartTop = canvas.Children.OfType<Border>().Where(item => item.ActualWidth < 300)
                        .Select(Canvas.GetTop).Where(top => top > headerBottom).Min();
                    Check(firstChartTop > environmentBottom && Canvas.GetLeft(environment) + environment.ActualWidth < 1390,
                        "Basic information must not overlap metric cards or the score card.");
                }
                finally { renderHost.Children.Remove(canvas); }
            }

            var normal = Build(data, english);
            Attach(normal);
            try
            {
                var environment = normal.Children.OfType<TextBlock>().Single(item => item.Name == "EnvironmentInformation");
                Check(environment.Text == "Windows (build 26100) · X64 · CPU: Synthetic processor · RAM: 32 GB",
                    "The ordinary header must show friendly Windows version and only the basic fields.");
                Check(data.Machine == machine, "Header simplification must leave complete stored environment evidence unchanged.");
                var score = normal.Children.OfType<TextBlock>().Single(item => item.Name == "StabilityScore");
                var basis = normal.Children.OfType<TextBlock>().Single(item => item.Name == "StabilityScoreBasis");
                Check(score.Text == "77 / 100" && !score.IsTextTrimmed && !basis.IsTextTrimmed,
                    "One High, Medium and Low finding must reuse existing 15 + 6 + 2 penalties and fit the card.");
            }
            finally { renderHost.Children.Remove(normal); }

            var unknown = Build(data with { Machine = "Unstructured legacy BIOS/audio details" }, english);
            Check(unknown.Children.OfType<TextBlock>().Single(item => item.Name == "EnvironmentInformation").Text
                == (english ? "Basic system information unavailable" : "基本系统信息未采集"),
                "Unknown legacy environment formats must not dump hardware details into the header.");
            var win10 = Build(data with { Machine = "OS: Microsoft Windows NT 10.0.19045.0 · Architecture: X64" }, english);
            Check(win10.Children.OfType<TextBlock>().Single(item => item.Name == "EnvironmentInformation").Text == "Windows (build 19045) · X64",
                "A kernel build must not be used to guess the Windows product name.");

            AssertScore(data, "77 / 100");
            AssertScore(data with { WeeklyReview = review with { Findings = [] } }, "100 / 100");
            AssertScore(data with { WeeklyReview = review with { Findings = Enumerable.Range(0, 12).Select(index =>
                new WeeklyReportFinding { Priority = index < 5 ? "High" : index < 10 ? "Medium" : "Low" }).ToArray() } }, "12 / 100");
            AssertScore(data with { WeeklyReview = review with { Findings = Enumerable.Range(0, 3).Select(_ =>
                new WeeklyReportFinding { Priority = "Low" }).ToArray() } }, "95 / 100");
            foreach (var incomplete in new[]
            {
                data with { CurrentComplete = false },
                data with { WeeklyReview = null },
                data with { WeeklySource = null },
                data with { WeeklySource = source with { Mode = WeeklyReportMode.Fast } },
                data with { WeeklyReview = review with { AssessmentEn = "" } },
                data with { WeeklyReview = review with { UsedModel = "other-model" } },
                data with { WeeklyReview = review with { UsedRoute = "Fallback" } },
                data with { WeeklyReview = review with { Findings = [new() { Priority = "Unknown" }] } },
            }) AssertScore(incomplete, english ? "Unknown" : "未知");

            string suffix = english ? "en-US-dark" : "zh-CN-light";
            var image = await WindowsStabilityDashboardRenderer.RenderAsync(data with { Machine = machine.Replace("Synthetic processor", new string('W', 720), StringComparison.Ordinal) },
                renderHost, dark: english, english: english);
            Check(image.PixelWidth == WindowsStabilityDashboardRenderer.ImageWidth
                && image.PixelHeight > WindowsStabilityDashboardRenderer.ImageHeight && image.PngBytes.Length > 20000,
                "The saved PNG must include wrapped basic information at its measured height.");
            File.WriteAllBytes(Path.Combine(output, $"windows-stability-environment-{suffix}.png"), image.PngBytes);
            var basicImage = await WindowsStabilityDashboardRenderer.RenderAsync(data, renderHost, dark: english, english: english);
            File.WriteAllBytes(Path.Combine(output, $"windows-stability-basic-header-{suffix}.png"), basicImage.PngBytes);

            void AssertScore(WindowsStabilityReportData sample, string expected)
                => Check(Build(sample, english).Children.OfType<TextBlock>().Single(item => item.Name == "StabilityScore").Text == expected,
                    "Scores require complete current coverage and a matching saved Full review with known priorities; otherwise show Unknown.");
        }
        File.AppendAllText(Path.Combine(output, "aihub-ux-smoke.log"),
            "Weekly header: friendly OS, architecture, bounded CPU and existing RAM only; full environment retained; basic text wraps within bounds. Stability score reuses finding penalties, caps and rounding; incomplete coverage/review and unknown priorities remain Unknown PASS.\n");

        Canvas Build(WindowsStabilityReportData sample, bool english)
            => (Canvas)build.Invoke(null, new object[] { sample, false, english, english });

        void Attach(Canvas canvas)
        {
            renderHost.Children.Add(canvas);
            canvas.Measure(new Size(canvas.Width, canvas.Height));
            canvas.Arrange(new Rect(0, 0, canvas.Width, canvas.Height));
            canvas.UpdateLayout();
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
