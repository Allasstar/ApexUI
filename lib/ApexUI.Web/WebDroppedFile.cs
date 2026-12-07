using System.Diagnostics.CodeAnalysis;

namespace ApexUI.Web;

public sealed record WebDroppedFile(string Name, string ContentType, byte[] Data);

internal sealed class WebDropStore
{
    private readonly Dictionary<string, WebDroppedFile> _files = new(StringComparer.Ordinal);
    private int _nextId;

    public string Add(string name, string contentType, byte[] data)
    {
        string safeName = string.IsNullOrWhiteSpace(name) ? "file" : name;
        string path = $"webdrop://{++_nextId}/{safeName}";
        _files[path] = new WebDroppedFile(safeName, contentType, data);
        return path;
    }

    public bool TryGet(string virtualPath, [NotNullWhen(true)] out WebDroppedFile? file)
        => _files.TryGetValue(virtualPath, out file);

    public void Clear() => _files.Clear();
}
