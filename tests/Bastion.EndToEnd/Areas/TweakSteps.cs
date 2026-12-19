using Bastion.EndToEnd.Machine;
using Bastion.EndToEnd.Running;
using Microsoft.Win32;

namespace Bastion.EndToEnd.Areas;

public static class TweakSteps
{
    #region Constants
    public const string Area = "Tweaks";
    #endregion

    #region Static Methods
    public static IReadOnlyList<E2EStep> Create()
    {
        return [];
    }

    /// <summary>
    /// The registry values the catalog's tweaks change, for the before and after record.
    /// </summary>
    public static IEnumerable<(RegistryHive Hive, string Key, string Value)> WatchedValues(RunPaths paths)
    {
        return TweakSpec.Load(Path.Join(paths.Spec, "tweaks.json")).SelectMany(tweak => tweak.Operations).Where(operation => string.Equals(operation.Kind, "registryValue", StringComparison.Ordinal)).Select(operation => (operation.Hive, operation.Target, operation.ValueName)).ToList();
    }
    #endregion
}
