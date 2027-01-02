namespace ApexUI.Core;

/// Keeps typefaces and fonts alive for reuse, so text can be measured and drawn
/// without creating native Skia objects on every call.
/// Fonts and typefaces returned by Get and GetTypeface are owned by the cache: do not dispose them.
public sealed class FontCache : IDisposable
{
    private readonly Dictionary<(string Family, bool Bold), SKTypeface> _typefaces = new();
    private readonly Dictionary<(string Family, bool Bold, float Size), SKFont> _fonts = new();
    private readonly Func<string, bool, SKTypeface?>? _systemLookup;
    private SKTypeface? _defaultRegular;
    private SKTypeface? _defaultBold;

    public FontCache()
    {
    }

    internal FontCache(Func<string, bool, SKTypeface?> systemLookup)
    {
        _systemLookup = systemLookup;
    }

    /// Registers a typeface for a specific family and weight. The cache takes ownership of typeface.
    public void RegisterTypeface(string family, SKTypeface typeface, bool bold = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(family);
        ArgumentNullException.ThrowIfNull(typeface);

        var key = (family, bold);
        if (_typefaces.TryGetValue(key, out var existing) && !ReferenceEquals(existing, typeface))
            existing.Dispose();

        _typefaces[key] = typeface;
        InvalidateFonts(family, bold);
    }

    /// Registers a typeface from raw font bytes (TTF/OTF/WOFF2) for a specific family and weight.
    public bool RegisterTypeface(string family, ReadOnlySpan<byte> fontData, bool bold = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(family);
        if (fontData.IsEmpty) return false;

        using var data = SKData.CreateCopy(fontData);
        var typeface = SKTypeface.FromData(data);
        if (typeface is null) return false;

        RegisterTypeface(family, typeface, bold);
        return true;
    }

    /// Registers a typeface from a stream (TTF/OTF/WOFF2) for a specific family and weight.
    public bool RegisterTypeface(string family, Stream stream, bool bold = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(family);
        ArgumentNullException.ThrowIfNull(stream);

        var typeface = SKTypeface.FromStream(stream);
        if (typeface is null) return false;

        RegisterTypeface(family, typeface, bold);
        return true;
    }

    /// Registers a fallback typeface used when a requested family is not registered and no system font is available.
    /// The cache takes ownership of typeface.
    public void RegisterDefault(SKTypeface typeface, bool bold = false)
    {
        ArgumentNullException.ThrowIfNull(typeface);

        ref var slot = ref bold ? ref _defaultBold : ref _defaultRegular;
        if (slot is not null && !ReferenceEquals(slot, typeface))
            slot.Dispose();

        slot = typeface;
        ClearAllFonts();
    }

    /// Registers a fallback typeface from raw font bytes (TTF/OTF/WOFF2).
    public bool RegisterDefault(ReadOnlySpan<byte> fontData, bool bold = false)
    {
        if (fontData.IsEmpty) return false;

        using var data = SKData.CreateCopy(fontData);
        var typeface = SKTypeface.FromData(data);
        if (typeface is null) return false;

        RegisterDefault(typeface, bold);
        return true;
    }

    /// Registers a fallback typeface from a stream (TTF/OTF/WOFF2).
    public bool RegisterDefault(Stream stream, bool bold = false)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var typeface = SKTypeface.FromStream(stream);
        if (typeface is null) return false;

        RegisterDefault(typeface, bold);
        return true;
    }

    /// Returns the cached typeface for family and weight, resolving through registered fonts,
    /// system fonts, and registered defaults.
    public SKTypeface GetTypeface(string family, bool bold = false)
    {
        if (_typefaces.TryGetValue((family, bold), out var cached))
            return cached;

        var system = _systemLookup is not null
            ? _systemLookup(family, bold)
            : TryLoadSystemTypeface(family, bold);

        if (system is not null)
        {
            _typefaces[(family, bold)] = system;
            return system;
        }

        if (_typefaces.TryGetValue((family, !bold), out var sameFamily))
            return sameFamily;

        var fallback = bold
            ? _defaultBold ?? _defaultRegular
            : _defaultRegular ?? _defaultBold;

        if (fallback is not null)
            return fallback;

        var empty = SKTypeface.FromFamilyName(family, bold ? SKFontStyle.Bold : SKFontStyle.Normal);
        if (empty is not null)
        {
            _typefaces[(family, bold)] = empty;
            return empty;
        }

        return SKTypeface.Default;
    }

    /// Returns the cached font for family, size (in pixels) and weight, creating it on first use.
    public SKFont Get(string family, float sizePx, bool bold = false)
    {
        if (_fonts.TryGetValue((family, bold, sizePx), out var font))
            return font;

        var typeface = GetTypeface(family, bold);
        font = new SKFont(typeface, sizePx);
        _fonts[(family, bold, sizePx)] = font;
        return font;
    }

    public void Dispose()
    {
        ClearAllFonts();
        foreach (var typeface in _typefaces.Values) typeface.Dispose();
        _typefaces.Clear();
        _defaultRegular?.Dispose();
        _defaultBold?.Dispose();
        _defaultRegular = null;
        _defaultBold = null;
    }

    private static SKTypeface? TryLoadSystemTypeface(string family, bool bold)
    {
        var typeface = SKTypeface.FromFamilyName(family, bold ? SKFontStyle.Bold : SKFontStyle.Normal);
        // Android answers a family it does not have with its default font, always in the regular weight.
        if (bold && typeface is { IsBold: false } && typeface.FamilyName != family)
        {
            typeface.Dispose();
            typeface = SKTypeface.FromFamilyName(null, SKFontStyle.Bold);
        }
        // A browser has no system fonts: Skia answers every name with its built-in monospace font,
        // which would hide the fonts set with RegisterDefault.
        bool isStandIn = OperatingSystem.IsBrowser() && typeface is not null && typeface.FamilyName != family;
        if (!isStandIn && typeface is not null && typeface.GlyphCount > 0)
            return typeface;

        typeface?.Dispose();
        return null;
    }

    private void InvalidateFonts(string family, bool bold)
    {
        List<(string Family, bool Bold, float Size)>? toRemove = null;
        foreach (var key in _fonts.Keys)
        {
            if (key.Family == family && key.Bold == bold)
            {
                toRemove ??= [];
                toRemove.Add(key);
            }
        }

        if (toRemove is null) return;
        foreach (var key in toRemove)
        {
            _fonts[key].Dispose();
            _fonts.Remove(key);
        }
    }

    private void ClearAllFonts()
    {
        foreach (var font in _fonts.Values) font.Dispose();
        _fonts.Clear();
    }
}
