// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text.RegularExpressions;
using static Barbatos.SecsGem.Catalog.UnitTests.SecsCatalogRefusalPartitionTests;

namespace Barbatos.SecsGem.Catalog.UnitTests;

/// <summary>
/// The partition's figures, as the prose repeats them, checked against the partition itself.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="SecsCatalogRefusalPartitionTests"/> pins the numbers in code, and four documents
/// repeat them by hand: the working agreement, the root README, the Catalog README and the two
/// package READMEs that count their own stream. Nothing tied the two together, and the handover
/// that asked for this found four of <c>CLAUDE.md</c>'s figures a chapter out of date. Writing this
/// file found two more that nobody had noticed - stream 15 "ships sixteen pairs" where it ships
/// twenty-one, and "answers S9F5 for thirteen of its twenty-seven pairs" where it answers six - so
/// a figure the prose states and nothing checks goes stale even when every chapter means to update
/// it.
/// </para>
/// <para>
/// <strong>Every figure here is computed</strong> from <see cref="SecsCatalogRefusalPartitionTests.Refused"/>
/// and the catalogue, never typed, so a chapter that moves a row fails this file at every sentence
/// that still says the old number - which is the grep the handover said every chapter has to do,
/// made into a test. Each site anchors on the words around its figure, and a sentence that has been
/// rewritten so that its anchor no longer matches fails too: a figure that disappeared from the
/// prose is either gone on purpose, and its site goes with it, or reworded, and its site follows.
/// </para>
/// <para>
/// What it deliberately does not read is a figure about the past. "Held twenty-two and holds
/// twenty" is checked for the second number only, and <c>CHAPTERS.md</c> and <c>HANDOVER.md</c>
/// are not read at all: each says it is a record of what was true when it was written, and a test
/// that forced a chapter's account to agree with a later one would be rewriting history.
/// </para>
/// </remarks>
public class SecsCatalogDocumentedFiguresTests
{
    /// <summary>One figure, or several in one sentence, and the words that find them.</summary>
    /// <param name="Pattern">
    /// A regular expression over the document with its whitespace collapsed, one capture group per
    /// figure; a figure may be written in digits or in words.
    /// </param>
    /// <param name="Expected">What each capture group must read, in order.</param>
    private sealed record Site(string Pattern, params int[] Expected);

    private const string Number = @"([A-Za-z]+(?:-[a-z]+)?|\d+)";

    private static readonly Lazy<string> Root = new(FindRepositoryRoot);

    private static int Primaries => SecsCatalog.Messages.Count(message => message.IsPrimary);

    private static int RefusedCount => Refused.Length;

    private static int Declared => Primaries - RefusedCount;

    private static int Count(Reason reason) => Refused.Count(refusal => refusal.Reason == reason);

    private static int StreamsHolding => Refused.Select(refusal => refusal.Stream).Distinct().Count();

    private static int StreamsWhole => SecsCatalog.Streams.Count - StreamsHolding;

    private static int GapFreeCount => GapFree().Length;

    private static int GapFreeFirmer => Refused.Count(refusal =>
        refusal.Reason == Reason.FirmerRow
        && GapFree().Contains($"S{refusal.Stream}F{refusal.Function}", StringComparer.Ordinal));

    private static int MeasuresInUse => Enum.GetValues<Reason>().Count(reason => Count(reason) > 0);

    private static int FirmerRowsCitingAnIllustratedRow => Refused.Count(refusal =>
        refusal.Reason == Reason.FirmerRow && Row(refusal.Decides).IsRepresentative);

    private static int StreamPrimaries(byte stream)
    {
        Assert.True(SecsCatalog.TryGetStream(stream, out var info));
        return info!.Messages.Count(message => message.IsPrimary);
    }

    private static int StreamRefused(byte stream) => Refused.Count(refusal => refusal.Stream == stream);

    private static int StreamServed(byte stream) => StreamPrimaries(stream) - StreamRefused(stream);

