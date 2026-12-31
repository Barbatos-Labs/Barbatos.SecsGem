// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Running;

/// <summary>Whether a scenario may reach a real machine or a real MES.</summary>
/// <remarks>
/// A command that goes to a machine by mistake is an accident in a factory. So it is off when Studio starts, it is
/// written down nowhere, and only a person turns it on, in the window. No tool of an agent knows of it.
/// </remarks>
public interface IOutsideAccess
{
    /// <summary>Comes when <see cref="IsAllowed"/> is another, on the thread of whoever changed it.</summary>
    event EventHandler? Changed;

    /// <summary>Gets or sets a value indicating whether it may. A run that is out there when it is turned off is stopped.</summary>
    bool IsAllowed { get; set; }
}
