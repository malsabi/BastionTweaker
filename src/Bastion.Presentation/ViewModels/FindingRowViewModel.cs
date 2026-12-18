using CommunityToolkit.Mvvm.Input;

namespace Bastion.Presentation.ViewModels;

/// <summary>
/// One Finding row: an item's name and path, why it is listed, its size and a button
/// that shows it in File Explorer. Rows never delete anything.
/// </summary>
public sealed class FindingRowViewModel
{
    #region Properties
    public string Name { get; }

    public string Path { get; }

    public string Reason { get; }

    public string SizeText { get; }

    public long SizeOnDisk { get; }

    public IRelayCommand OpenFolderCommand { get; }
    #endregion

    public FindingRowViewModel(string name, string path, string reason, string sizeText, long sizeOnDisk, Action<string> openFolder)
    {
        Name = name;
        Path = path;
        Reason = reason;
        SizeText = sizeText;
        SizeOnDisk = sizeOnDisk;
        OpenFolderCommand = new RelayCommand(() => openFolder(path));
    }
}
