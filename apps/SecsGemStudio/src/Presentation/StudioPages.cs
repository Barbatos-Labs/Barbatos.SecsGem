// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation;

/// <summary>A page of the window.</summary>
public enum StudioPage
{
    /// <summary>The project, with its machines and scenarios.</summary>
    Project,

    /// <summary>The kinds of steps there are.</summary>
    Steps,

    /// <summary>The messages of the standards, and those that the project keeps.</summary>
    Messages,

    /// <summary>The drawing.</summary>
    Scenario,

    /// <summary>What a machine has.</summary>
    Machine,

    /// <summary>What is different for whom.</summary>
    Customers,

    /// <summary>What happened.</summary>
    Trace,

    /// <summary>What is wrong with the project.</summary>
    Issues,
}

/// <summary>Which page somebody wants to see.</summary>
public sealed class PageWantedEventArgs(StudioPage page) : EventArgs
{
    /// <summary>Gets the page.</summary>
    public StudioPage Page => page;
}

/// <summary>Brings a page of the window to the front, for whoever knows no window: a guide, or a menu.</summary>
public sealed class StudioPages
{
    /// <summary>Occurs when a page is to be seen.</summary>
    public event EventHandler<PageWantedEventArgs>? Wanted;

    /// <summary>Shows a page.</summary>
    public void Show(StudioPage page) => Wanted?.Invoke(this, new PageWantedEventArgs(page));
}
