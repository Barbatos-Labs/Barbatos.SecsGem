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

    /// <summary>The machines from above, and what goes between them.</summary>
    Floor,

    /// <summary>What is selected, and what somebody can set of it.</summary>
    Details,

    /// <summary>What to do now in a sample.</summary>
    Guide,

    /// <summary>What an AI agent does here.</summary>
    Agents,

    /// <summary>What the factory makes, and how.</summary>
    Production,

    /// <summary>The lots that go through it.</summary>
    Lots,
}

/// <summary>What the pages are called.</summary>
public static class StudioPageNames
{
    /// <summary>Gets all pages, in the order in which somebody reads them in a menu.</summary>
    public static IReadOnlyList<StudioPage> All { get; } =
    [
        StudioPage.Project, StudioPage.Steps, StudioPage.Messages, StudioPage.Floor, StudioPage.Scenario, StudioPage.Machine, StudioPage.Production,
        StudioPage.Customers, StudioPage.Details, StudioPage.Trace, StudioPage.Lots, StudioPage.Issues, StudioPage.Agents, StudioPage.Guide,
    ];

    /// <summary>Gets the key of what a page is called.</summary>
    public static string Key(StudioPage page) => page switch
    {
        StudioPage.Project => "shell.tab-project",
        StudioPage.Steps => "shell.tab-nodes",
        StudioPage.Messages => "shell.tab-messages",
        StudioPage.Scenario => "shell.tab-scenario",
        StudioPage.Machine => "shell.tab-machine",
        StudioPage.Customers => "shell.tab-customers",
        StudioPage.Production => "shell.tab-production",
        StudioPage.Lots => "shell.tab-lots",
        StudioPage.Trace => "shell.tab-trace",
        StudioPage.Issues => "shell.tab-issues",
        StudioPage.Floor => "shell.tab-floor",
        StudioPage.Details => "inspector.title",
        StudioPage.Guide => "shell.tab-guide",
        _ => "shell.tab-agents",
    };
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