    [Fact]
    public void The_working_agreement_states_the_partition_as_it_is()
    {
        Check(
            "CLAUDE.md",
            new(
                $@"{Number} of the reference's {Number} primaries are declared and the other \*\*{Number} are a partition\*\*",
                Declared, Primaries, RefusedCount),
            new(
                $@"The \*\*{Number}\*\* measures and their counts: the field the row turns on \({Number}\), "
                + $@"producer and reader \({Number}\), a name with no second instance \({Number}\), "
                + $@"a firmer row does the job \({Number}\), the addition is unobservable \({Number}\), "
                + $@"the standard is contradicted \({Number}\), the addressing is missing \({Number}\)",
                MeasuresInUse,
                Count(Reason.FieldTheRowTurnsOn),
                Count(Reason.ProducerAndReader),
                Count(Reason.NameAlone),
                Count(Reason.FirmerRow),
                Count(Reason.UnobservableAddition),
                Count(Reason.StandardContradicted),
                Count(Reason.AddressingMissing)),
            new($@"{Number} streams hold them and the other {Number} are served whole", StreamsHolding, StreamsWhole),
            new(
                $@"\*\*{Number} of the {Number} are gap-free\*\* - [^.]* - and {Number} of those {Number} are refused because a firmer row does their job",
                GapFreeCount, RefusedCount, GapFreeFirmer, GapFreeCount),
            new($@"""A firmer row does the job"" held twenty-two and holds {Number}", Count(Reason.FirmerRow)),
            new($@"It is still the largest, at {Number}\.", Count(Reason.FirmerRow)),
            new($@"producer and reader held sixteen, the largest count in the table, and holds {Number}", Count(Reason.ProducerAndReader)),
            new($@"`AddressingMissing` is down to \*\*{Number}\*\* row", Count(Reason.AddressingMissing)),
            new($@"answers it for {Number} now, and nobody calls that a claim", StreamRefused(15)),

            // Stream 15, twice: once in the layering diagram and once where the rival spellings
            // are blamed for how long it took.
            new($@"{Number} of {Number} pairs\. Nine have a primary and a reply", StreamServed(15), StreamPrimaries(15)),
            new($@"which is why stream 15 ships {Number} pairs of {Number}", StreamServed(15), StreamPrimaries(15)),

            // And the recipe streams beside it, in the diagram's first line - stream 19's one
            // being the chapter that diffed the firmer-row bodies.
            new($@"E5 stream 15, {Number} rows of stream 20 and {Number} of stream 19", StreamServed(20), StreamServed(19)),
            new($@"{Number} are out and {Number} is served\.", StreamRefused(19), StreamServed(19)));

        // The largest measure is the one the working agreement says it is.
        Assert.Equal(Reason.FirmerRow, Enum.GetValues<Reason>().MaxBy(Count));
    }

    [Fact]
    public void The_root_README_states_the_partition_as_it_is()
    {
        Check(
            "README.md",
            new($@"\*\*{Number} of the reference's {Number} primaries are declared\.\*\*", Declared, Primaries),
            new($@"The other {Number} are not ""rows nobody has got to""", RefusedCount),
            new($@"\| the field the row turns on is undefined[^|]*\| {Number} \|", Count(Reason.FieldTheRowTurnsOn)),
            new($@"\| some code at the far end must act on the value[^|]*\| {Number} \|", Count(Reason.ProducerAndReader)),
            new($@"\| the name's object appears nowhere else[^|]*\| {Number} \|", Count(Reason.NameAlone)),
            new($@"\| a row this repository already serves does the same job[^|]*\| {Number} \|", Count(Reason.FirmerRow)),
            new($@"\| every field reads and the job is new[^|]*\| {Number} \|", Count(Reason.UnobservableAddition)),
            new($@"\| the row describes a transaction the standard it names does not have \| {Number} \|", Count(Reason.StandardContradicted)),
            new($@"\| one undefined name addresses the capability[^|]*\| {Number} \|", Count(Reason.AddressingMissing)),
            new(
                $@"{Number} of the {Number} are gap-free, and {Number} of those {Number} are refused because a firmer row",
                GapFreeCount, RefusedCount, GapFreeFirmer, GapFreeCount),
            new(
                $@"{Number} of the reference's {Number} streams hold the {Number}; the other {Number} are served whole",
                StreamsHolding, SecsCatalog.Streams.Count, RefusedCount, StreamsWhole),
            new($@"\*\*{Number} of the stream's {Number} pairs\.\*\*", StreamServed(15), StreamPrimaries(15)),
            new($@"And \*\*{Number} of stream 20's {Number}\*\*: S20F9 and S20F11", StreamServed(20), StreamPrimaries(20)),
            new($@"And \*\*{Number} of stream 19's {Number}\*\*: S19F3", StreamServed(19), StreamPrimaries(19)),
            new($@"\| next \| \*\*The {Number} refused primaries\*\*, re-read one measure at a time", RefusedCount));
    }

