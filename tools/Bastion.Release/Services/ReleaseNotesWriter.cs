using System.Globalization;
using System.Text;
using Bastion.Release.Enums;
using Bastion.Release.Models;

namespace Bastion.Release.Services;

/// <summary>
/// Writes release notes in Markdown under three headings: New for features, Improved for
/// performance and refactoring, Fixed for fixes. Each line is the commit's description
/// with its scope in front, and a breaking change says so. Commits of other types, such
/// as docs, test, ci or chore, are left out. Lines keep the order of the commits given.
/// </summary>
public static class ReleaseNotesWriter
{
    #region Constants
    private const string NewHeading = "### New";
    private const string ImprovedHeading = "### Improved";
    private const string FixedHeading = "### Fixed";
    private const string BreakingPrefix = "**Breaking:** ";
    #endregion

    #region Public Methods
    /// <summary>
    /// The notes for one release, without a version heading. Empty when nothing is listed.
    /// </summary>
    public static string Write(IEnumerable<ConventionalCommit> commits)
    {
        List<ConventionalCommit> listed = commits.Where(commit => SectionOf(commit) != NoteSection.Hidden).ToList();
        StringBuilder notes = new StringBuilder();

        AppendSection(notes, NewHeading, listed.Where(commit => SectionOf(commit) == NoteSection.New));
        AppendSection(notes, ImprovedHeading, listed.Where(commit => SectionOf(commit) == NoteSection.Improved));
        AppendSection(notes, FixedHeading, listed.Where(commit => SectionOf(commit) == NoteSection.Fixed));

        return notes.ToString().TrimEnd() + (notes.Length > 0 ? "\n" : string.Empty);
    }

    public static NoteSection SectionOf(ConventionalCommit commit)
    {
        return commit.Type switch
        {
            "feat" => NoteSection.New,
            "perf" or "refactor" => NoteSection.Improved,
            "fix" => NoteSection.Fixed,
            _ => commit.IsBreaking ? NoteSection.Improved : NoteSection.Hidden
        };
    }
    #endregion

    #region Static Methods
    private static void AppendSection(StringBuilder notes, string heading, IEnumerable<ConventionalCommit> commits)
    {
        List<ConventionalCommit> list = commits.ToList();

        if (list.Count == 0)
            return;

        notes.Append(heading).Append("\n\n");

        foreach (ConventionalCommit commit in list)
            notes.Append("- ").Append(LineOf(commit)).Append('\n');

        notes.Append('\n');
    }

    private static string LineOf(ConventionalCommit commit)
    {
        string description = Capitalize(commit.Description);
        string scoped = commit.Scope == null ? description : string.Create(CultureInfo.InvariantCulture, $"{Capitalize(commit.Scope)}: {commit.Description}");

        return commit.IsBreaking ? BreakingPrefix + scoped : scoped;
    }

    private static string Capitalize(string text)
    {
        if (text.Length == 0)
            return text;

        return char.ToUpperInvariant(text[0]) + text[1..];
    }
    #endregion
}
