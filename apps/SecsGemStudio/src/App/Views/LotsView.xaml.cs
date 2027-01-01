// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using Barbatos.SecsGemStudio.Presentation.Graph;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>The lots of the line: where each of them is, and what became of its units.</summary>
public partial class LotsView : UserControl, IHasSearch
{
    /// <summary>Makes it.</summary>
    public LotsView() => InitializeComponent();

    /// <inheritdoc/>
    public void BeginSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }
}