    [Fact]
    public void The_Catalog_README_states_the_partition_as_it_is()
    {
        Check(
            "src/Barbatos.SecsGem.Catalog/README.md",
            new(
                $@"{Number} of the reference's \*\*{Number} primaries\*\* are declared by nothing in this repository, and {Number} are\.",
                RefusedCount, Primaries, Declared),
            new($@"\| the field the row turns on \| {Number} \|", Count(Reason.FieldTheRowTurnsOn)),
            new($@"\| producer and reader \| {Number} \|", Count(Reason.ProducerAndReader)),
            new($@"\| a name with no second instance \| {Number} \|", Count(Reason.NameAlone)),
            new($@"\| a firmer row does the job \| {Number} \|", Count(Reason.FirmerRow)),
            new($@"\| the addition is unobservable \| {Number} \|", Count(Reason.UnobservableAddition)),
            new($@"\| the standard is contradicted \| {Number} \|", Count(Reason.StandardContradicted)),
            new($@"\| the addressing is missing \| {Number} \|", Count(Reason.AddressingMissing)),
            new(
                $@"\*\*{Number} of the {Number} are gap-free\*\*, and the figure is measured rather than asserted",
                GapFreeCount, RefusedCount),
            new($@"{Number} of those {Number} are refused because a firmer row does their job", GapFreeFirmer, GapFreeCount),
            new(
                $@"where \*\*neither\*\* is better documented, which is {Number} of the {Number}, the reason is that a served row",
                FirmerRowsCitingAnIllustratedRow, Count(Reason.FirmerRow)),
            new($@"held twenty-two and holds {Number}\. Of the twenty-two", Count(Reason.FirmerRow)),

            // The figure that retired the routing-table measure, and the one a chapter moving a
            // stream 15 row is least likely to remember: it read "thirteen" for seven chapters.
            new($@"Stream 15 answers S9F5 for {Number} of its {Number} pairs", StreamRefused(15), StreamPrimaries(15)),
            new(
                $@"and stream 20, {Number} of whose rows are served now, answers it for {Number} of its {Number}\.",
                StreamServed(20), StreamRefused(20), StreamPrimaries(20)));
    }

    [Fact]
    public void The_packages_that_count_their_own_stream_count_it_as_it_is()
    {
        Check(
            "src/Barbatos.SecsGem.Recipes/README.md",
            new Site($@"[A-Za-z]+ of this package's {Number} stream 15 pairs", StreamServed(15)),
            new Site(
                $@"\*\*{Number}\*\* of stream 20's {Number} are rows this repository already answers",
                Refused.Count(refusal => refusal.Stream == 20 && refusal.Reason == Reason.FirmerRow),
                StreamPrimaries(20)),
            new Site($@"and the last {Number} are served, below", StreamServed(20)),
            new Site(
                $@"This package implements stream 15, {Number} rows of stream 20 and {Number} of stream 19\.",
                StreamServed(20),
                StreamServed(19)),
            new Site(
                $@"\*\*{Number} of the {Number} are rows this package already answers\*\*",
                Refused.Count(refusal => refusal.Stream == 19 && refusal.Reason == Reason.FirmerRow),
                StreamPrimaries(19)));

        Check(
            "src/Barbatos.SecsGem.Gem/README.md",
            new Site($@"\| One pair of stream 7 \| {Number} of its {Number} primaries are here now", StreamServed(7), StreamPrimaries(7)));

        // And the sentence above has to be about one pair, or its row is mislabelled.
        Assert.Equal(1, StreamRefused(7));
    }

