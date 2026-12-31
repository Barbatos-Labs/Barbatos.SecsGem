// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Editing;

namespace Barbatos.SecsGemStudio.Presentation.Customers;

/// <summary>Asks with a dialog.</summary>
internal sealed class PackageExport(IUiThread ui, IStudioDialogs dialogs, IStudioTexts texts, IProjectPackages packages) : IPackageExport
{
    /// <inheritdoc/>
    public async Task<string?> ExportAsync(ProjectState state, string? agent = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        var name = state.Customer is { } customer ? $"{state.Project.Name} - {customer.Name}" : state.Project.Name;
        string? file = null;
        await ui.InvokeAsync(() => file = dialogs.AskWhereToExport(name, agent));

        if (file is null)
        {
            return null;
        }

        try
        {
            await packages.WriteAsync(state.Project, file);
            return file;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await ui.InvokeAsync(() => dialogs.Tell(texts.Fill("project.cannot-save", ("location", file), ("reason", exception.Message))));
            return null;
        }
    }
}
