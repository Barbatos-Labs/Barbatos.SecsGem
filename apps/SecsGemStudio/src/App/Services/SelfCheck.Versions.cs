// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Presentation;
using Barbatos.SecsGemStudio.Presentation.Updating;

namespace Barbatos.SecsGemStudio.App.Services;

internal sealed partial class SelfCheck
{
    /// <summary>Looks at the versions as somebody does for whom there is a newer one, and says what was not so.</summary>
    private async Task<List<string>> LookAtVersionsAsync(MainWindow window, string folder)
    {
        List<string> wrong = [];

        await versions.OpenCommand.ExecuteAsync(null);
        await SettleAsync();
        Picture(window, folder, "13-versions");
        Picture(window, folder, $"{Manual}/versions", window.VersionsPart);

        if (versions is not { State: VersionsState.Newer, CanUpdate: true, IsWithoutNotes: false })
        {
            wrong.Add($"A version that is newer was not offered: {versions.StateText}");
        }

        versions.CloseCommand.Execute(null);
        await SettleAsync();
        return wrong;
    }

    /// <summary>What is published, for a check that asks nobody outside and installs nothing.</summary>
    internal sealed class OnPaper(IStudioHelp help) : IStudioReleases, IStudioInstaller
    {
        private const string Newer = """
            <!-- en-US -->
            Machines that never stop, and a panel for their lots.

            ## New

            - **A line that keeps running.** Start it once, and one lot after the other goes through all of its machines.
            - The panel **Lots** shows where each lot is, and which units it has.
            - `{lot.id}` in a field is the lot that the step is about. See [the manual](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

            ## Better

            - The trace keeps the last 100,000 messages and no longer fills the memory.
            <!-- vi-VN -->
            Máy chạy liên tục, và một panel cho các lô.

            ## Mới

            - **Dây chuyền chạy không dừng.** Bấm một lần, các lô lần lượt đi qua mọi máy.
            - Panel **Lô hàng** cho biết mỗi lô đang ở đâu và gồm những sản phẩm nào.
            - Gõ `{lot.id}` vào một ô là lấy mã của lô mà bước đó đang làm. Xem [sách hướng dẫn](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

            ## Tốt hơn

            - Trace giữ 100.000 bản tin gần nhất và không còn làm đầy bộ nhớ.
            """;

        private const string This = """
            <!-- en-US -->
            The first one.
            <!-- vi-VN -->
            Bản đầu tiên.
            """;

        public bool CanInstall => true;

        public Task<IReadOnlyList<StudioRelease>> ListAsync(CancellationToken cancellationToken)
        {
            var (now, page) = (Version.Parse(help.Version.Split('-')[0]), new Uri("https://github.com/Barbatos-Labs/Barbatos.SecsGem/releases"));
            var next = new Version(now.Major, now.Minor + 1, 0);
            return Task.FromResult<IReadOnlyList<StudioRelease>>(
            [
                new StudioRelease(next, $"SecsGemStudio {next}", new DateTimeOffset(2027, 2, 15, 8, 0, 0, TimeSpan.Zero), Newer, page) { Installer = new ReleaseFile($"secsgemstudio-v{next}-setup.exe", page, 1, string.Empty) },
                new StudioRelease(now, $"SecsGemStudio {now}", new DateTimeOffset(2027, 1, 15, 8, 0, 0, TimeSpan.Zero), This, page),
            ]);
        }

        public Task<string> FetchAsync(ReleaseFile file, IProgress<double> progress, CancellationToken cancellationToken) => Task.FromResult(file.Name);

        public Task InstallAsync(string installer, ReleaseFile file, string? project) => Task.CompletedTask;

        public void ShowPage(Uri page)
        {
        }
    }
}
