using System.Globalization;
using Bastion.Presentation.Constants;
using Bastion.Presentation.Interfaces;

namespace Bastion.Presentation.Services;

/// <summary>
/// Turns sizes, dates and resource formats into the text the pages show. Sizes are in
/// gigabytes of 1024³ bytes, as Windows shows them: whole numbers for drives, one decimal
/// for totals and two for single items.
/// </summary>
public sealed class DisplayFormatter
{
    #region Constants
    private const double BytesPerGigabyte = 1024d * 1024d * 1024d;
    private const double BytesPerMegabyte = 1024d * 1024d;
    private const string WholeFormat = "0";
    private const string TotalFormat = "0.0";
    private const string ItemFormat = "0.00";
    #endregion

    #region Fields
    private readonly ILocalizedStrings strings;
    #endregion

    public DisplayFormatter(ILocalizedStrings strings)
    {
        this.strings = strings;
    }

    #region Public Methods
    public string GetString(string key)
    {
        return strings.GetString(key);
    }

    /// <summary>
    /// Fills the resource format stored under the key with the values.
    /// </summary>
    public string Format(string key, params object[] values)
    {
        return string.Format(CultureInfo.CurrentCulture, strings.GetString(key), values);
    }

    /// <summary>
    /// A count with the singular wording for one and the plural for any other number,
    /// such as "1 change" and "3 changes".
    /// </summary>
    public string FormatCount(int count, string oneKey, string otherKey)
    {
        return count == 1 ? GetString(oneKey) : Format(otherKey, count.ToString("N0", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// Formats with the one key when the count is 1, otherwise with the other key. The
    /// values fill the text as usual; the count is not added to them.
    /// </summary>
    public string FormatPlural(long count, string oneKey, string otherKey, params object[] values)
    {
        return Format(count == 1 ? oneKey : otherKey, values);
    }

    public string FormatWholeSize(long bytes)
    {
        return FormatSize(bytes, WholeFormat);
    }

    public string FormatTotalSize(long bytes)
    {
        return FormatSize(bytes, TotalFormat);
    }

    public string FormatItemSize(long bytes)
    {
        return FormatSize(bytes, ItemFormat);
    }

    /// <summary>
    /// A gigabyte or more with one decimal, as 1.4 GB; less in whole megabytes, as 312 MB.
    /// </summary>
    public string FormatCompactSize(long bytes)
    {
        if (bytes >= BytesPerGigabyte)
            return FormatTotalSize(bytes);

        long megabytes = Math.Max(1L, (long)Math.Round(bytes / BytesPerMegabyte));
        return Format(StringKeys.AppsSizeMegabytes, megabytes.ToString("N0", CultureInfo.CurrentCulture));
    }

    public string FormatShortDate(DateTimeOffset time)
    {
        return time.ToLocalTime().ToString(strings.GetString(StringKeys.FormatShortDate), CultureInfo.CurrentCulture);
    }

    public string FormatLongDate(DateTimeOffset time)
    {
        return time.ToLocalTime().ToString(strings.GetString(StringKeys.FormatLongDate), CultureInfo.CurrentCulture);
    }

    public string FormatLongDate(DateOnly date)
    {
        return date.ToString(strings.GetString(StringKeys.FormatLongDate), CultureInfo.CurrentCulture);
    }
    #endregion

    #region Private Methods
    private string FormatSize(long bytes, string numberFormat)
    {
        string number = bytes == 0 ? WholeFormat : (bytes / BytesPerGigabyte).ToString(numberFormat, CultureInfo.CurrentCulture);
        return Format(StringKeys.SizeGigabytes, number);
    }
    #endregion
}
