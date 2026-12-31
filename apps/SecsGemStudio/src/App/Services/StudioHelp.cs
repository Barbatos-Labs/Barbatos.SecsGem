// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using Barbatos.SecsGemStudio.Presentation;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>Says what Studio is, and opens what is beside it.</summary>
internal sealed class StudioHelp : IStudioHelp
{
    /// <summary>Gets the folder in which it is written what went wrong.</summary>
    public static string Logs { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SecsGemStudio", "logs");

    /// <inheritdoc/>
    public string Version { get; } = typeof(StudioHelp).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? string.Empty;

    /// <summary>Gets where a page of the manual is.</summary>
    public static string PageOf(string culture, string page) => Path.Combine(AppContext.BaseDirectory, "docs", culture, $"{page.Replace('/', Path.DirectorySeparatorChar)}.html");

    /// <inheritdoc/>
    public bool ShowManual(string culture, string page)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(PageOf(culture, page)) { UseShellExecute = true });
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public void ShowLogs()
    {
        // As long as nothing went wrong there is none.
        Directory.CreateDirectory(Logs);
        using var _ = Process.Start(new ProcessStartInfo(Logs) { UseShellExecute = true });
    }
}
