// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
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
    private const string ArrangementKey = "studio.arrangement";
    private const string OwnArrangementsKey = "studio.own-arrangements";
    private const string AsksForVersionsKey = "studio.versions.ask";
    private const string VersionsAskedAtKey = "studio.versions.asked-at";
    private const string NewestVersionKey = "studio.versions.newest";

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

    /// <remarks>The check of Studio looks at the panels where everybody has them at first.</remarks>
    public string? Arrangement
    {
        get => SelfCheck.IsRunning ? null : preferences.Get<string?>(ArrangementKey, null);
        set => Keep(ArrangementKey, value);
    }

    public string? OwnArrangements
    {
        get => SelfCheck.IsRunning ? null : preferences.Get<string?>(OwnArrangementsKey, null);
        set => Keep(OwnArrangementsKey, value);
    }

    public bool AsksForVersions
    {
        get => preferences.Get(AsksForVersionsKey, true);
        set => Keep(AsksForVersionsKey, value);
    }

    public DateTimeOffset? VersionsAskedAt
    {
        get => DateTimeOffset.TryParse(preferences.Get<string?>(VersionsAskedAtKey, null), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : null;
        set => Keep(VersionsAskedAtKey, value?.ToString("O", CultureInfo.InvariantCulture));
    }

    public string? NewestVersion
    {
        get => SelfCheck.IsRunning ? null : preferences.Get<string?>(NewestVersionKey, null);
        set => Keep(NewestVersionKey, value);
    }

    // No path has a line break in it.
    public IReadOnlyList<string> Recent
    {
        get => preferences.Get<string?>(RecentKey, null)?.Split('\n', StringSplitOptions.RemoveEmptyEntries) ?? [];
        set => preferences.Set(RecentKey, string.Join('\n', value));
    }

    private void Keep<T>(string key, T value)
    {
        if (!SelfCheck.IsRunning)
        {
            preferences.Set(key, value);
        }
    }
}
