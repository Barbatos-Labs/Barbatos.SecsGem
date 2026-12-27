// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Mcp;

/// <summary>What the agents may do, and what they did.</summary>
internal sealed class AgentJournal(TimeProvider time)
{
    private const int Most = 200;

    private readonly Lock _gate = new();
    private readonly LinkedList<AgentCall> _calls = [];
    private long _last;
    private volatile AgentAccess _access = AgentAccess.Edit;

    /// <summary>Raised when one was added or what they may do has changed.</summary>
    public event EventHandler? Changed;

    public AgentAccess Access
    {
        get => _access;
        set
        {
            if (_access != value)
            {
                _access = value;
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public IReadOnlyList<AgentCall> Calls
    {
        get
        {
            lock (_gate)
            {
                return [.. _calls];
            }
        }
    }

    public void Add(string agent, string tool, AgentAnswer answer)
    {
        lock (_gate)
        {
            _calls.AddFirst(new AgentCall(++_last, time.GetUtcNow(), agent, tool, answer.Detail, answer.IsRefused, answer.IsTrial));

            if (_calls.Count > Most)
            {
                _calls.RemoveLast();
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
