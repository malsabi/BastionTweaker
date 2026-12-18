using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bastion.Presentation.ViewModels;

/// <summary>
/// One Category group: an expander with the group's icon, name, count and size, showing
/// its largest rows first and the rest after "Show all".
/// </summary>
public sealed partial class CategoryGroupViewModel : ObservableObject
{
    #region Constants
    public const int FirstRowCount = 3;
    #endregion

    #region Fields
    private readonly IReadOnlyList<FindingRowViewModel> allRows;
    #endregion

    #region Bindable Properties
    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ShowAllCommand))]
    public partial bool CanShowAll { get; set; }
    #endregion

    #region Properties
    public string Glyph { get; }

    public string Name { get; }

    public string CountText { get; }

    public string SizeText { get; }

    public long SizeOnDisk { get; }

    public string ShowAllText { get; }

    public ObservableCollection<FindingRowViewModel> Rows { get; }

    public IReadOnlyList<FindingRowViewModel> AllRows
    {
        get
        {
            return allRows;
        }
    }
    #endregion

    public CategoryGroupViewModel(string glyph, string name, string countText, string sizeText, long sizeOnDisk, string showAllText, IReadOnlyList<FindingRowViewModel> rows)
    {
        Glyph = glyph;
        Name = name;
        CountText = countText;
        SizeText = sizeText;
        SizeOnDisk = sizeOnDisk;
        ShowAllText = showAllText;
        allRows = rows;
        Rows = new ObservableCollection<FindingRowViewModel>(rows.Take(FirstRowCount));
        CanShowAll = rows.Count > FirstRowCount;
    }

    #region Private Methods
    [RelayCommand(CanExecute = nameof(CanShowAll))]
    private void ShowAll()
    {
        foreach (FindingRowViewModel row in allRows.Skip(Rows.Count))
            Rows.Add(row);

        CanShowAll = false;
    }
    #endregion
}
