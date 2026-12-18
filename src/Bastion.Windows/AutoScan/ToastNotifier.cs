using System.Security;
using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Windows.Install;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace Bastion.Windows.AutoScan;

/// <summary>
/// Shows the automatic scan notification, as the Figma Notification frame (77:6220) shows
/// it: the title, one line on what is safe and what needs review, and Open, which starts
/// the installed Bastion through the bastion-tweaker: link.
/// </summary>
public static class ToastNotifier
{
    #region Static Methods
    public static string BuildXml(AutoScanSummary summary)
    {
        string title = SecurityElement.Escape(AutoScanNotificationText.Title(summary));
        string body = SecurityElement.Escape(AutoScanNotificationText.Body(summary));
        string open = WindowsInstallRegistration.Protocol + ":open";

        return $"""
            <toast launch="{open}" activationType="protocol">
              <visual>
                <binding template="ToastGeneric">
                  <text>{title}</text>
                  <text>{body}</text>
                </binding>
              </visual>
              <actions>
                <action content="Open" activationType="protocol" arguments="{open}" />
              </actions>
            </toast>
            """;
    }

    public static void Show(AutoScanSummary summary)
    {
        XmlDocument document = new XmlDocument();
        document.LoadXml(BuildXml(summary));
        ToastNotificationManager.CreateToastNotifier(WindowsInstallRegistration.AppUserModelId).Show(new ToastNotification(document));
    }
    #endregion
}
