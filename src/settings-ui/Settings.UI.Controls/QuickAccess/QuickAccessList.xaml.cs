// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using ManagedCommon;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace Kit.Settings.UI.Controls
{
    public sealed partial class QuickAccessList : UserControl
    {
        private static readonly ConditionalWeakTable<Image, IconState> IconStates = new();
        private static int _nextDiagnosticId;
        private readonly int _diagnosticId = Interlocked.Increment(ref _nextDiagnosticId);
        private readonly List<(FrameworkElement Element, long Token)> _themeSubscriptions = new();
        private bool _themeRefreshQueued;
        private int _themeObservationGeneration;
        private int _mountCount;
        private int _reusedMounts;
        private int _decodeStarts;
        private int _decodeRetries;
        private int _decodeFailures;

        public QuickAccessList()
        {
            this.InitializeComponent();
            Loaded += OnQuickAccessListLoaded;
            Unloaded += OnQuickAccessListUnloaded;
            ActualThemeChanged += OnActualThemeChanged;
        }

        public object ItemsSource
        {
            get => (object)GetValue(ItemsSourceProperty);
            set => SetValue(ItemsSourceProperty, value);
        }

        public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(nameof(ItemsSource), typeof(object), typeof(QuickAccessList), new PropertyMetadata(null));

        public double LabelFontSize
        {
            get => (double)GetValue(LabelFontSizeProperty);
            set => SetValue(LabelFontSizeProperty, value);
        }

        public static readonly DependencyProperty LabelFontSizeProperty = DependencyProperty.Register(
            nameof(LabelFontSize), typeof(double), typeof(QuickAccessList), new PropertyMetadata(14d));

        public bool IsCompact
        {
            get => (bool)GetValue(IsCompactProperty);
            set => SetValue(IsCompactProperty, value);
        }

        public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
            nameof(IsCompact), typeof(bool), typeof(QuickAccessList), new PropertyMetadata(false));

        public bool IsTileMode(bool isCompact) => !isCompact;

        private void QuickAccessIcon_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is Image image)
            {
                var state = IconStates.GetValue(image, _ => new IconState());
                state.Owner = this;
                if (!state.ObservingPath)
                {
                    state.ObservingPath = true;
                    image.RegisterPropertyChangedCallback(FrameworkElement.TagProperty, OnIconPathChanged);
                    image.ActualThemeChanged += OnIconThemeChanged;
                }

                bool remounted = !state.Mounted;
                state.Mounted = true;
                ApplyFreshIconSource(image, refreshSurface: remounted);
            }
        }

        private void QuickAccessIcon_Unloaded(object sender, RoutedEventArgs e)
        {
            if (sender is Image image && IconStates.TryGetValue(image, out var state))
            {
                // The decoded CPU buffer stays with this cached Image. The next
                // mount invalidates its surface without clearing the visible source.
                state.Mounted = false;
            }
        }

        private static void OnIconPathChanged(DependencyObject sender, DependencyProperty property)
        {
            if (sender is Image image)
            {
                ApplyFreshIconSource(image);
            }
        }

        private static void OnIconThemeChanged(FrameworkElement sender, object args)
        {
            if (sender is Image { IsLoaded: true } image)
            {
                ApplyFreshIconSource(image);
            }
        }

        private void QuickAccessIcon_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
        {
            if (sender is Image image && image.IsLoaded)
            {
                ApplyFreshIconSource(image);
            }
        }

        private void OnQuickAccessListLoaded(object sender, RoutedEventArgs e)
        {
            ObserveThemeAncestors();
            _mountCount++;
            int generation = _themeObservationGeneration;
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (IsLoaded && generation == _themeObservationGeneration)
                {
                    LogIconSummary("mounted");
                }
            });
        }

        private void OnQuickAccessListUnloaded(object sender, RoutedEventArgs e)
        {
            LogIconSummary("unmounted");
            _themeObservationGeneration++;
            _themeRefreshQueued = false;
            foreach (var subscription in _themeSubscriptions)
            {
                subscription.Element.UnregisterPropertyChangedCallback(RequestedThemeProperty, subscription.Token);
            }

            _themeSubscriptions.Clear();
        }

        private void LogIconSummary(string phase)
        {
            // Lifetime counters distinguish retained pixels from a fresh decode without
            // walking the visual tree or logging every icon/layout callback.
            string summary = $"QA_ICONS: instance={_diagnosticId}, mount={_mountCount}, phase={phase}, reusedMounts={_reusedMounts}, decodeStarts={_decodeStarts}, retries={_decodeRetries}, failures={_decodeFailures}";
            _ = Task.Run(() => Logger.LogInfo(summary));
        }

        private void OnActualThemeChanged(FrameworkElement sender, object args)
        {
            if (IsLoaded)
            {
                QueueThemeRefresh();
            }
        }

        private void ObserveThemeAncestors()
        {
            if (_themeSubscriptions.Count != 0)
            {
                return;
            }

            // WinUI can update inherited ActualTheme without raising its event
            // on dynamically mounted descendants. Observe the explicit theme
            // sources once per mount, without adding work to ordinary layout.
            for (DependencyObject? ancestor = this; ancestor != null; ancestor = VisualTreeHelper.GetParent(ancestor))
            {
                if (ancestor is FrameworkElement element)
                {
                    long token = element.RegisterPropertyChangedCallback(RequestedThemeProperty, OnRequestedThemeChanged);
                    _themeSubscriptions.Add((element, token));
                }
            }
        }

        private void OnRequestedThemeChanged(DependencyObject sender, DependencyProperty property)
        {
            QueueThemeRefresh();
        }

        private void QueueThemeRefresh()
        {
            if (!IsLoaded || _themeRefreshQueued)
            {
                return;
            }

            _themeRefreshQueued = true;
            int generation = _themeObservationGeneration;
            if (!DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (generation != _themeObservationGeneration)
                {
                    return;
                }

                _themeRefreshQueued = false;
                if (IsLoaded)
                {
                    // Ancestor callbacks may run before inheritance reaches the
                    // Image. Read the final theme after the theme walk completes.
                    RefreshVisualIcons(this);
                }
            }))
            {
                _themeRefreshQueued = false;
            }
        }

        private static void RefreshVisualIcons(DependencyObject root)
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if (child is Image image && (image.Name == "QuickAccessIcon" || image.Name == "QuickAccessTileIcon"))
                {
                    ApplyFreshIconSource(image);
                }
                else
                {
                    RefreshVisualIcons(child);
                }
            }
        }

        private static void ApplyFreshIconSource(Image image, bool refreshSurface = false)
        {
            // Tag is the live x:Bind target, including Icon changes on the same item.
            string? iconPath = image.Tag as string;
            if (string.IsNullOrWhiteSpace(iconPath))
            {
                iconPath = (image.DataContext as QuickAccessItem)?.Icon;
            }

            if (string.IsNullOrWhiteSpace(iconPath) || !Uri.TryCreate(iconPath, UriKind.Absolute, out Uri? iconUri))
            {
                if (IconStates.TryGetValue(image, out var invalidState))
                {
                    invalidState.Generation++;
                    invalidState.LoadCancellation?.Cancel();
                    invalidState.RequestedUri = null;
                    invalidState.Uri = null;
                    invalidState.Source = null;
                }

                image.Source = null;
                return;
            }

            var state = IconStates.GetValue(image, _ => new IconState());
            bool requestChanged = state.RequestedUri != iconUri;
            if (requestChanged)
            {
                state.LoadCancellation?.Cancel();
                state.RequestedUri = iconUri;
                state.Generation++;
            }

            if (state.Source != null && state.Uri == iconUri)
            {
                if (refreshSurface && state.Owner is { } owner)
                {
                    owner._reusedMounts++;
                }

                if (!ReferenceEquals(image.Source, state.Source))
                {
                    image.Source = state.Source;
                }

                if (refreshSurface || state.Theme != image.ActualTheme)
                {
                    // WriteableBitmap retains its decoded CPU pixels. Invalidate
                    // uploads those pixels again after DComp evicts an old surface,
                    // without a null source or another asynchronous URI decode.
                    state.Source.Invalidate();
                    state.Theme = image.ActualTheme;
                }

                return;
            }

            bool retryOnMount = refreshSurface && state.LoadCancellation == null && state.Uri != iconUri;
            if (!requestChanged && !retryOnMount)
            {
                // A decode is already pending, or this URI already failed. Do not
                // retry from theme/layout events. A new path or a later explicit
                // mount can recover a resource that was temporarily unavailable.
                return;
            }

            if (!requestChanged)
            {
                state.Generation++;
            }

            long generation = state.Generation;
            if (state.Owner is { } list)
            {
                list._decodeStarts++;
                if (!requestChanged)
                {
                    list._decodeRetries++;
                }
            }

            var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            state.LoadCancellation = cancellation;
            _ = LoadIconAsync(image, state, iconUri, generation, cancellation, image.DispatcherQueue);
        }

        private static async Task LoadIconAsync(Image image, IconState state, Uri uri, long generation, CancellationTokenSource cancellation, Microsoft.UI.Dispatching.DispatcherQueue dispatcher)
        {
            string stage = "opening the resource stream";
            try
            {
                using var stream = await OpenIconStreamAsync(uri, cancellation.Token).ConfigureAwait(false);
                stage = "decoding the bitmap";
                WriteableBitmap? bitmap = null;
                Task? decode = null;
                await OnIconDispatcherAsync(dispatcher, () =>
                {
                    if (generation == state.Generation && !cancellation.IsCancellationRequested)
                    {
                        bitmap = new WriteableBitmap(1, 1);
                        decode = bitmap.SetSourceAsync(stream).AsTask(cancellation.Token);
                    }
                }).ConfigureAwait(false);

                if (decode != null)
                {
                    await decode.ConfigureAwait(false);
                    stage = "publishing the bitmap";
                    await OnIconDispatcherAsync(dispatcher, () =>
                    {
                        if (generation != state.Generation || cancellation.IsCancellationRequested)
                        {
                            return;
                        }

                        // A path can change while its cached page is unloaded.
                        // Publish only the latest request, on the owning UI thread.
                        state.Source = bitmap;
                        state.Uri = uri;
                        state.Theme = image.ActualTheme;
                        image.Source = bitmap;
                    }).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Replaced paths and the bounded decode timeout are not failures
                // of the UI lifetime. The previously decoded icon stays visible.
            }
            catch (Exception ex)
            {
                await OnIconDispatcherAsync(dispatcher, () =>
                {
                    if (generation == state.Generation)
                    {
                        if (state.Owner is { } owner)
                        {
                            owner._decodeFailures++;
                        }

                        Logger.LogError($"Could not load quick-access icon {uri} while {stage}.", ex);
                    }
                }).ConfigureAwait(false);
            }
            finally
            {
                await OnIconDispatcherAsync(dispatcher, () =>
                {
                    if (ReferenceEquals(state.LoadCancellation, cancellation))
                    {
                        state.LoadCancellation = null;
                    }
                }).ConfigureAwait(false);

                cancellation.Dispose();
            }
        }

        private static async Task<IRandomAccessStream> OpenIconStreamAsync(Uri uri, CancellationToken cancellationToken)
        {
            if (uri.Scheme.Equals("ms-appx", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(uri.Authority))
            {
                // WinUI resolves these application-relative assets for the
                // unpackaged Settings/Quick Access executables. Storage's URI
                // resolver instead requires a package resource identity and can
                // reject the same URI. Both apps deploy Assets beside the EXE.
                string appRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory)) + Path.DirectorySeparatorChar;
                string relativePath = Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                string assetPath = Path.GetFullPath(Path.Combine(appRoot, relativePath));
                if (!assetPath.StartsWith(appRoot, StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException("The application icon URI must stay inside the application directory.", nameof(uri));
                }

                // The file open and reads stay off the UI dispatcher. The small
                // compressed buffer is released with the stream after decoding.
                byte[] bytes = await Task.Run(() => File.ReadAllBytesAsync(assetPath, cancellationToken), cancellationToken).ConfigureAwait(false);
                return new MemoryStream(bytes, writable: false).AsRandomAccessStream();
            }

            return await RandomAccessStreamReference.CreateFromUri(uri).OpenReadAsync().AsTask(cancellationToken).ConfigureAwait(false);
        }

        private static Task OnIconDispatcherAsync(Microsoft.UI.Dispatching.DispatcherQueue dispatcher, Action action)
        {
            // WinUI Loaded/DP callbacks need not install a managed synchronization
            // context. Never let a URI/decode continuation touch XAML off-thread.
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!dispatcher.TryEnqueue(() =>
            {
                try
                {
                    action();
                    completion.TrySetResult();
                }
                catch (Exception ex)
                {
                    completion.TrySetException(ex);
                }
            }))
            {
                // The window dispatcher has shut down; no source can be shown.
                completion.TrySetResult();
            }

            return completion.Task;
        }

        private sealed class IconState
        {
            public QuickAccessList? Owner { get; set; }

            public bool ObservingPath { get; set; }

            public bool Mounted { get; set; }

            public WriteableBitmap? Source { get; set; }

            public Uri? Uri { get; set; }

            public Uri? RequestedUri { get; set; }

            public long Generation { get; set; }

            public CancellationTokenSource? LoadCancellation { get; set; }

            public ElementTheme Theme { get; set; }
        }

        public static string GetModuleGlyph(object? module) => module switch
        {
            ModuleType.AIHub => "\uEA80",
            ModuleType.Awake => "\uE708",
            ModuleType.LightSwitch => "\uE706",
            ModuleType.Localserver => "\uE968",
            ModuleType.NetMap => "\uE774",
            ModuleType.UDPtest => "\uE9D9",
            ModuleType.Winget => "\uE7B8",
            _ => "\uE71D",
        };
    }
}
