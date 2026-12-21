using System.Globalization;
using System.Text.RegularExpressions;

namespace HEAL.HeuristicLib.Tests.Docs.Reference;

/// <summary>
/// Keeps the literature citations of the documentation in the format of developer guidelines § 9.10: every citation
/// names exactly one entry of its page's reference list, every entry is cited, the list is sorted and ends the page, and
/// a source cited on several pages has the same entry everywhere.
/// </summary>
/// <remarks>
/// The contributing pages are left out, because the guidelines show the format with examples that cite nothing.
/// The bibliographic data itself is checked against its sources by hand.
/// </remarks>
public sealed partial class CitationDocumentationSpecs
{
    private const string ReferencesHeading = "\n## References\n";

    public static TheoryData<string> Pages { get; } = [.. PagePaths()];

    public static TheoryData<string> PagesWithReferences { get; } = [.. PagePaths().Where(page => Read(page).Contains(ReferencesHeading))];

    [Theory]
    [MemberData(nameof(Pages))]
    public void EveryCitationNamesOneEntry(string page)
    {
        var (body, entries) = Split(page);

        var unresolved = Citations(body)
            .Where(citation => entries.Count(citation.Matches) != 1)
            .Select(citation => citation.Text)
            .ToList();

        unresolved.ShouldBeEmpty($"{page} cites sources that do not name exactly one entry of its references");
    }

    [Theory]
    [MemberData(nameof(PagesWithReferences))]
    public void EveryEntryIsCited(string page)
    {
        var (body, entries) = Split(page);
        var citations = Citations(body).ToList();

        var uncited = entries
            .Where(entry => !citations.Any(citation => citation.Matches(entry)))
            .Select(entry => entry.Text)
            .ToList();

        uncited.ShouldBeEmpty($"{page} lists references that it does not cite");
    }

    [Theory]
    [MemberData(nameof(PagesWithReferences))]
    public void TheReferencesAreSortedAndEndThePage(string page)
    {
        var (_, entries) = Split(page);
        var references = Read(page).Split(ReferencesHeading)[1];

        references.ShouldNotContain("\n## ", customMessage: $"{page} has a section after its references");
        references.Split('\n').Where(line => line.Length > 0).ShouldAllBe(line => line.StartsWith("- "), $"{page} has references that are not list entries");
        entries.Select(entry => entry.SortKey).ShouldBe(entries.Select(entry => entry.SortKey).Order(SortKeyComparer), customMessage: $"{page} lists its references out of order");
    }

    [Fact]
    public void ASourceHasTheSameEntryOnEveryPage()
    {
        var differing = PagePaths()
            .Where(page => Read(page).Contains(ReferencesHeading))
            .SelectMany(page => Split(page).Entries)
            .GroupBy(entry => entry.SortKey)
            .Where(group => group.Select(entry => entry.Text).Distinct().Count() > 1)
            .Select(group => group.Key)
            .ToList();

        differing.ShouldBeEmpty("These sources have different entries on different pages");
    }

    private static readonly StringComparer SortKeyComparer = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);

    private static IEnumerable<string> PagePaths()
    {
        var docs = Path.Combine(FigureData.RepositoryRoot(), "docs");
        return Directory.EnumerateFiles(docs, "*.md", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(docs, path).Replace('\\', '/'))
            .Where(page => !page.StartsWith("contributing/") && !page.StartsWith(".vitepress/"))
            .Order(StringComparer.Ordinal);
    }

    private static string Read(string page)
    {
        return File.ReadAllText(Path.Combine(FigureData.RepositoryRoot(), "docs", page)).ReplaceLineEndings("\n");
    }

    private static (string Body, IReadOnlyList<Entry> Entries) Split(string page)
    {
        var parts = Read(page).Split(ReferencesHeading);
        if (parts.Length == 1)
        {
            return (parts[0], []);
        }

        var entries = parts[1].Split('\n')
            .Where(line => line.StartsWith("- "))
            .Select(line => Entry.Parse(page, line[2..]))
            .ToList();
        return (parts[0], entries);
    }

    private static IEnumerable<Citation> Citations(string body)
    {
        return CitationPattern().Matches(body).Select(match => new Citation(
            match.Value,
            match.Groups["first"].Value,
            match.Groups["second"].Success ? match.Groups["second"].Value : null,
            match.Groups["etal"].Success,
            match.Groups["year"].Value));
    }

    private sealed record Citation(string Text, string First, string? Second, bool EtAl, string Year)
    {
        public bool Matches(Entry entry)
        {
            var authors = entry.Surnames;
            if (entry.Year != Year || authors[0] != First)
            {
                return false;
            }

            if (EtAl)
            {
                return authors.Count >= 3;
            }

            return Second is not null ? authors.Count == 2 && authors[1] == Second : authors.Count == 1;
        }
    }

    private sealed record Entry(string Text, IReadOnlyList<string> Surnames, string Year)
    {
        public string SortKey => string.Join(" ", Surnames) + " " + Year;

        public static Entry Parse(string page, string text)
        {
            var match = EntryPattern().Match(text);
            match.Success.ShouldBeTrue($"{page} has a reference that does not start with its authors and year: {text}");
            var authors = match.Groups["authors"].Value;
            var surnames = AuthorPattern().Matches(authors).Select(author => author.Groups["surname"].Value).ToList();
            string.Concat(AuthorPattern().Matches(authors).Select(author => author.Value)).ShouldBe(authors, customMessage: $"{page} has a reference with malformed authors: {text}");
            return new Entry(text, surnames, match.Groups["year"].Value);
        }
    }

    // A surname: an optional particle and one capitalized word, such as De Jong, O'Neill or Gorges-Schleuter.
    private const string Surname = @"(?:De |Van |Von |Le )?\p{Lu}[\p{L}'’-]+";

    // Bean (1994), (Bean, 1994), Potter and De Jong (2000), Deb et al., 2002, also in a Source column or a list.
    [GeneratedRegex($@"(?<![\w-])(?<first>{Surname})(?: and (?<second>{Surname})|(?<etal> et al\.))?(?: \(|, )(?<year>\d{{4}}[a-z]?)\b")]
    private static partial Regex CitationPattern();

    [GeneratedRegex(@"^(?<authors>.+?) \((?<year>\d{4}[a-z]?)\)\. ")]
    private static partial Regex EntryPattern();

    // One author of an entry, Surname, I. I. with an optional ", Jr.", after the start, a comma or the final "and".
    [GeneratedRegex(@"(?:^|, | and )(?<surname>[^,]+?), \p{Lu}\.(?:[ -]?\p{Lu}\.)*(?:, Jr\.)?(?=, | and |$)")]
    private static partial Regex AuthorPattern();
}
