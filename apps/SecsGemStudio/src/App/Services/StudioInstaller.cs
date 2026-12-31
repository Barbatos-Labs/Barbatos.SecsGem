// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Barbatos.SecsGemStudio.Presentation;
using Barbatos.SecsGemStudio.Updates;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>Starts the installer of a newer Studio, and lets Windows open that one afterwards.</summary>
/// <remarks>
/// The installer finds the programs that have its files open, asks Windows to close them, and to start them again when
/// it is done. That is how every program is that is updated while it runs. Windows starts only those again that have
/// asked for it, and it does so with what they have said: here the project that was open.
/// </remarks>
internal sealed partial class StudioInstaller : IStudioInstaller
{
    /// <summary>Whoever has started this one has the uninstaller beside it. A folder that somebody has unpacked has none.</summary>
    private static readonly string Uninstaller = Path.Combine(AppContext.BaseDirectory, "unins000.exe");

    // Windows need not start it again after a fault, only after an update.
    private const int NotAfterACrash = 1;
    private const int NotAfterAHang = 2;
    private const int NotAfterAReboot = 8;

    /// <summary>Gets a value indicating whether an installer is at work that will close this Studio. Nobody is asked about their project then, because they have been.</summary>
    public static bool IsInstalling { get; private set; }

    /// <inheritdoc/>
    public bool CanInstall => File.Exists(Uninstaller);

    /// <inheritdoc/>
    public async Task InstallAsync(string installer, ReleaseFile file, string? project)
    {
        try
        {
            // While this is open nobody can put something else in its place, and it is read before anything is started.
            await using var held = new FileStream(installer, FileMode.Open, FileAccess.Read, FileShare.Read);

            if (!await StudioReleases.IsAsync(installer, file, CancellationToken.None))
            {
                throw new ReleasesException(ReleasesProblem.NotTheSame, $"{installer} is not what was fetched.");
            }

            _ = RegisterApplicationRestart(project is null ? null : $"\"{Path.TrimEndingDirectorySeparator(project)}\"", NotAfterACrash | NotAfterAHang | NotAfterAReboot);
            IsInstalling = true;

            // It shows how far it is and asks nothing: what somebody chose when they installed Studio is still so.
            using var run = Process.Start(new ProcessStartInfo(installer, ["/SILENT", "/SP-", "/NORESTART", "/CLOSEAPPLICATIONS", "/RESTARTAPPLICATIONS"]) { UseShellExecute = false });

            if (run is not null)
            {
                await run.WaitForExitAsync();
            }
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or UnauthorizedAccessException)
        {
            throw new ReleasesException(ReleasesProblem.Refused, exception.Message, exception);
        }
        finally
        {
            IsInstalling = false;
            _ = UnregisterApplicationRestart();
        }
    }

    /// <inheritdoc/>
    public void ShowPage(Uri page)
    {
        if (page.Scheme == Uri.UriSchemeHttps || page.Scheme == Uri.UriSchemeHttp)
        {
            try
            {
                using var _ = Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Win32Exception)
            {
                // There is no browser. What it would have shown is no reason to stop anything.
            }
        }
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegisterApplicationRestart(string? commandLine, int flags);

    [LibraryImport("kernel32.dll")]
    private static partial int UnregisterApplicationRestart();
}
