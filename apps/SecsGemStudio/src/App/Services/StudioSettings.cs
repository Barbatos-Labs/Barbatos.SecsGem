// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Presentation;
using Barbatos.Wpf.Storage;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>What Studio keeps for the person at this computer.</summary>
internal sealed class StudioSettings(IPreferences preferences) : IStudioSettings
{
    private const string CultureKey = "studio.culture";
    private const string RecentKey = "studio.recent";
    private const string AgentAccessKey = "studio.agent-access";
    private const string TraceTimeKey = "studio.trace-time";

    /// <summary>The file in which the installer writes the language that it was asked to speak.</summary>
    private static readonly string LanguageFile = Path.Combine(AppContext.BaseDirectory, "language.txt");

    /// <remarks>Whoever has not chosen one in Studio has the one that they chose when they installed it.</remarks>
    public string? Culture
    {
        get => preferences.Get<string?>(CultureKey, null) ?? (File.Exists(LanguageFile) ? File.ReadAllText(LanguageFile).Trim() : null);
        set => preferences.Set(CultureKey, value);
    }

    public string? AgentAccess
    {
        get => preferences.Get<string?>(AgentAccessKey, null);
        set => preferences.Set(AgentAccessKey, value);
    }

    public string? TraceTime
    {
        get => preferences.Get<string?>(TraceTimeKey, null);
        set => preferences.Set(TraceTimeKey, value);
    }

    // No path has a line break in it.
    public IReadOnlyList<string> Recent
    {
        get => preferences.Get<string?>(RecentKey, null)?.Split('\n', StringSplitOptions.RemoveEmptyEntries) ?? [];
        set => preferences.Set(RecentKey, string.Join('\n', value));
    }
}