    [Fact]
    public void A_figure_is_read_in_words_or_in_digits_and_a_misspelt_one_is_not_read_at_all()
    {
        // The reader this file stands on, checked on its own so that a failure above is about the
        // documents and never about the arithmetic.
        Assert.Equal(49, ReadFigure("forty-nine"));
        Assert.Equal(49, ReadFigure("Forty-nine"));
        Assert.Equal(21, ReadFigure("Twenty-one"));
        Assert.Equal(20, ReadFigure("twenty"));
        Assert.Equal(11, ReadFigure("Eleven"));
        Assert.Equal(274, ReadFigure("274"));
        Assert.Equal(0, ReadFigure("none"));
        Assert.Null(ReadFigure("fourty-nine"));
        Assert.Null(ReadFigure("forty-ten"));
        Assert.Null(ReadFigure("several"));
    }

    /// <summary>Checks every site in one document, and reports every disagreement at once.</summary>
    private static void Check(string relativePath, params Site[] sites)
    {
        var path = Path.Combine(Root.Value, relativePath);
        Assert.True(File.Exists(path), $"{relativePath} is not in the repository at {Root.Value}");

        // Whitespace collapsed, so a figure reads the same whichever line it was wrapped onto.
        var text = Regex.Replace(File.ReadAllText(path), @"\s+", " ");
        var failures = new List<string>();

        foreach (var site in sites)
        {
            var matches = Regex.Matches(text, site.Pattern, RegexOptions.CultureInvariant);
            if (matches.Count == 0)
            {
                failures.Add($"no sentence matches /{site.Pattern}/ - reworded, or gone on purpose?");
                continue;
            }

            foreach (Match match in matches)
            {
                Assert.Equal(site.Expected.Length, match.Groups.Count - 1);

                for (var i = 0; i < site.Expected.Length; i++)
                {
                    var written = match.Groups[i + 1].Value;
                    if (ReadFigure(written) != site.Expected[i])
                    {
                        failures.Add(
                            $"\"{match.Value}\" says {written} where the partition says {site.Expected[i]} ({Words(site.Expected[i])})");
                    }
                }
            }
        }

        Assert.True(
            failures.Count == 0,
            $"{relativePath} no longer states the partition as it is:{Environment.NewLine}  "
            + string.Join($"{Environment.NewLine}  ", failures));
    }

    /// <summary>Reads a figure written as digits or as English words below a hundred.</summary>
    private static int? ReadFigure(string written)
    {
        if (int.TryParse(written, NumberStyles.None, CultureInfo.InvariantCulture, out var digits))
        {
            return digits;
        }

        var lower = written.ToLowerInvariant();
        if (lower == "none")
        {
            return 0;
        }

        for (var n = 0; n < 100; n++)
        {
            if (Words(n) == lower)
            {
                return n;
            }
        }

        return null;
    }

    /// <summary>A number below a hundred as the documents write it: lower case, tens hyphenated.</summary>
    private static string Words(int n)
    {
        string[] units =
        [
            "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
            "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen",
        ];
        string[] tens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

        if (n < 20)
        {
            return units[n];
        }

        if (n < 100)
        {
            return n % 10 == 0 ? tens[n / 10] : $"{tens[n / 10]}-{units[n % 10]}";
        }

        return n.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The checkout this test runs from: the nearest directory above it holding the solution.</summary>
    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Barbatos.SecsGem.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException(
            $"No Barbatos.SecsGem.slnx above {AppContext.BaseDirectory}: these tests read the repository's own documents, so they run from a checkout.");
    }
}
