// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Mcp;

/// <summary>What the agents may do. Only a person changes it.</summary>
public enum AgentAccess
{
    /// <summary>Nothing. An agent is told so when it asks.</summary>
    Off,

    /// <summary>Read the project and the trace.</summary>
    Read,

    /// <summary>Change the project and run its scenarios as well. Every change can be taken back.</summary>
    Edit,
}

/// <summary>Something that an agent has asked for.</summary>
/// <param name="Number">Counts them.</param>
/// <param name="At">When it was.</param>
/// <param name="Agent">What the agent calls itself.</param>
/// <param name="Tool">The tool that it used.</param>
/// <param name="Detail">What of, in the words of the agent or of the project, or why not.</param>
/// <param name="IsRefused">Whether nothing came of it.</param>
/// <param name="IsTrial">Whether it only asked what would come of it.</param>
public sealed record AgentCall(long Number, DateTimeOffset At, string Agent, string Tool, string Detail, bool IsRefused, bool IsTrial = false);

/// <summary>Lets agents in, says who is there and what they did.</summary>
public interface IAgentHost
{
    /// <summary>Raised when anything here has changed, on whatever thread that was.</summary>
    event EventHandler? Changed;

    /// <summary>Gets the pipe on which it listens. Only the same user of the same computer can open it.</summary>
    string PipeName { get; }

    /// <summary>Gets a value indicating whether an agent can come in. It cannot while another Studio has the pipe.</summary>
    bool IsListening { get; }

    /// <summary>Gets or sets what the agents may do.</summary>
    AgentAccess Access { get; set; }

    /// <summary>Gets the agents that are there, by the names they gave.</summary>
    IReadOnlyList<string> Agents { get; }

    /// <summary>Gets the last things they asked for, the newest first.</summary>
    IReadOnlyList<AgentCall> Calls { get; }

    /// <summary>Begins to listen. Nothing listens before, and again it does nothing.</summary>
    void Start();
}
