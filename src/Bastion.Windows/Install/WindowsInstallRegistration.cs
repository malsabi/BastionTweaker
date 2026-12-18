using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Bastion.Windows.Install;

/// <summary>
/// Registers the installed copy with Windows, all under HKEY_LOCAL_MACHINE and the
/// all-users Start menu, which only administrators can change:
/// - a Start menu shortcut to Bastion.exe;
/// - an Installed apps entry whose uninstaller is "Bastion.Agent.exe uninstall" from the
///   installed folder, which also removes the scheduled tasks;
/// - the bastion-tweaker: link the notification's Open button uses, which starts
///   Bastion.exe with no arguments;
/// - the notification identity, so Windows shows the name and icon.
/// </summary>
public sealed class WindowsInstallRegistration : IInstallRegistration
{
    #region Constants
    public const string DisplayName = "Bastion Tweaker";
    public const string AppUserModelId = "BastionTweaker.Bastion";
    public const string Protocol = "bastion-tweaker";
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\BastionTweaker";
    private const string ProtocolKey = @"SOFTWARE\Classes\" + Protocol;
    private const string AppUserModelKey = @"SOFTWARE\Classes\AppUserModelId\" + AppUserModelId;
    private const string AppFileName = "Bastion.exe";
    private const string IconFileName = @"Assets\Bastion.png";
    private const string ShortcutFileName = DisplayName + ".lnk";
    private const string ShellProgId = "WScript.Shell";
    private const string Publisher = "malsabi";
    #endregion

    #region Public Methods
    public void Register(string installedFolder)
    {
        string app = Path.Join(installedFolder, AppFileName);
        string agent = Path.Join(installedFolder, InstallLocation.AgentFileName);
        CreateShortcut(app, installedFolder);

        using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

        using (RegistryKey uninstall = machine.CreateSubKey(UninstallKey, true))
        {
            uninstall.SetValue("DisplayName", DisplayName);
            uninstall.SetValue("DisplayVersion", Version());
            uninstall.SetValue("Publisher", Publisher);
            uninstall.SetValue("InstallLocation", installedFolder);
            uninstall.SetValue("DisplayIcon", app);
            uninstall.SetValue("UninstallString", $"\"{agent}\" uninstall");
            uninstall.SetValue("NoModify", 1, RegistryValueKind.DWord);
            uninstall.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            uninstall.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, FolderSize(installedFolder) / 1024), RegistryValueKind.DWord);
        }

        using (RegistryKey protocol = machine.CreateSubKey(ProtocolKey, true))
        {
            protocol.SetValue(string.Empty, "URL:" + DisplayName);
            protocol.SetValue("URL Protocol", string.Empty);

            using RegistryKey command = protocol.CreateSubKey(@"shell\open\command", true);
            command.SetValue(string.Empty, $"\"{app}\"");
        }

        using (RegistryKey identity = machine.CreateSubKey(AppUserModelKey, true))
        {
            identity.SetValue("DisplayName", DisplayName);
            identity.SetValue("IconUri", Path.Join(installedFolder, IconFileName));
        }
    }

    public void Unregister()
    {
        string shortcut = ShortcutPath();

        if (File.Exists(shortcut))
            File.Delete(shortcut);

        using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        machine.DeleteSubKeyTree(UninstallKey, false);
        machine.DeleteSubKeyTree(ProtocolKey, false);
        machine.DeleteSubKeyTree(AppUserModelKey, false);
    }
    #endregion

    #region Static Methods
    private static string ShortcutPath()
    {
        return Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), ShortcutFileName);
    }

    private static void CreateShortcut(string target, string workingFolder)
    {
        try
        {
            Type type = Type.GetTypeFromProgID(ShellProgId, true)!;
            dynamic shell = Activator.CreateInstance(type)!;
            dynamic shortcut = shell.CreateShortcut(ShortcutPath());
            shortcut.TargetPath = target;
            shortcut.WorkingDirectory = workingFolder;
            shortcut.IconLocation = target + ",0";
            shortcut.Description = DisplayName;
            shortcut.Save();
        }
        catch (COMException exception)
        {
            throw new InvalidOperationException($"The Start menu shortcut could not be created: {exception.Message}", exception);
        }
    }

    private static string Version()
    {
        string? version = typeof(WindowsInstallRegistration).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (version == null)
            return "0.0.0";

        int metadata = version.IndexOf('+', StringComparison.Ordinal);
        return metadata < 0 ? version : version[..metadata];
    }

    private static long FolderSize(string folder)
    {
        return new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length);
    }
    #endregion
}
