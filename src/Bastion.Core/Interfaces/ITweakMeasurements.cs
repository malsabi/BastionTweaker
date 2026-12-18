using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// Values a tweak fills in when it is applied, named in braces in the catalog.
/// </summary>
public interface ITweakMeasurements
{
    /// <summary>
    /// The value for a name such as systemDrive or pageFileMegabytes; null when unknown.
    /// </summary>
    public string? Resolve(string name);

    public PageFileMeasurement? MeasurePageFile();
}
