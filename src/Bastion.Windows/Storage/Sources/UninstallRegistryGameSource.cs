using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Microsoft.Win32;

namespace Bastion.Windows.Storage.Sources;

/// <summary>
/// Lists games from the Installed apps entries in the registry: entries Steam creates
/// ("Steam App" keys) and entries whose publisher is a known game publisher. Launchers
/// that register their games this way include Battle.net, Riot Client, EA app, Ubisoft
/// Connect and GOG Galaxy. Small installs are filtered out later by size.
/// </summary>
public sealed class UninstallRegistryGameSource : IInstalledGameSource
{
    #region Constants
    private const string UninstallKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string SteamAppPrefix = "Steam App ";
    private const string SteamSourceName = "Steam";
    #endregion

    #region Static Fields
    private static readonly string[] gamePublishers =
    [
        "Blizzard Entertainment", "Riot Games", "Electronic Arts", "Ubisoft", "Rockstar Games", "Bethesda",
        "CD PROJEKT", "Activision", "Square Enix", "BANDAI NAMCO", "SEGA", "2K", "Bungie", "Mojang",
        "GOG.com", "Wargaming", "Respawn", "HoYoverse", "miHoYo", "KRAFTON", "Embark Studios", "Facepunch",
        "Paradox Interactive", "Focus Entertainment", "Capcom", "KONAMI", "Warner Bros", "NetEase"
    ];

    private static readonly (RegistryHive Hive, RegistryView View)[] uninstallRoots =
    [
        (RegistryHive.LocalMachine, RegistryView.Registry64),
        (RegistryHive.LocalMachine, RegistryView.Registry32),
        (RegistryHive.CurrentUser, RegistryView.Registry64)
    ];
    #endregion

    #region Public Methods
    public IReadOnlyList<InstalledGame> GetGames(StorageLocations locations)
    {
        List<InstalledGame> games = [];

        foreach ((RegistryHive hive, RegistryView view) in uninstallRoots)
        {
            using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view);
            using RegistryKey? uninstallKey = baseKey.OpenSubKey(UninstallKeyPath);

            if (uninstallKey == null)
                continue;

            foreach (string entryName in uninstallKey.GetSubKeyNames())
            {
                using RegistryKey? entry = uninstallKey.OpenSubKey(entryName);
                InstalledGame? game = entry == null ? null : ReadEntry(entryName, entry);

                if (game != null)
                    games.Add(game);
            }
        }

        return games;
    }
    #endregion

    #region Static Methods
    private static InstalledGame? ReadEntry(string entryName, RegistryKey entry)
    {
        string? installPath = entry.GetValue("InstallLocation") as string;
        string? publisher = entry.GetValue("Publisher") as string;
        string name = entry.GetValue("DisplayName") as string ?? entryName;

        if (string.IsNullOrWhiteSpace(installPath))
            return null;

        installPath = installPath.Trim().Trim('"');

        if (entryName.StartsWith(SteamAppPrefix, StringComparison.OrdinalIgnoreCase))
            return new InstalledGame { Name = name, InstallPath = installPath, Source = SteamSourceName };

        string? knownPublisher = publisher == null ? null : gamePublishers.FirstOrDefault(candidate => publisher.Contains(candidate, StringComparison.OrdinalIgnoreCase));

        if (knownPublisher == null)
            return null;

        return new InstalledGame { Name = name, InstallPath = installPath, Source = publisher! };
    }
    #endregion
}
