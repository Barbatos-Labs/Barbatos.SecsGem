// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Running;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Running;

/// <summary>The switch that lets a scenario reach real machines.</summary>
/// <remarks>It is on for the places that the project has as it is shown. With another customer, or another address, it is off again.</remarks>
public sealed partial class OutsideViewModel : ObservableObject, IDisposable
{
    private readonly ProjectDesk _desk;
    private readonly IOutsideAccess _access;
    private readonly IStudioDialogs _dialogs;
    private readonly IUiThread _ui;
    private bool _isShowing;

    /// <summary>Makes it.</summary>
    public OutsideViewModel(ProjectDesk desk, IOutsideAccess access, IStudioDialogs dialogs, IUiThread ui)
    {
        (_desk, _access, _dialogs, _ui) = (desk, access, dialogs, ui);
        _desk.Changed += OnDeskChanged;
        _access.Changed += OnAccessChanged;
        Refresh();
    }

    /// <summary>Gets a value indicating whether anything in the project is outside, so that there is something to say.</summary>
    [ObservableProperty]
    public partial bool IsNeeded { get; private set; }

    /// <summary>Gets or sets a value indicating whether it may be reached.</summary>
    [ObservableProperty]
    public partial bool IsAllowed { get; set; }

    private IEnumerable<TcpTransport> Places => _desk.Project?.Links.Select(link => link.Transport).OfType<TcpTransport>().Distinct() ?? [];

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnDeskChanged;
        _access.Changed -= OnAccessChanged;
    }

    partial void OnIsAllowedChanged(bool value)
    {
        if (_isShowing)
        {
            return;
        }

        var places = Places.ToValueList();

        if (!value)
        {
            _access.Allowed = [];
        }
        else if (_dialogs.AskToGoOutside(string.Join('\n', places.Select(place => $"{place.Address}:{place.Port}"))))
        {
            _access.Allowed = places;
        }

        Refresh();
    }

    private void OnDeskChanged(object? sender, EventArgs e) => Refresh();

    private void OnAccessChanged(object? sender, EventArgs e) => _ui.InvokeAsync(Refresh);

    private void Refresh()
    {
        _isShowing = true;
        IsNeeded = Places.Any();
        IsAllowed = IsNeeded && _access.Allows(_desk.Project!.Links);
        _isShowing = false;
    }
}
