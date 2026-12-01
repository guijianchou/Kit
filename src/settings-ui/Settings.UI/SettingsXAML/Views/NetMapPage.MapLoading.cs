// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Media;
using NetMapLib;
using Windows.Foundation;

namespace Kit.Settings.UI.Views;

public sealed partial class NetMapPage : IDisposable
{
    private readonly Dictionary<int, PathGeometry> graticuleCache = new();
    private MapOverview overviewData;
    private MapDetail detailData;
    private CancellationTokenSource overviewPreparation;
    private CancellationTokenSource detailPreparation;
    private CancellationTokenSource graticulePreparation;
    private int pendingGraticuleStep;
    private Rect pendingDetailBounds;
    private bool mapDisposed;
    private bool mapRenderingActive;

    private bool CanRenderMap => !mapDisposed && isCurrentPage && IsLoaded && settingsWindow.AppWindow.IsVisible &&
        !(settingsWindow.AppWindow.Presenter is OverlappedPresenter presenter && presenter.State == OverlappedPresenterState.Minimized);

    public void Dispose()
    {
        if (mapDisposed)
        {
            return;
        }

        mapDisposed = true;
        PauseMapPreparation();
        StopHeroPulse();
        StopMapAnimations();
        UnsubscribeWindow();
        ViewModel.MapChanged -= DrawPoints;
        ViewModel.Dispose();
        GC.SuppressFinalize(this);
    }

    private void EnsureMapPreparation()
    {
        if (!CanRenderMap)
        {
            return;
        }

        bool becameVisible = !mapRenderingActive;
        mapRenderingActive = true;
        if (mapLoaded)
        {
            // A minimized window may have cancelled an incomplete detail build.
            if (becameVisible)
            {
                renderedSnapshot = null;
                DrawPoints();
            }
        }
        else if (overviewPreparation == null)
        {
            overviewPreparation = new();
            _ = PrepareOverviewAsync(overviewPreparation);
        }
    }

    private async Task PrepareOverviewAsync(CancellationTokenSource source)
    {
        try
        {
            // Start resource IO, JSON parsing and projection on a worker while the
            // basic page gets its first rendering opportunity.
            var data = WorldMap.LoadOverviewAsync();
            await NextMapFrameAsync(source.Token);
            var prepared = await data.WaitAsync(source.Token);
            var geometry = await BuildMapGeometryAsync(prepared.Outlines, closed: true, null, source.Token);
            source.Token.ThrowIfCancellationRequested();
            if (!CanRenderMap || !ReferenceEquals(overviewPreparation, source))
            {
                return;
            }

            overviewData = prepared;
            overviewGeometry = geometry;
            WorldOutline.Data = geometry;
            mapLoaded = true;
            ViewModel.RefreshLocalization();
            renderedSnapshot = null;
            DrawPoints();
        }
        catch (OperationCanceledException)
        {
            // Resource preparation stays cached; an unloaded page stops XAML work.
        }
        catch (Exception ex)
        {
            ManagedCommon.Logger.LogError("NetMap overview preparation failed.", ex);
        }
        finally
        {
            if (ReferenceEquals(overviewPreparation, source))
            {
                overviewPreparation = null;
            }

            source.Dispose();
        }
    }

    private void EnsureDetailPreparation(Rect view)
    {
        if (detailPreparation != null && Contains(pendingDetailBounds, view))
        {
            return;
        }

        detailPreparation?.Cancel();
        detailPreparation = new();
        pendingDetailBounds = new(view.X - view.Width, view.Y - view.Height, view.Width * 3, view.Height * 3);
        _ = PrepareDetailAsync(pendingDetailBounds, detailPreparation);
    }

    private async Task PrepareDetailAsync(Rect bounds, CancellationTokenSource source)
    {
        try
        {
            var prepared = await WorldMap.LoadDetailAsync().WaitAsync(source.Token);
            var countries = await BuildMapGeometryAsync(prepared.CountryOutlines, closed: true, bounds, source.Token);
            var coastlines = await BuildMapGeometryAsync(prepared.CoastlineOutlines, closed: false, bounds, source.Token);
            source.Token.ThrowIfCancellationRequested();
            if (!CanRenderMap || !ReferenceEquals(detailPreparation, source))
            {
                return;
            }

            // Publish both layers together. A cancelled/stale build never replaces
            // geometry for a newer viewport, including across the date line.
            detailData = prepared;
            detailBounds = bounds;
            detailGeometry = countries;
            coastlineGeometry = coastlines;
            renderedSnapshot = null;
            DrawPoints();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            ManagedCommon.Logger.LogError("NetMap detail preparation failed.", ex);
        }
        finally
        {
            if (ReferenceEquals(detailPreparation, source))
            {
                detailPreparation = null;
            }

            source.Dispose();
        }
    }

    private void PauseMapPreparation()
    {
        mapRenderingActive = false;

        // The async preparation methods own and dispose each source in finally,
        // after their last Token access. Cancelling here stops XAML work without
        // disposing a source while one of those continuations still uses it.
        overviewPreparation?.Cancel();
        overviewPreparation = null;
        detailPreparation?.Cancel();
        detailPreparation = null;
        graticulePreparation?.Cancel();
        graticulePreparation = null;
    }

