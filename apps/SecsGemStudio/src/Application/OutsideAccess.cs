// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Editing;

namespace Barbatos.SecsGemStudio.Running;

/// <summary>The places, for as long as the project is open.</summary>
internal sealed class OutsideAccess : IOutsideAccess
{
    private ValueList<TcpTransport> _allowed = [];

    public OutsideAccess(IProjectSession session)
        => session.Changed += (_, change) =>
        {
            // Another project can have the same address and say something else there. So can a copy of this one, which has
            // the same identifier.
            if (change.Kind is ProjectChangeKind.Opened or ProjectChangeKind.Closed)
            {
                Allowed = [];
            }
        };

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public ValueList<TcpTransport> Allowed
    {
        get => Volatile.Read(ref _allowed);
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            if (!Interlocked.Exchange(ref _allowed, value).Equals(value))
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
