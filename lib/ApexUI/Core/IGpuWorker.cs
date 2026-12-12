namespace ApexUI.Core;

/// A GPU context on a thread of its own, for drawing off the UI thread: exports, bakes, thumbnails.
/// Jobs run one at a time, in the order they were queued, with the worker's GRContext current.
/// Get one from IPlatform.GpuWorker, and fall back to the CPU when it is null:
///
///   SKBitmap picture = host.Platform.GpuWorker is { } gpu
///       ? await gpu.RunAsync(context => Render(context))
///       : await Task.Run(() => Render(null));
public interface IGpuWorker
{
    /// Runs work on the worker's thread. The GRContext belongs to that thread: surfaces and images made from it must
    /// not leave the job, so read the result back into raster memory (an SKBitmap, a raster SKImage) before returning.
    /// A job cancelled before it starts completes as cancelled without running; a running job checks the token itself.
    Task<T> RunAsync<T>(Func<GRContext, T> work, CancellationToken cancellationToken = default);
}
