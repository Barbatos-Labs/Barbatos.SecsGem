// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Finding;

/// <summary>One field for everything: somebody types a word, and Enter does it or goes there.</summary>
public sealed partial class FinderViewModel(IEnumerable<IFindSource> sources, DrawingFinds drawing, IStudioTexts texts) : ObservableObject
{
    private const int MostRows = 100;
    private const int MostRecent = 5;

    private readonly List<(string What, string Title)> _recent = [];
    private IReadOnlyList<Entry> _all = [];

    // What was looked for in the drawing last, and which of it somebody has been taken to.
    private string _last = string.Empty;
    private object? _at;

    /// <summary>Gets a value indicating whether it is to be seen.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>Gets a value indicating whether it looks in the drawing alone.</summary>
    [ObservableProperty]
    public partial bool IsOfDrawing { get; private set; }

    /// <summary>Gets what it says above the field.</summary>
    public string Title => texts[IsOfDrawing ? "find.title-drawing" : "find.title"];

    /// <summary>Gets what somebody can type.</summary>
    public string Hint => texts[IsOfDrawing ? "find.hint-drawing" : "find.hint"];

    /// <summary>Gets or sets what somebody looks for.</summary>
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <summary>Gets what has these words, the best first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Found> Items { get; private set; } = [];

    /// <summary>Gets or sets the one that Enter takes.</summary>
    [ObservableProperty]
    public partial Found? Selected { get; set; }

    /// <summary>Gets what is said below the rows if they are not all, or if there are none.</summary>
    [ObservableProperty]
    public partial string? Rest { get; private set; }

    /// <summary>Looks everywhere.</summary>
    [RelayCommand]
    private void Open() => Begin(isOfDrawing: false);

    /// <summary>Looks in the drawing.</summary>
    [RelayCommand]
    private void OpenDrawing() => Begin(isOfDrawing: true);

    [RelayCommand]
    private void Close()
    {
        IsOpen = false;
        (_all, Items, Selected) = ([], [], null);
    }

    /// <summary>Does what is chosen, or what is given.</summary>
    [RelayCommand]
    private void Choose(Found? found)
    {
        if ((found ?? Selected) is not { } chosen)
        {
            return;
        }

        if (IsOfDrawing)
        {
            (_last, _at) = (Search, chosen.Target);
        }
        else
        {
            _recent.Remove((chosen.What, chosen.Title));
            _recent.Insert(0, (chosen.What, chosen.Title));
            _recent.RemoveRange(Math.Min(MostRecent, _recent.Count), Math.Max(0, _recent.Count - MostRecent));
        }

        // It is out of the way before anything happens: what is done may want the keyboard.
        Close();
        chosen.Do();
    }

    /// <summary>Goes to the next place in the drawing that has the words which somebody has looked for.</summary>
    [RelayCommand]
    private void Next() => Turn(1);

    /// <summary>Goes to the place before.</summary>
    [RelayCommand]
    private void Before() => Turn(-1);

    partial void OnSearchChanged(string value) => Fill();

    private void Begin(bool isOfDrawing)
    {
        IsOfDrawing = isOfDrawing;
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Hint));
        _all = [.. (isOfDrawing ? drawing.All() : [new Found(texts["find.command"], texts["keys.find-step"], OpenDrawing) { Keys = "Ctrl+F" }, .. sources.SelectMany(source => source.All())]).Select(found => new Entry(found))];
        Search = isOfDrawing ? _last : string.Empty;
        Fill();
        IsOpen = true;
    }

    private void Turn(int by)
    {
        if (_last.Length == 0)
        {
            OpenDrawing();
            return;
        }

        var words = Words(_last);
        var places = drawing.All().Where(found => new Entry(found).RankOf(words) is not null).ToList();

        if (places.Count > 0)
        {
            var at = places.FindIndex(found => Equals(found.Target, _at));
            var next = places[at < 0 ? (by > 0 ? 0 : places.Count - 1) : (at + by + places.Count) % places.Count];
            _at = next.Target;
            next.Do();
        }
    }

    private void Fill()
    {
        var words = Words(Search);
        List<Found> fitting =
        [
            .. words.Length == 0 && !IsOfDrawing
                ? _all.OrderBy(entry => _recent.IndexOf((entry.Found.What, entry.Found.Title)) is >= 0 and var place ? place : MostRecent).Select(entry => entry.Found)
                : _all.Select(entry => (entry.Found, Rank: entry.RankOf(words))).Where(pair => pair.Rank is not null).OrderBy(pair => pair.Rank).Select(pair => pair.Found),
        ];

        Items = fitting.Count > MostRows ? fitting.GetRange(0, MostRows) : fitting;
        Selected = Items.Count > 0 ? Items[0] : null;
        Rest = Items.Count == 0 ? texts["find.nothing"] : fitting.Count > MostRows ? texts.Fill("find.more", ("count", $"{fitting.Count - MostRows}")) : null;
    }

    private static string[] Words(string typed) => Folding.Fold(typed).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Something to look for, with its words as they are compared.</summary>
    private sealed class Entry(Found found)
    {
        private readonly string _title = Folding.Fold(found.Title);
        private readonly string _named = Folding.Fold(string.Join('\n', found.Title, found.What, found.Number));
        private readonly string _all = Folding.Fold(string.Join('\n', found.Title, found.What, found.Number, found.Detail, found.Also));

        public Found Found => found;

        /// <summary>Says how well it fits, 0 best, or null if it lacks a word.</summary>
        public int? RankOf(string[] words)
        {
            var typed = string.Join(' ', words);

            return !words.All(word => _all.Contains(word, StringComparison.Ordinal)) ? null
                : _title == typed ? 0
                : _title.StartsWith(typed, StringComparison.Ordinal) ? 1
                : words.All(word => BeginsIn(_title, word)) ? 2
                : words.All(word => BeginsIn(_named, word)) ? 3
                : words.All(word => _title.Contains(word, StringComparison.Ordinal)) ? 4
                : words.All(word => BeginsIn(_all, word)) ? 5
                : 6;
        }

        private static bool BeginsIn(string text, string word)
        {
            for (var at = text.IndexOf(word, StringComparison.Ordinal); at >= 0; at = text.IndexOf(word, at + 1, StringComparison.Ordinal))
            {
                if (at == 0 || !char.IsLetterOrDigit(text[at - 1]))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
