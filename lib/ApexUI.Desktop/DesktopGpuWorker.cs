using System.Collections.Concurrent;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace ApexUI.Desktop;

/// IGpuWorker over the OpenGL context of a hidden 1×1 window, kept current on a dedicated thread.
/// GLFW creates and destroys windows only on the main thread, so Create, TryCreateStandalone and Dispose run there;
/// a context may be current on any one thread at a time.
public sealed class DesktopGpuWorker : IGpuWorker, IDisposable
{
    private readonly IWindow _window;
    private readonly BlockingCollection<Action<GRContext>> _jobs = new();
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new();
    private GRGlInterface? _glInterface;
    private GRContext? _context;
    private bool _disposed;

    private DesktopGpuWorker(IWindow window)
    {
        _window = window;
        _thread = new Thread(Work) { IsBackground = true, Name = "ApexUI GPU worker" };
    }

    /// Null when the window or its context cannot be made. Call on the UI thread.
    internal static DesktopGpuWorker? Create(IWindow owner) => CreateInternal(owner);

    /// Creates a standalone worker without an application window, for headless or CLI tools.
    /// Returns null when no display or OpenGL context is available. Call and dispose on the main thread.
    public static DesktopGpuWorker? TryCreateStandalone() => CreateInternal(owner: null);

    private static DesktopGpuWorker? CreateInternal(IWindow? owner)
    {
        var options = WindowOptions.Default with
        {
            Title                      = string.Empty,
            Size                       = new Vector2D<int>(1, 1),
            API                        = owner?.API ?? WindowOptions.Default.API,
            IsVisible                  = false,
            VSync                      = false,
            ShouldSwapAutomatically    = false,
            PreferredDepthBufferBits   = 0,
            PreferredStencilBufferBits = 0,
            Samples                    = 0,
        };

        IWindow? window = null;
        try
        {
            window = Window.Create(options);
            window.Initialize();
            // Initialize leaves the new context current here; the UI thread keeps drawing with the window's own.
            window.GLContext?.Clear();
            owner?.GLContext?.MakeCurrent();
            if (window.GLContext is null)
            {
                window.Reset();
                window.Dispose();
                return null;
            }
        }
        catch
        {
            owner?.GLContext?.MakeCurrent();
            if (window is not null)
            {
                try { window.Reset(); } catch { }
                try { window.Dispose(); } catch { }
            }
            return null;
        }

        var worker = new DesktopGpuWorker(window);
        worker._thread.Start();
        worker._started.Wait();
        if (worker._context is not null) return worker;

        worker.Dispose();
        return null;
    }

    public Task<T> RunAsync<T>(Func<GRContext, T> work, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _jobs.Add(context =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                completion.TrySetCanceled(cancellationToken);
                return;
            }

            try
            {
                completion.TrySetResult(work(context));
            }
            catch (OperationCanceledException e)
            {
                completion.TrySetCanceled(e.CancellationToken);
            }
            catch (Exception e)
            {
                completion.TrySetException(e);
            }
            finally
            {
                // A large export would otherwise keep its textures in video memory until the next job.
                context.Flush();
                context.PurgeUnlockedResources(false);
            }
        });
        return completion.Task;
    }

    /// Waits for the running job, if any, then releases the context and the window. Call on the UI thread.
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _jobs.CompleteAdding();
        if (_thread.IsAlive) _thread.Join();
        _window.Reset();
        _window.Dispose();
        _jobs.Dispose();
        _started.Dispose();
    }

    private void Work()
    {
        try
        {
            _window.GLContext!.MakeCurrent();
            _glInterface = GRGlInterface.Create();
            _context = _glInterface is null ? null : GRContext.CreateGl(_glInterface);
        }
        catch
        {
            _context = null;
        }
        finally
        {
            _started.Set();
        }

        if (_context is not null)
        {
            foreach (Action<GRContext> job in _jobs.GetConsumingEnumerable())
                job(_context);
            _context.Dispose();
        }

        _glInterface?.Dispose();
        try { _window.GLContext?.Clear(); } catch { }
    }
}
