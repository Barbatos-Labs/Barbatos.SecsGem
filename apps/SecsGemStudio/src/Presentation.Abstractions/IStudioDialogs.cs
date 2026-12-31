// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation;

/// <summary>What somebody says when there is something that is not saved.</summary>
public enum SaveAnswer
{
    /// <summary>Save it first.</summary>
    Save,

    /// <summary>Go on, and it is lost.</summary>
    Discard,

    /// <summary>Do not go on.</summary>
    Cancel,
}

/// <summary>Asks somebody, and waits for the answer.</summary>
public interface IStudioDialogs
{
    /// <summary>Asks for the folder of a project that is there.</summary>
    /// <returns>The folder, or null if there is no answer.</returns>
    string? AskWhatToOpen();

    /// <summary>Asks where a project goes.</summary>
    /// <param name="name">A name to begin with.</param>
    /// <returns>The folder, or null if there is no answer.</returns>
    string? AskWhereToSave(string name);

    /// <summary>Asks for a package that somebody else has made.</summary>
    /// <returns>The file, or null if there is no answer.</returns>
    string? AskWhichPackage();

    /// <summary>Asks where a package goes. Whether one that is there may be replaced is asked as well.</summary>
    /// <param name="name">A name to begin with.</param>
    /// <param name="agent">The agent that wants it, or null if nobody does but the person who is asked.</param>
    /// <returns>The file, or null if there is no answer.</returns>
    string? AskWhereToExport(string name, string? agent = null);

    /// <summary>Asks whether real machines may get what a scenario sends.</summary>
    /// <param name="places">Where they are, a line for each.</param>
    bool AskToGoOutside(string places);

    /// <summary>Asks what becomes of changes that are not saved.</summary>
    SaveAnswer AskToSave(string project);

    /// <summary>Asks what somebody calls where they have put the panels.</summary>
    /// <param name="name">A name to begin with.</param>
    /// <returns>The name, or null if there is no answer.</returns>
    string? AskWhatToCallArrangement(string name);

    /// <summary>Asks whether what others wrote in the meantime may go.</summary>
    bool AskToOverwrite(string files);

    /// <summary>Says that something did not work.</summary>
    void Tell(string message);
}

/// <summary>What Studio is, and where it says more about itself than its window does.</summary>
public interface IStudioHelp
{
    /// <summary>Gets the version, as somebody would report it.</summary>
    string Version { get; }

    /// <summary>Opens the folder in which Studio writes what went wrong.</summary>
    void ShowLogs();

    /// <summary>Opens a page of the manual. It is beside the program, so that it is there without a network.</summary>
    /// <param name="culture">The language of the reader, such as "vi-VN".</param>
    /// <param name="page">Which one, without its extension: "index", or "codes/SGS2003" for what a code means.</param>
    /// <returns>Whether there is a program on this computer that shows it.</returns>
    bool ShowManual(string culture, string page);
}

/// <summary>What Studio remembers from one time to the next.</summary>
public interface IStudioSettings
{
    /// <summary>Gets or sets the language, such as "vi-VN".</summary>
    string? Culture { get; set; }

    /// <summary>Gets or sets the projects that were open last, the latest first.</summary>
    IReadOnlyList<string> Recent { get; set; }

    /// <summary>Gets or sets what the agents may do, or null if nobody has said so.</summary>
    string? AgentAccess { get; set; }

    /// <summary>Gets or sets how the trace says when something was, or null if nobody has said so.</summary>
    string? TraceTime { get; set; }

    /// <summary>Gets or sets where the panels were when the window was closed, or null if nobody has moved any.</summary>
    string? Arrangement { get; set; }

    /// <summary>Gets or sets the arrangements that somebody has kept under a name.</summary>
    string? OwnArrangements { get; set; }

    /// <summary>Gets or sets a value indicating whether Studio asks by itself for newer versions. It does until somebody says that it should not.</summary>
    bool AsksForVersions { get; set; }

    /// <summary>Gets or sets when it was asked last for newer versions, or null if it never was.</summary>
    DateTimeOffset? VersionsAskedAt { get; set; }

    /// <summary>Gets or sets the newest version that Studio has heard of, or null if it has of none.</summary>
    string? NewestVersion { get; set; }
}