    private void EnsureGraticulePreparation(int step)
    {
        if (graticuleCache.TryGetValue(step, out var cached))
        {
            graticulePreparation?.Cancel();
            graticulePreparation = null;
            graticuleStep = step;
            WorldGraticule.Data = cached;
        }
        else if (graticulePreparation == null || pendingGraticuleStep != step)
        {
            graticulePreparation?.Cancel();
            graticulePreparation = new();
            pendingGraticuleStep = step;
            _ = PrepareGraticuleAsync(step, graticulePreparation);
        }
    }

    private async Task PrepareGraticuleAsync(int step, CancellationTokenSource source)
    {
        try
        {
            var lines = new List<ProjectedMapRing>();
            for (int lat = -90 + step; lat < 90; lat += step)
            {
                double y = (90 - lat) * MapViewport.WorldHeight / 180;
                lines.Add(new([new(0, y), new(MapViewport.WorldWidth, y)], 0, y, MapViewport.WorldWidth, y));
            }

            for (int lon = -180 + step; lon <= 180; lon += step)
            {
                double x = (lon + 180) * MapViewport.WorldWidth / 360;
                lines.Add(new([new(x, 0), new(x, MapViewport.WorldHeight)], x, 0, x, MapViewport.WorldHeight));
            }

            var geometry = await BuildMapGeometryAsync(lines, closed: false, null, source.Token);
            source.Token.ThrowIfCancellationRequested();
            if (CanRenderMap && ReferenceEquals(graticulePreparation, source))
            {
                // Only the four supported steps (30/10/5/2) are retained.
                graticuleCache[step] = geometry;
                graticuleStep = step;
                WorldGraticule.Data = geometry;
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            ManagedCommon.Logger.LogError("NetMap graticule preparation failed.", ex);
        }
        finally
        {
            if (ReferenceEquals(graticulePreparation, source))
            {
                graticulePreparation = null;
            }

            source.Dispose();
        }
    }

    private static bool Contains(Rect outer, Rect inner) => inner.Left >= outer.Left && inner.Right <= outer.Right && inner.Top >= outer.Top && inner.Bottom <= outer.Bottom;

    private static async Task NextMapFrameAsync(CancellationToken token)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<object> handler = (_, _) => completion.TrySetResult(true);
        CompositionTarget.Rendering += handler;
        using var registration = token.Register(() => completion.TrySetCanceled(token));
        try
        {
            await completion.Task;
        }
        finally
        {
            CompositionTarget.Rendering -= handler;
        }
    }

    private async Task<PathGeometry> BuildMapGeometryAsync(IReadOnlyList<ProjectedMapRing> rings, bool closed, Rect? visible, CancellationToken token)
    {
        var completion = new TaskCompletionSource<PathGeometry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = token.Register(() => completion.TrySetCanceled(token));
        var geometry = new PathGeometry { FillRule = FillRule.Nonzero };
        int ringIndex = 0;
        int copyIndex = 0;
        int pointIndex = 0;
        double offset = 0;
        PathFigure figure = null;
        PolyLineSegment segment = null;

        void QueueSlice()
        {
            if (!DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, BuildSlice))
            {
                completion.TrySetCanceled(token);
            }
        }

        void BuildSlice()
        {
            if (token.IsCancellationRequested || !CanRenderMap)
            {
                completion.TrySetCanceled(token);
                return;
            }

            try
            {
                long started = Stopwatch.GetTimestamp();
                int work = 0;

                // Count vertices, not rings: a single coastline can contain
                // thousands of points. Skipped rings count toward the budget too.
                while (ringIndex < rings.Count)
                {
                    var ring = rings[ringIndex];
                    if (segment == null)
                    {
                        offset = (copyIndex - 1) * MapViewport.WorldWidth;
                        if (ring.Points.Count < (closed ? 3 : 2) ||
                            (visible is { } bounds && !ring.Intersects(offset, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom)))
                        {
                            AdvanceCopy();
                        }
                        else
                        {
                            figure = new PathFigure { StartPoint = new(ring.Points[0].X + offset, ring.Points[0].Y), IsClosed = closed, IsFilled = closed };
                            segment = new PolyLineSegment();
                            pointIndex = 1;
                        }
                    }
                    else
                    {
                        var point = ring.Points[pointIndex++];
                        segment.Points.Add(new(point.X + offset, point.Y));
                        if (pointIndex == ring.Points.Count)
                        {
                            figure.Segments.Add(segment);
                            geometry.Figures.Add(figure);
                            segment = null;
                            figure = null;
                            AdvanceCopy();
                        }
                    }

                    if (++work >= 256 || Stopwatch.GetElapsedTime(started).TotalMilliseconds >= 2)
                    {
                        QueueSlice();
                        return;
                    }
                }

                completion.TrySetResult(geometry);
            }
            catch (Exception ex)
            {
                completion.TrySetException(ex);
            }
        }

        void AdvanceCopy()
        {
            if (++copyIndex == 3)
            {
                copyIndex = 0;
                ringIndex++;
            }
        }

        QueueSlice();
        return await completion.Task;
    }
}
