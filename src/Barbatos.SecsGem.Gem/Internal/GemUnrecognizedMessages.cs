// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>The messages a host has had shown and no operator has said they have seen.</summary>
/// <remarks>
/// One for each terminal, since a new message takes the place of the one before it, and one for a
/// broadcast, which takes the place of all. Thread-safe: a host shows and an operator recognises.
/// </remarks>
internal sealed class GemUnrecognizedMessages
{
    private readonly object _gate = new();
    private GemTerminalMessage[] _waiting = [];

    internal IReadOnlyList<GemTerminalMessage> Waiting => Volatile.Read(ref _waiting);

    /// <summary>Counts a message in before it is shown, so that nobody can recognise it too early.</summary>
    /// <returns>What takes it out again when it was not shown after all.</returns>
    internal Action Add(GemTerminalMessage message)
    {
        lock (_gate)
        {
            var before = _waiting;
            GemTerminalMessage[] after = message.IsBroadcast
                ? [message]
                : [.. before.Where(one => one.IsBroadcast || one.TerminalId != message.TerminalId), message];

            Volatile.Write(ref _waiting, after);

            return () => Withdraw(message, before, after);
        }
    }

    /// <summary>Takes out what is on one terminal, a broadcast included.</summary>
    /// <returns><see langword="false"/> when there was nothing.</returns>
    internal bool Recognize(byte terminalId)
    {
        lock (_gate)
        {
            GemTerminalMessage[] left = [.. _waiting.Where(one => !one.IsBroadcast && one.TerminalId != terminalId)];

            if (left.Length == _waiting.Length)
            {
                return false;
            }

            Volatile.Write(ref _waiting, left);

            return true;
        }
    }

    private void Withdraw(GemTerminalMessage message, GemTerminalMessage[] before, GemTerminalMessage[] after)
    {
        lock (_gate)
        {
            // What it would have replaced is still on the screen, unless an operator has been there since.
            Volatile.Write(ref _waiting, ReferenceEquals(_waiting, after)
                ? before
                : [.. _waiting.Where(one => !ReferenceEquals(one, message))]);
        }
    }
}
