// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Running;

/// <summary>Rows that can change many at once. Whoever shows them hears of it once, and not of each.</summary>
/// <typeparam name="T">What a row is.</typeparam>
public sealed class RowCollection<T> : ObservableCollection<T>
{
    /// <summary>With fewer than this it is less work to hear of each: what is shown already stays as it is.</summary>
    internal const int Few = 24;

    /// <summary>Changes the rows, and says afterwards that they are others.</summary>
    /// <param name="change">Gets the rows to change them.</param>
    internal void Change(Action<List<T>> change)
    {
        change((List<T>)Items);
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
