// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation.Arranging;

/// <summary>Where a panel is.</summary>
public enum PanelState
{
    /// <summary>Nowhere, until somebody wants it.</summary>
    Closed,

    /// <summary>In the window.</summary>
    Docked,

    /// <summary>At the edge of the window, with only its name.</summary>
    Tucked,

    /// <summary>In a window of its own.</summary>
    Floating,
}

/// <summary>The panels of the window, for whoever says where they go. The window has them, and this knows no window.</summary>
public interface IPanels
{
    /// <summary>Occurs when somebody has closed a panel in the window.</summary>
    event EventHandler<PageWantedEventArgs>? Closed;

    /// <summary>Gets where a panel is.</summary>
    PanelState StateOf(StudioPage page);

    /// <summary>Says whether only the name of a panel can be left. Where the work is that cannot be done, nor in a window of its own.</summary>
    bool CanTuck(StudioPage page);

    /// <summary>Opens a panel if it is closed, and brings it to the front of those that are in the same place.</summary>
    void Show(StudioPage page);

    /// <summary>Closes a panel. It is where it was when it is opened again.</summary>
    void Close(StudioPage page);

    /// <summary>Gives a panel a window of its own.</summary>
    void Float(StudioPage page);

    /// <summary>Puts a panel back to where it was before it had a window of its own, or before only its name was seen.</summary>
    void Dock(StudioPage page);

    /// <summary>Leaves only the name of a panel, and of those in the same place, at the edge of the window.</summary>
    void Tuck(StudioPage page);

    /// <summary>Gets where all of them are.</summary>
    Arrangement Read();

    /// <summary>Puts all of them somewhere.</summary>
    /// <param name="arrangement">Where they go. It has each of them once.</param>
    void Arrange(Arrangement arrangement);
}
