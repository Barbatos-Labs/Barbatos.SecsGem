// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Presentation.Running;

namespace Barbatos.SecsGemStudio.Presentation.Production;

/// <summary>The lot that the window follows through a run of the line: the drawing shows what it does, and the floor where it is.</summary>
public sealed class FollowedLot
{
    /// <summary>Makes it.</summary>
    public FollowedLot(RunFeed feed)
    {
        ArgumentNullException.ThrowIfNull(feed);

        // The next run has other lots, and some of them may be called the same.
        feed.Started += (_, _) => Lot = null;
    }

    /// <summary>Occurs when it is another one, or none.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets or sets what is written on its papers, or null while it is always the one that has begun last.</summary>
    public string? Lot
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
