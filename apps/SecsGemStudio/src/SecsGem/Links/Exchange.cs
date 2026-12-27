// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>What a node sent, and what came back.</summary>
/// <remarks>
/// The library gives a host the code of an answer and keeps the message, and a scenario wants to see the
/// message too. It goes with the flow of control from the node to the cable, where the frames are.
/// </remarks>
internal sealed class Exchange : IDisposable
{
    private static readonly AsyncLocal<Exchange?> Flow = new();

    private readonly Lock _gate = new();
    private readonly List<FrameSent> _sent = [];
    private readonly List<FrameSent> _answers = [];

    private Exchange()
    {
    }

    /// <summary>Gets the one of whoever is sending now.</summary>
    public static Exchange? Current => Flow.Value;

    /// <summary>Gets how many messages went out.</summary>
    public int Sent
    {
        get
        {
            lock (_gate)
            {
                return _sent.Count;
            }
        }
    }

    /// <summary>Gets a value indicating whether every message that asked for an answer has one.</summary>
    public bool IsAnswered
    {
        get
        {
            lock (_gate)
            {
                return _sent.TrueForAll(sent => !sent.ReplyExpected || _answers.Exists(answer => answer.Answers == sent.Sequence));
            }
        }
    }

    /// <summary>Gets the last answer.</summary>
    public FrameSent? Reply
    {
        get
        {
            lock (_gate)
            {
                return _answers.LastOrDefault();
            }
        }
    }

    /// <summary>Begins one, for what the caller awaits from here on.</summary>
    public static Exchange Begin() => Flow.Value = new Exchange();

    public void AddSent(FrameSent frame)
    {
        lock (_gate)
        {
            _sent.Add(frame);
        }
    }

    public void AddAnswer(FrameSent frame)
    {
        lock (_gate)
        {
            _answers.Add(frame);
        }
    }

    /// <inheritdoc/>
    public void Dispose() => Flow.Value = null;
}
