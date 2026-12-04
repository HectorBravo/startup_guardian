using System.Collections.Concurrent;
using System.Drawing;
using System.Windows.Forms;

namespace HectorBravo.StartupGuardian.Helpers;

/// <summary>
/// Extracts and caches process icons into a shared ImageList (16x16), keyed by image path.
/// Avoids re-extracting the same icon for many items. Thread-safe cache of the path->index map.
/// </summary>
public sealed class IconHelper
{
    private readonly ImageList _imageList;
    private readonly ConcurrentDictionary<string, int> _cache = new(StringComparer.OrdinalIgnoreCase);
    private int _genericIndex = -1;

    public IconHelper(ImageList imageList) => _imageList = imageList;

    /// <summary>Index of the icon for the given path, adding it on first use. -1 = no icon.</summary>
    public int GetIndex(string? path)
    {
        if (string.IsNullOrEmpty(path)) return GetGeneric();
        return _cache.GetOrAdd(path, Load);
    }

    private int Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                using var ico = Icon.ExtractAssociatedIcon(path);
                if (ico != null)
                {
                    var bmp = ico.ToBitmap();
                    _imageList.Images.Add(path, bmp);
                    return _imageList.Images.Count - 1;
                }
            }
        }
        catch { /* fall through to generic */ }
        return GetGeneric();
    }

    private int GetGeneric()
    {
        if (_genericIndex >= 0) return _genericIndex;
        _imageList.Images.Add("generic", SystemIcons.Application.ToBitmap());
        _genericIndex = _imageList.Images.Count - 1;
        return _genericIndex;
    }
}
