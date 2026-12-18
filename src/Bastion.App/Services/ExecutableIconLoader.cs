using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace Bastion.App.Services;

/// <summary>
/// Loads a program's own icon, as File Explorer shows it, for the Startup rows. Icons are
/// kept per path; a program that is missing or unreadable has none, and the row shows
/// the generic app glyph instead.
/// </summary>
public sealed class ExecutableIconLoader
{
    #region Constants
    private const uint IconSize = 32;
    private const int MaxAttempts = 3;
    private const int RetryDelayMilliseconds = 300;
    #endregion

    #region Fields
    private readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
    #endregion

    #region Public Methods
    /// <summary>
    /// Must be called on the UI thread, which owns the images. The shell refuses the first
    /// requests while its thumbnail cache is still starting, so a failed load is tried again
    /// a few times before the row keeps the generic glyph.
    /// </summary>
    public async Task<ImageSource?> LoadAsync(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        if (icons.TryGetValue(path, out ImageSource? cached))
            return cached;

        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            ImageSource? icon = await TryLoadAsync(path);

            if (icon != null)
            {
                icons[path] = icon;
                return icon;
            }

            if (attempt < MaxAttempts)
                await Task.Delay(RetryDelayMilliseconds);
        }

        return null;
    }
    #endregion

    #region Static Methods
    private static async Task<ImageSource?> TryLoadAsync(string path)
    {
        try
        {
            StorageFile file = await StorageFile.GetFileFromPathAsync(path);
            using StorageItemThumbnail? thumbnail = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, IconSize, ThumbnailOptions.UseCurrentScale);

            if (thumbnail == null || thumbnail.Size == 0)
                return null;

            BitmapImage image = new BitmapImage();
            await image.SetSourceAsync(thumbnail);
            return image;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException || exception is IOException || exception is COMException || exception is ArgumentException)
        {
            return null;
        }
    }
    #endregion
}
