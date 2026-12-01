using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Kit.Settings.UI;
using Kit.Settings.UI.Controls;
using Kit.Settings.UI.Library;
using Kit.Settings.UI.Services;
using Kit.Settings.UI.Views;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

// Runs inside the existing isolated TypographySmoke apphost. These checks exercise
// real Loaded/Unloaded and binding changes without saving settings or starting work.
internal static class UiLifecycleRegressionChecks
{
    private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;

    public static async Task RunAsync(DashboardPage page, Action<string> log)
    {
        await VerifyHomeReturns(page, log);
        var root = (Grid)page.Content;
        // Keep the fixture inside the live viewport at full opacity. Rendering
        // lifecycle notifications can differ for visually suppressed elements.
        var host = new StackPanel
        {
            Width = 420,
            Height = 320,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(12),
            Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(255, 128, 128, 128)),
            IsHitTestVisible = false,
        };
        Grid.SetRow(host, 1);
        root.Children.Add(host);
        try
        {
            await WaitUntil(() => host.IsLoaded && host.ActualWidth == 420 && host.ActualHeight == 320, "Visible lifecycle fixture is arranged in the live viewport");
            var hostBounds = host.TransformToVisual(page.XamlRoot.Content).TransformBounds(new Windows.Foundation.Rect(0, 0, host.ActualWidth, host.ActualHeight));
            log($"UI_LIFECYCLE fixture bounds={hostBounds}, viewport={page.XamlRoot.Size}, opacity={host.Opacity}");
            Require(hostBounds.Left >= 0 && hostBounds.Top >= 0 && hostBounds.Right <= page.XamlRoot.Size.Width && hostBounds.Bottom <= page.XamlRoot.Size.Height,
                "Lifecycle fixture fits completely inside the Settings viewport.");
            await VerifyIcons(host, log);
            await VerifyLocalization(host);
            await VerifyStructure(host, page);
        }
        finally
        {
            root.Children.Remove(host);
        }
    }

    private static async Task VerifyIcons(Panel host, Action<string> log)
    {
        // The existing fixture supplies valid packaged icon paths; use two paths
        // while keeping one item and its Image alive to exercise x:Bind updates.
        var sourcePage = (DashboardPage)Kit.Settings.UI.Services.NavigationService.Frame.Content;
        string[] paths = sourcePage.ViewModel.QuickAccessItems.Select(item => item.Icon).Distinct().Take(2).ToArray();
        Require(paths.Length == 2, "Icon regression needs two distinct packaged fixture icons.");
        var item = new QuickAccessItem { Title = "Lifecycle fixture", Icon = paths[0], Visible = true };
        var list = new QuickAccessList { IsCompact = true, ItemsSource = new[] { item } };
        host.Children.Add(list);
        await WaitUntil(() => Descendants(list).OfType<Image>().Any(image => image.IsLoaded && image.Source is WriteableBitmap bitmap && bitmap.PixelWidth > 0), "First icon image opens");
        var image = Descendants(list).OfType<Image>().Single();
        int ThemeSubscriptionCount() => ((System.Collections.ICollection)typeof(QuickAccessList)
            .GetField("_themeSubscriptions", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(list)).Count;
        int initialSubscriptionCount = ThemeSubscriptionCount();
        Require(initialSubscriptionCount > 0, "A mounted icon list observes its actual theme ancestors.");
        var original = image.Source;
        var refresh = typeof(QuickAccessList).GetMethod("RefreshVisualIcons", PrivateStatic);
        refresh.Invoke(null, new object[] { list });
        refresh.Invoke(null, new object[] { list });
        Require(ReferenceEquals(original, image.Source), "Late recovery does not replace an already refreshed surface in the same mount.");

        await UnmountIconList(host, list, image, "Unmount releases ancestor subscriptions");
        Require(ReferenceEquals(original, image.Source), "Unmount retains the decoded CPU-backed source.");
        host.Children.Add(list);
        await NextRendering(() => image.IsLoaded);
        Require(ThemeSubscriptionCount() == initialSubscriptionCount, "Remount restores one theme subscription per ancestor without duplicates.");
        var remounted = image.Source;
        Require(ReferenceEquals(original, remounted) && remounted is WriteableBitmap { PixelWidth: > 0, PixelHeight: > 0 }, "First remounted frame retains its ready CPU-backed source without decoding again.");
        await RequirePaintedIcons(new[] { image }, (FrameworkElement)App.GetSettingsWindow().Content, "remount", log);

        item.Icon = paths[1];
        await WaitUntil(() => image.Source is WriteableBitmap { PixelWidth: > 0 } && SourceUri(image) == new Uri(paths[1]), "Same-item Icon binding refreshes the displayed source");
        var changed = image.Source;
        var themeRoot = (FrameworkElement)App.GetSettingsWindow().Content;
        ElementTheme originalRootTheme = themeRoot.RequestedTheme;
        int listThemeEvents = 0;
        int imageThemeEvents = 0;
        string ThemeState()
        {
            object states = typeof(QuickAccessList).GetField("IconStates", PrivateStatic).GetValue(null);
            object[] lookup = { image, null };
            bool found = (bool)states.GetType().GetMethod("TryGetValue").Invoke(states, lookup);
            object cachedTheme = found ? lookup[1].GetType().GetProperty("Theme").GetValue(lookup[1]) : null;
            return $"root requested/actual={themeRoot.RequestedTheme}/{themeRoot.ActualTheme}, list requested/actual={list.RequestedTheme}/{list.ActualTheme}, image requested/actual={image.RequestedTheme}/{image.ActualTheme}, cachedTheme={cachedTheme}, imageLoaded={image.IsLoaded}, sourceChanged={!ReferenceEquals(changed, image.Source)}, events list/image={listThemeEvents}/{imageThemeEvents}";
        }
        void ListThemeChanged(FrameworkElement sender, object args)
        {
            listThemeEvents++;
            log("ICON_THEME list event: " + ThemeState());
        }
        void ImageThemeChanged(FrameworkElement sender, object args)
        {
            imageThemeEvents++;
            log("ICON_THEME image event: " + ThemeState());
        }
        list.ActualThemeChanged += ListThemeChanged;
        image.ActualThemeChanged += ImageThemeChanged;
        try
        {
            log("ICON_THEME before: " + ThemeState());
            for (DependencyObject ancestor = image; ancestor != null; ancestor = VisualTreeHelper.GetParent(ancestor))
            {
                if (ancestor is FrameworkElement element)
                    log($"ICON_THEME ancestor {element.GetType().Name} name={element.Name} requested/actual={element.RequestedTheme}/{element.ActualTheme}");
            }
            // Exercise the actual Settings theme path: the window content root
            // changes theme and descendants inherit it without local overrides.
            ElementTheme targetTheme = image.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
            themeRoot.RequestedTheme = targetTheme;
            log("ICON_THEME assigned: " + ThemeState());
            await WaitUntil(() => themeRoot.ActualTheme == targetTheme && list.ActualTheme == targetTheme && image.ActualTheme == targetTheme, "The changed Settings root theme reaches the loaded icon image");
            await WaitUntil(() => Equals(IconStateProperty(image, "Theme"), targetTheme), "A theme change refreshes the retained surface even when WinUI omits its event");
            Require(ReferenceEquals(changed, image.Source), "Theme changes retain decoded pixels and never clear the source.");
            await NextRendering(() => image.IsLoaded);
            await RequirePaintedIcons(new[] { image }, themeRoot, "theme", log);
            var themed = image.Source;
            refresh.Invoke(null, new object[] { list });
            Require(ReferenceEquals(themed, image.Source), "Theme recovery is also idempotent after the new theme is applied.");
        }
        finally
        {
            log("ICON_THEME final: " + ThemeState());
            themeRoot.RequestedTheme = originalRootTheme;
            list.ActualThemeChanged -= ListThemeChanged;
            image.ActualThemeChanged -= ImageThemeChanged;
        }
        await UnmountIconList(host, list, image, "Theme restoration followed by unmount releases all ancestor callbacks");
        item.Icon = paths[0];
        item.Icon = paths[1];
        Require(ReferenceEquals(changed, image.Source), "A replaced pending request keeps the last decoded source while unloaded.");
        host.Children.Add(list);
        await NextRendering(() => image.IsLoaded);
        Require(SourceUri(image) == new Uri(paths[1]) && ReferenceEquals(changed, image.Source), "An obsolete path load cannot replace a newer request for the cached icon.");
        await UnmountIconList(host, list, image, "Icon fixture unloaded before changing its path");
        item.Icon = paths[0];
        await WaitUntil(() => SourceUri(image) == new Uri(paths[0]) && !ReferenceEquals(changed, image.Source), "A path changed while unloaded is decoded into the cache");
        var hiddenSource = image.Source;
        host.Children.Add(list);
        await NextRendering(() => image.IsLoaded);
        Require(ReferenceEquals(hiddenSource, image.Source), "Return presents the path prepared while unloaded without a second decode.");
        await RequirePaintedIcons(new[] { image }, themeRoot, "hidden path update", log);
        host.Children.Remove(list);
        await VerifyFailedPathRecovery(host, paths[0], log);
    }

    private static async Task VerifyFailedPathRecovery(Panel host, string existingIcon, Action<string> log)
    {
        string fixtureName = "KitIconRecovery-" + Guid.NewGuid().ToString("N") + ".png";
        string fixturePath = Path.Combine(AppContext.BaseDirectory, fixtureName);
        string fixtureUri = "ms-appx:///" + fixtureName;
        var item = new QuickAccessItem { Title = "Recovery fixture", Icon = fixtureUri, Visible = true };
        var list = new QuickAccessList { IsCompact = true, ItemsSource = new[] { item } };
        bool created = false;
        Require(!File.Exists(fixturePath), "Recovery fixture starts with an absent uniquely named resource.");
        host.Children.Add(list);
        try
        {
            await WaitUntil(() => Descendants(list).OfType<Image>().Any(image => image.IsLoaded && IconStateProperty(image, "RequestedUri") != null), "Missing-resource icon starts its first request");
            var image = Descendants(list).OfType<Image>().Single();
            void LogRecoveryState(string phase) => log($"ICON_RECOVERY {phase}: uri={fixtureUri}, fileExists={File.Exists(fixturePath)}, imageLoaded={image.IsLoaded}, listLoaded={list.IsLoaded}, sameImage={Descendants(list).OfType<Image>().Any(current => ReferenceEquals(current, image))}, mounted={IconStateProperty(image, "Mounted")}, generation={IconStateProperty(image, "Generation")}, pending={IconStateProperty(image, "LoadCancellation") != null}, requested={IconStateProperty(image, "RequestedUri")}, successful={SourceUri(image)}, source={image.Source?.GetType().Name ?? "null"}");
            await WaitUntil(() => IconStateProperty(image, "LoadCancellation") == null, "Missing-resource request finishes without an automatic retry loop");
            long failedGeneration = (long)IconStateProperty(image, "Generation");
            Require(image.Source == null && SourceUri(image) == null, "The missing resource has not produced an invented successful source.");
            LogRecoveryState("initial failure finished");

            string originalPath = Path.Combine(AppContext.BaseDirectory, new Uri(existingIcon).AbsolutePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            File.Copy(originalPath, fixturePath, overwrite: false);
            created = true;
            var refresh = typeof(QuickAccessList).GetMethod("RefreshVisualIcons", PrivateStatic);
            refresh.Invoke(null, new object[] { list });
            refresh.Invoke(null, new object[] { list });
            Require((long)IconStateProperty(image, "Generation") == failedGeneration && IconStateProperty(image, "LoadCancellation") == null,
                "Restoring a resource does not turn same-mount refreshes into retries.");

            await UnmountIconList(host, list, image, "Failed icon leaves its first mount");
            LogRecoveryState("Unloaded event completed");
            host.Children.Add(list);
            LogRecoveryState("readded after unload");
            try
            {
                await WaitUntil(() => image.IsLoaded && image.Source is WriteableBitmap { PixelWidth: > 0, PixelHeight: > 0 }
                    && SourceUri(image) == new Uri(fixtureUri), "A later explicit mount recovers the same URI after the resource becomes available");
            }
            finally
            {
                LogRecoveryState("after recovery wait");
            }
            Require((long)IconStateProperty(image, "Generation") == failedGeneration + 1, "The recovery mount issues exactly one new generation for the failed URI.");
            await NextRendering(() => image.IsLoaded);
            await RequirePaintedIcons(new[] { image }, (FrameworkElement)App.GetSettingsWindow().Content, "same URI recovery", log);
        }
        finally
        {
            host.Children.Remove(list);
            if (created) File.Delete(fixturePath);
        }
    }

    private static async Task UnmountIconList(Panel host, QuickAccessList list, Image image, string description)
    {
        Require(image.IsLoaded && list.IsLoaded, description + ": the fixture starts mounted.");
        var unloaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RoutedEventHandler onUnloaded = (_, _) => unloaded.TrySetResult();
        image.Unloaded += onUnloaded;
        try
        {
            host.Children.Remove(list);
            // IsLoaded can already be false before the Unloaded callbacks run.
            // Readding in that same turn can coalesce the two lifetime changes;
            // await the actual event before exercising a later explicit mount.
            await unloaded.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await WaitUntil(() => !image.IsLoaded && !list.IsLoaded && Equals(IconStateProperty(image, "Mounted"), false)
                && ((System.Collections.ICollection)typeof(QuickAccessList).GetField("_themeSubscriptions", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(list)).Count == 0,
                description);
        }
        finally
        {
            image.Unloaded -= onUnloaded;
        }
    }

    internal static object IconStateProperty(Image image, string property)
    {
        object states = typeof(QuickAccessList).GetField("IconStates", PrivateStatic).GetValue(null);
        object[] lookup = { image, null };
        return (bool)states.GetType().GetMethod("TryGetValue").Invoke(states, lookup)
            ? lookup[1].GetType().GetProperty(property).GetValue(lookup[1]) : null;
    }

    internal static Uri SourceUri(Image image) => IconStateProperty(image, "Uri") as Uri;

    private static async Task NextRendering(Func<bool> ready)
    {
        var frame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<object> rendering = (_, _) => { if (ready()) frame.TrySetResult(); };
        CompositionTarget.Rendering += rendering;
        try { await frame.Task.WaitAsync(TimeSpan.FromSeconds(5)); }
        finally { CompositionTarget.Rendering -= rendering; }
    }

    private static async Task VerifyHomeReturns(DashboardPage page, Action<string> log)
    {
        var quick = (QuickAccessList)page.FindName("QuickAccessItemsControl");
        void LogColdIcons(string phase)
        {
            var actualImages = Descendants(quick).OfType<Image>().ToArray();
            log($"HOME_COLD_ICONS {phase}: items={page.ViewModel.QuickAccessItems.Count}, visibleItems={page.ViewModel.VisibleQuickAccessItemsCount}, images={actualImages.Length}, compact={quick.IsCompact}, loaded={quick.IsLoaded}, visibility={quick.Visibility}, size={quick.ActualWidth}x{quick.ActualHeight}");
            foreach (var image in actualImages)
            {
                var source = image.Source as BitmapSource;
                log($"HOME_COLD_ICON {phase}: name={image.Name}, tag={image.Tag}, loaded={image.IsLoaded}, source={image.Source?.GetType().Name ?? "null"}, pixels={source?.PixelWidth}x{source?.PixelHeight}, requested={IconStateProperty(image, "RequestedUri")}, successful={SourceUri(image)}, generation={IconStateProperty(image, "Generation")}, pending={IconStateProperty(image, "LoadCancellation") != null}, mounted={IconStateProperty(image, "Mounted")}, size={image.ActualWidth}x{image.ActualHeight}");
            }
        }
        LogColdIcons("before decode wait");
        try
        {
            await WaitUntil(() => Descendants(quick).OfType<Image>().Count() == page.ViewModel.QuickAccessItems.Count
                && Descendants(quick).OfType<Image>().All(image => image.Source is WriteableBitmap { PixelWidth: > 0, PixelHeight: > 0 }), "Cold Home icons decode before measuring hot returns");
        }
        finally
        {
            LogColdIcons("after decode wait");
        }
        var images = Descendants(quick).OfType<Image>().ToArray();
        Require(images.Length > 0, "Hot-return regression has real module icons to inspect.");
        var sources = images.Select(image => image.Source).ToArray();
        var items = page.ViewModel.QuickAccessItems.ToArray();
        int sourceChanges = 0;
        var tokens = images.Select(image => image.RegisterPropertyChangedCallback(Image.SourceProperty, (_, _) => sourceChanges++)).ToArray();
        var root = (FrameworkElement)App.GetSettingsWindow().Content;
        try
        {
            for (int cycle = 0; cycle < 6; cycle++)
            {
                Type away = cycle % 2 == 0 ? typeof(GeneralPage) : typeof(AwakePage);
                NavigationService.Navigate(away);
                await NextRendering(() => NavigationService.Frame.Content is FrameworkElement { IsLoaded: true } active && active.GetType() == away);
                Require(images.Select((image, index) => ReferenceEquals(image.Source, sources[index])).All(value => value), "Cached Home retains every decoded source while another page is active.");
                NavigationService.Navigate(typeof(DashboardPage));
                await NextRendering(() => page.IsLoaded && ReferenceEquals(NavigationService.Frame.Content, page));
                Require(sourceChanges == 0 && images.SequenceEqual(Descendants(quick).OfType<Image>()) && items.SequenceEqual(page.ViewModel.QuickAccessItems)
                    && images.Select((image, index) => image.IsLoaded && ReferenceEquals(image.Source, sources[index]) && image.Source is WriteableBitmap { PixelWidth: > 0, PixelHeight: > 0 }).All(value => value),
                    "The first Home rendering tick preserves loaded sources, visuals and items with no source-reset interval.");
                await RequirePaintedIcons(images, root, "hot return " + cycle, log);
            }
        }
        finally
        {
            for (int index = 0; index < images.Length; index++) images[index].UnregisterPropertyChangedCallback(Image.SourceProperty, tokens[index]);
        }
        log("HOME_HOT_RETURN 6 General/Awake cycles: first rendering tick, zero source changes, retained decoded pixels and painted icons PASS; no decode wait or source repair on return.");
    }

    private static async Task RequirePaintedIcons(Image[] images, FrameworkElement root, string context, Action<string> log)
    {
        var frame = new RenderTargetBitmap();
        await frame.RenderAsync(root);
        var buffer = await frame.GetPixelsAsync();
        var pixels = new byte[buffer.Length];
        using (var reader = Windows.Storage.Streams.DataReader.FromBuffer(buffer)) reader.ReadBytes(pixels);
        foreach (var image in images)
        {
            var bounds = image.TransformToVisual(root).TransformBounds(new Windows.Foundation.Rect(0, 0, image.ActualWidth, image.ActualHeight));
            Require(bounds.Width > 0 && bounds.Height > 0 && bounds.Left >= 0 && bounds.Top >= 0 && bounds.Right <= root.ActualWidth + 1 && bounds.Bottom <= root.ActualHeight + 1,
                context + ": icon lies in the visible viewport.");
            double scaleX = frame.PixelWidth / root.ActualWidth, scaleY = frame.PixelHeight / root.ActualHeight;
            int left = Math.Clamp((int)Math.Floor(bounds.Left * scaleX), 0, frame.PixelWidth - 1);
            int top = Math.Clamp((int)Math.Floor(bounds.Top * scaleY), 0, frame.PixelHeight - 1);
            int right = Math.Clamp((int)Math.Ceiling(bounds.Right * scaleX), left, frame.PixelWidth);
            int bottom = Math.Clamp((int)Math.Ceiling(bounds.Bottom * scaleY), top, frame.PixelHeight);
            int background = (top * frame.PixelWidth + left) * 4, distinct = 0;
            for (int y = top; y < bottom; y++)
                for (int x = left; x < right; x++)
                {
                    int offset = (y * frame.PixelWidth + x) * 4;
                    int delta = Math.Max(Math.Abs(pixels[offset] - pixels[background]), Math.Max(Math.Abs(pixels[offset + 1] - pixels[background + 1]), Math.Abs(pixels[offset + 2] - pixels[background + 2])));
                    if (pixels[offset + 3] >= 32 && delta >= 24) distinct++;
                }
            log($"ICON_PAINT {context}: uri={SourceUri(image)}, bounds={bounds}, distinctPixels={distinct}");
            Require(distinct >= 8, context + ": the first captured frame contains the icon pixels, not just a decoded source.");
        }
    }

    private static async Task VerifyLocalization(Panel host)
    {
        var text = new TextBlock();
        RuntimeLocalization.SetUid(text, "DashboardIntro");
        string localized = text.Text;
        Require(!string.IsNullOrEmpty(localized), "Localization fixture resolves its resource before Loaded.");
        text.Text = "XAML initialization override";
        host.Children.Add(text);
        await WaitUntil(() => text.IsLoaded && text.Text == localized, "First Loaded repairs an initialization override");
        var apply = typeof(RuntimeLocalization).GetMethod("Apply", PrivateStatic, null, new[] { typeof(DependencyObject) }, null);
        text.Text = "Cached-page probe";
        host.Children.Remove(text);
        await WaitUntil(() => !text.IsLoaded, "Localized fixture unloaded");
        host.Children.Add(text);
        await WaitUntil(() => text.IsLoaded, "Localized fixture remounted");
        apply.Invoke(null, new object[] { text });
        Require(text.Text == "Cached-page probe", "Unchanged-language remount and appearance discovery skip repeated property work.");

        string language = RuntimeLocalization.AppliedLanguage;
        try
        {
            AppearanceService.RequestLanguage(RuntimeLocalization.EffectiveLanguage == "zh-CN" ? "en-US" : "zh-CN");
            await AppearanceService.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(15));
            Require(text.Text != "Cached-page probe" && text.Text != localized, "Changing language immediately refreshes existing targets.");
            RuntimeLocalization.SetUid(text, string.Empty);
            text.Text = "UID replacement probe";
            RuntimeLocalization.SetUid(text, "DashboardIntro");
            Require(text.Text != "UID replacement probe", "Removing and restoring the same UID invalidates the element version.");
        }
        finally
        {
            AppearanceService.RequestLanguage(language);
            await AppearanceService.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(15));
            host.Children.Remove(text);
        }
    }

    private static async Task VerifyStructure(Panel host, DashboardPage page)
    {
        string expected = ((FontFamily)Application.Current.Resources["KitUiFontFamily"]).Source;
        var first = new TextBlock { Text = "First", FontFamily = new FontFamily("Arial") };
        var nested = new StackPanel();
        nested.Children.Add(first);
        host.Children.Add(nested);
        await WaitUntil(() => first.IsLoaded && first.FontFamily.Source == expected && Idle(), "New dynamic subtree is discovered");

        var replacement = new TextBlock { Text = "Replacement", FontFamily = new FontFamily("Arial") };
        nested.Children[0] = replacement;
        await WaitUntil(() => replacement.IsLoaded && replacement.FontFamily.Source == expected && Idle(), "Same-count child replacement is discovered");

        // Text is now a known leaf: an ordinary layout update must not re-run
        // appearance discovery on it. The configured font is restored below.
        replacement.FontFamily = new FontFamily("Courier New");
        var elementTable = typeof(AppearanceService).GetField("Elements", PrivateStatic).GetValue(null);
        object[] lookup = { replacement, null };
        Require((bool)elementTable.GetType().GetMethod("TryGetValue").Invoke(elementTable, lookup), "Fixture is tracked by appearance discovery.");
        var version = lookup[1].GetType().GetProperty("Value");
        version.SetValue(lookup[1], -1L);
        for (int index = 0; index < 60; index++) replacement.Text = "Layout value " + index;
        await Task.Delay(300);
        await WaitUntil(Idle, "Ordinary layout settles without rediscovery");
        Require((long)version.GetValue(lookup[1]) == -1 && replacement.FontFamily.Source == "Courier New", "Unchanged visual structure does not revisit leaf appearance properties.");
        host.Children.Remove(nested);
        await WaitUntil(() => !nested.IsLoaded, "Cached subtree unloaded");
        host.Children.Add(nested);
        await WaitUntil(() => nested.IsLoaded && Idle(), "Cached subtree remounted");
        Require((long)version.GetValue(lookup[1]) == -1, "Cached subtree remount does not rediscover its unchanged leaves.");
        version.SetValue(lookup[1], AppearanceService.CurrentVersion);
        replacement.FontFamily = new FontFamily(expected);
        var late = new TextBlock { Text = "Late", FontFamily = new FontFamily("Arial") };
        nested.Children.Add(late);
        await WaitUntil(() => late.IsLoaded && late.FontFamily.Source == expected && Idle(), "Container remains observable after a cached remount");

        var popupText = new TextBlock { Text = "Popup", FontFamily = new FontFamily("Arial") };
        RuntimeLocalization.SetUid(popupText, "DashboardIntro");
        var popup = new Popup { XamlRoot = page.XamlRoot, Child = popupText, IsOpen = true };
        var settings = SettingsRepository<GeneralSettings>.GetInstance(SettingsUtils.Default).SettingsConfig;
        string originalFamily = settings.UiFontFamily;
        string originalLanguage = RuntimeLocalization.AppliedLanguage;
        string originalText = popupText.Text;
        try
        {
            await WaitUntil(() => popupText.IsLoaded && popupText.FontFamily.Source == expected && Idle(), "New popup content is discovered");
            popup.IsOpen = false;
            await WaitUntil(() => !popupText.IsLoaded, "Same popup closes before changing appearance");
            settings.UiFontFamily = originalFamily == GeneralSettings.NotoSansScUiFontFamily ? "system" : GeneralSettings.NotoSansScUiFontFamily;
            AppearanceService.RequestApply();
            AppearanceService.RequestLanguage(RuntimeLocalization.EffectiveLanguage == "zh-CN" ? "en-US" : "zh-CN");
            await AppearanceService.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(15));
            string changedFamily = ((FontFamily)Application.Current.Resources["KitUiFontFamily"]).Source;
            Require(changedFamily != expected, "Popup regression changes the configured font family in memory.");
            popup.IsOpen = true;
            await WaitUntil(() => popupText.IsLoaded && popupText.FontFamily.Source == changedFamily
                && popupText.Text != originalText && popupText.Language == RuntimeLocalization.EffectiveLanguage && Idle(),
                "Reopened same popup receives current font and language after being closed during the change");
        }
        finally
        {
            popup.IsOpen = false;
            settings.UiFontFamily = originalFamily;
            AppearanceService.RequestApply();
            AppearanceService.RequestLanguage(originalLanguage);
            await AppearanceService.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(15));
            host.Children.Remove(nested);
        }
    }

    private static bool Idle()
    {
        var type = typeof(AppearanceService);
        return type.GetField("discoveryScan", PrivateStatic).GetValue(null) == null
            && type.GetField("structureScan", PrivateStatic).GetValue(null) == null
            && !(bool)type.GetField("scanFollowupRequested", PrivateStatic).GetValue(null)
            && (type.GetField("layoutDiscoveryTimer", PrivateStatic).GetValue(null) is not DispatcherQueueTimer timer || !timer.IsRunning);
    }

    private static async Task WaitUntil(Func<bool> condition, string description)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!condition())
        {
            if (DateTime.UtcNow >= deadline) throw new InvalidOperationException("Timed out: " + description);
            await Task.Delay(20);
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
