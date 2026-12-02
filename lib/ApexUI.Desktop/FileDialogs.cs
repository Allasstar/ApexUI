using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace ApexUI.Desktop;

/// Native open/save dialogs without extra packages: the COM Common Item Dialog on Windows,
/// AppleScript on macOS, and zenity or kdialog on Linux. Results complete off the UI thread;
/// DesktopPlatform's synchronization context brings awaiting code back to it.
internal static partial class FileDialogs
{
    public static Task<string?> OpenAsync(FileDialogOptions options, nint owner)
    {
        if (OperatingSystem.IsWindows()) return FileOnStaThread(options, owner, save: false);
        if (OperatingSystem.IsMacOS())   return RunProcessAsync("osascript", ["-e", AppleScript(options, save: false)]);
        return LinuxAsync(ZenityArgs(options, save: false), KDialogArgs(options, save: false));
    }

    public static async Task<string?> SaveAsync(FileDialogOptions options, nint owner)
    {
        if (OperatingSystem.IsWindows()) return await FileOnStaThread(options, owner, save: true);
        string? path = OperatingSystem.IsMacOS()
            ? await RunProcessAsync("osascript", ["-e", AppleScript(options, save: true)])
            : await LinuxAsync(ZenityArgs(options, save: true), KDialogArgs(options, save: true));
        return path is null ? null : WithDefaultExtension(path, options);
    }

    public static Task<string?> PickFolderAsync(string title, nint owner)
    {
        if (OperatingSystem.IsWindows()) return FolderOnStaThread(title, owner);
        if (OperatingSystem.IsMacOS())   return RunProcessAsync("osascript", ["-e", $"POSIX path of (choose folder with prompt {Quote(title)})"]);
        return LinuxAsync(["--file-selection", "--directory", $"--title={title}"], ["--title", title, "--getexistingdirectory", "."]);
    }

    [SupportedOSPlatform("windows")]
    private static Task<string?> FileOnStaThread(FileDialogOptions options, nint owner, bool save) =>
        OnStaThread(() => Win32CommonDialog.ShowFile(options, owner, save));

    [SupportedOSPlatform("windows")]
    private static Task<string?> FolderOnStaThread(string title, nint owner) =>
        OnStaThread(() => Win32CommonDialog.ShowFolder(title, owner));

    // One persistent STA thread for Windows COM dialogs: shell extensions and COM state stay intact across
    // repeated dialogs instead of tearing down an STA apartment on every close, while keeping the UI thread free
    // to pump messages and redraw.
    [SupportedOSPlatform("windows")]
    private static readonly Lazy<BlockingCollection<Action>> StaQueue = new(StartStaThread);

