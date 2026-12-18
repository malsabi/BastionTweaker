using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bastion.Presentation.ViewModels;

/// <summary>
/// One Category group: an expander with the group's icon, name, count and size, showing
/// its largest rows first and the rest after "Show all". A paged group, such as the items a
/// clean skipped, shows a page of rows at a time and the next page after "Show more", so
/// hundreds of rows are never built at once.
/// </summary>
public sealed partial class CategoryGroupViewModel : ObservableObject
{
    #region Constants
    public const int FirstRowCount = 3;
    public const int PageRowCount = 50;
    #endregion

    #region Fields
    private readonly IReadOnlyList<FindingRowViewModel> allRows;
    private readonly int pageSize;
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

    public CategoryGroupViewModel(string glyph, string name, string countText, string sizeText, long sizeOnDisk, string showAllText, IReadOnlyList<FindingRowViewModel> rows) : this(glyph, name, countText, sizeText, sizeOnDisk, showAllText, rows, FirstRowCount, false)
    {
    }

    private CategoryGroupViewModel(string glyph, string name, string countText, string sizeText, long sizeOnDisk, string showAllText, IReadOnlyList<FindingRowViewModel> rows, int firstCount, bool paged)
    {
        pageSize = paged ? firstCount : 0;
        Glyph = glyph;
        Name = name;
        CountText = countText;
        SizeText = sizeText;
        SizeOnDisk = sizeOnDisk;
        ShowAllText = showAllText;
        allRows = rows;
        Rows = new ObservableCollection<FindingRowViewModel>(rows.Take(firstCount));
        CanShowAll = rows.Count > firstCount;
    }

    #region Private Methods
    [RelayCommand(CanExecute = nameof(CanShowAll))]
    private void ShowAll()
    {
        IEnumerable<FindingRowViewModel> next = allRows.Skip(Rows.Count);

        if (pageSize > 0)
            next = next.Take(pageSize);

        foreach (FindingRowViewModel row in next.ToList())
            Rows.Add(row);

        CanShowAll = Rows.Count < allRows.Count;
    }
    #endregion

    #region Static Methods
    /// <summary>
    /// A collapsed group that shows <see cref="PageRowCount"/> rows when opened and the next
    /// page each time "Show more" is pressed.
    /// </summary>
    public static CategoryGroupViewModel CreatePaged(string glyph, string name, string countText, string sizeText, long sizeOnDisk, string showMoreText, IReadOnlyList<FindingRowViewModel> rows)
    {
        return new CategoryGroupViewModel(glyph, name, countText, sizeText, sizeOnDisk, showMoreText, rows, PageRowCount, true);
    }
    #endregion
}