    [SupportedOSPlatform("windows")]
    private static BlockingCollection<Action> StartStaThread()
    {
        var queue = new BlockingCollection<Action>();
        var thread = new Thread(() =>
        {
            foreach (Action work in queue.GetConsumingEnumerable()) work();
        }) { IsBackground = true, Name = "File dialog" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return queue;
    }

    [SupportedOSPlatform("windows")]
    private static Task<string?> OnStaThread(Func<string?> show)
    {
        var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        StaQueue.Value.Add(() =>
        {
            try   { result.SetResult(show()); }
            catch (Exception e) { result.SetException(e); }
        });
        return result.Task;
    }

    private static async Task<string?> LinuxAsync(List<string> zenityArgs, List<string> kdialogArgs)
    {
        if (await HasCommandAsync("zenity")) return await RunProcessAsync("zenity", zenityArgs);
        if (await HasCommandAsync("kdialog")) return await RunProcessAsync("kdialog", kdialogArgs);
        throw new NotSupportedException("File dialogs need zenity or kdialog on Linux.");
    }

    private static async Task<bool> HasCommandAsync(string name)
    {
        try
        {
            using var which = Process.Start(new ProcessStartInfo("which", name) { RedirectStandardOutput = true, UseShellExecute = false });
            if (which is null) return false;
            await which.WaitForExitAsync();
            return which.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    // Exit code 0 with a path is a choice; anything else (1 for cancel in all three tools) is no choice.
    private static async Task<string?> RunProcessAsync(string fileName, List<string> args)
    {
        var info = new ProcessStartInfo(fileName) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var arg in args) info.ArgumentList.Add(arg);

        using var process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {fileName}.");
        string output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();

        string path = output.Trim();
        return process.ExitCode != 0 || path.Length == 0 ? null : path;
    }

    private static string WithDefaultExtension(string path, FileDialogOptions options)
        => Path.HasExtension(path) || DefaultExtension(options) is not { } ext ? path : $"{path}.{ext}";

    private static string? DefaultExtension(FileDialogOptions options)
        => options.Filters.Count > 0 && options.Filters[0].Extensions.Count > 0 ? options.Filters[0].Extensions[0] : null;

    private static List<string> ZenityArgs(FileDialogOptions options, bool save)
    {
        var args = new List<string> { "--file-selection", $"--title={options.Title}" };
        if (save)
        {
            args.Add("--save");
            args.Add("--confirm-overwrite");
            if (options.SuggestedFileName is { } name) args.Add($"--filename={name}");
        }
        foreach (var filter in options.Filters)
            args.Add($"--file-filter={filter.Name} | {Patterns(filter, " ")}");
        return args;
    }

    private static List<string> KDialogArgs(FileDialogOptions options, bool save)
    {
        string filters = string.Join("\n", options.Filters.Select(f => $"{Patterns(f, " ")}|{f.Name}"));
        return
        [
            "--title", options.Title,
            save ? "--getsavefilename" : "--getopenfilename",
            save && options.SuggestedFileName is { } name ? name : ".",
            filters,
        ];
    }

    private static string AppleScript(FileDialogOptions options, bool save)
    {
        string prompt = Quote(options.Title);
        if (save)
        {
            string name = options.SuggestedFileName is { } n ? $" default name {Quote(n)}" : "";
            return $"POSIX path of (choose file name with prompt {prompt}{name})";
        }

        var types = options.Filters.SelectMany(f => f.Extensions).Where(e => e != "*").Select(Quote).ToList();
        string ofType = types.Count > 0 ? $" of type {{{string.Join(", ", types)}}}" : "";
        return $"POSIX path of (choose file with prompt {prompt}{ofType})";
    }

    private static string Quote(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Patterns(FileFilter filter, string separator)
        => string.Join(separator, filter.Extensions.Select(e => e == "*" ? "*" : $"*.{e}"));

    // Common Item Dialog (Vista and later) for open, save and folder pickers, through COM.
    [SupportedOSPlatform("windows")]
    internal static partial class Win32CommonDialog
    {
        private const int  ClsctxInprocServer = 1;
        private const uint FosOverwritePrompt = 0x2;
        private const uint FosNoChangeDir     = 0x8;
        private const uint FosPickFolders     = 0x20;
        private const uint FosForceFileSystem = 0x40;
        private const uint FosPathMustExist   = 0x800;
        private const uint FosFileMustExist   = 0x1000;
        private const uint SigdnFileSysPath   = 0x80058000;
        private const int  ErrorCancelled     = unchecked((int)0x800704C7);

        private static readonly Guid FileOpenDialogClsid = new("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7");
        private static readonly Guid FileSaveDialogClsid = new("C0B4E2F3-BA21-4773-8DBA-335EC946EB8B");
        private static readonly Guid FileDialogIid       = new("42F85136-DB7E-439C-85F1-E4075D135FC8");

        public static string? ShowFile(FileDialogOptions options, nint owner, bool save)
        {
            IFileDialog dialog = Create(save ? FileSaveDialogClsid : FileOpenDialogClsid);
            dialog.GetOptions(out uint flags);
            dialog.SetOptions(flags | FosForceFileSystem | FosNoChangeDir | FosPathMustExist | (save ? FosOverwritePrompt : FosFileMustExist));
            dialog.SetTitle(options.Title);
            ApplyFilters(dialog, options);
            if (save)
            {
                if (DefaultExtension(options) is { } ext) dialog.SetDefaultExtension(ext);
                if (!string.IsNullOrEmpty(options.SuggestedFileName)) dialog.SetFileName(options.SuggestedFileName);
            }

            return Run(dialog, owner);
        }

        public static string? ShowFolder(string title, nint owner)
        {
            IFileDialog dialog = Create(FileOpenDialogClsid);
            dialog.GetOptions(out uint flags);
            dialog.SetOptions(flags | FosPickFolders | FosForceFileSystem | FosNoChangeDir);
            dialog.SetTitle(title);
            return Run(dialog, owner);
        }

        private static IFileDialog Create(Guid clsid)
        {
            Marshal.ThrowExceptionForHR(CoCreateInstance(in clsid, 0, ClsctxInprocServer, in FileDialogIid, out nint unknown));
            try     { return (IFileDialog)new StrategyBasedComWrappers().GetOrCreateObjectForComInstance(unknown, CreateObjectFlags.None); }
            finally { Marshal.Release(unknown); }
        }

        private static string? Run(IFileDialog dialog, nint owner)
        {
            int shown = dialog.Show(owner);
            if (shown == ErrorCancelled) return null;
            Marshal.ThrowExceptionForHR(shown);

            dialog.GetResult(out IShellItem item);
            item.GetDisplayName(SigdnFileSysPath, out nint name);
            try     { return Marshal.PtrToStringUni(name); }
            finally { Marshal.FreeCoTaskMem(name); }
        }

        private static void ApplyFilters(IFileDialog dialog, FileDialogOptions options)
        {
            int count = Math.Max(1, options.Filters.Count);
            int entrySize = Marshal.SizeOf<FilterSpec>();
            nint buffer = Marshal.AllocHGlobal(entrySize * count);
            var allocated = new nint[count * 2];
            try
            {
                if (options.Filters.Count == 0)
                {
                    allocated[0] = Marshal.StringToHGlobalUni("All files");
                    allocated[1] = Marshal.StringToHGlobalUni("*.*");
                    Marshal.StructureToPtr(new FilterSpec { Name = allocated[0], Spec = allocated[1] }, buffer, fDeleteOld: false);
                }
                else
                {
                    for (int i = 0; i < options.Filters.Count; i++)
                    {
                        FileFilter filter = options.Filters[i];
                        allocated[i * 2]     = Marshal.StringToHGlobalUni(filter.Name);
                        allocated[i * 2 + 1] = Marshal.StringToHGlobalUni(Patterns(filter, ";"));
                        Marshal.StructureToPtr(new FilterSpec { Name = allocated[i * 2], Spec = allocated[i * 2 + 1] }, buffer + i * entrySize, fDeleteOld: false);
                    }
                }

                dialog.SetFileTypes((uint)count, buffer);
                dialog.SetFileTypeIndex(1);
            }
            finally
            {
                foreach (nint ptr in allocated)
                    if (ptr != 0) Marshal.FreeHGlobal(ptr);
                Marshal.FreeHGlobal(buffer);
            }
        }

        [LibraryImport("ole32.dll")]
        private static partial int CoCreateInstance(in Guid clsid, nint outer, int context, in Guid iid, out nint instance);

        [StructLayout(LayoutKind.Sequential)]
        private struct FilterSpec
        {
            public nint Name;
            public nint Spec;
        }

        // Methods up to SetDefaultExtension, in vtable order; Show comes from IModalWindow.
        [GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
        [Guid("42F85136-DB7E-439C-85F1-E4075D135FC8")]
        internal partial interface IFileDialog
        {
            [PreserveSig] int Show(nint owner);
            void SetFileTypes(uint count, nint filterSpec);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(nint events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(nint item);
            void SetFolder(nint item);
            void GetFolder(out nint item);
            void GetCurrentSelection(out nint item);
            void SetFileName(string name);
            void GetFileName(out nint name);
            void SetTitle(string title);
            void SetOkButtonLabel(string text);
            void SetFileNameLabel(string label);
            void GetResult(out IShellItem item);
            void AddPlace(nint item, int fdap);
            void SetDefaultExtension(string defaultExtension);
        }

        [GeneratedComInterface]
        [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        internal partial interface IShellItem
        {
            void BindToHandler(nint context, in Guid handler, in Guid iid, out nint result);
            void GetParent(out nint parent);
            void GetDisplayName(uint form, out nint name);
        }
    }
}
