// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>What does the work of one kind of node.</summary>
/// <remarks>One of <see cref="IStep"/>, <see cref="IValue"/> and <see cref="ITrigger"/>.</remarks>
public interface INodeExecutor;

/// <summary>A node that does something when its turn has come.</summary>
public interface IStep : INodeExecutor
{
    /// <summary>Does it.</summary>
    /// <returns>The port to go on at, or nothing if the way ends here.</returns>
    /// <exception cref="NodeFailedException">It cannot be done, and the run ends there.</exception>
    ValueTask<string?> RunAsync(IStepContext context, CancellationToken cancellationToken);
}

/// <summary>A node that has a value for whoever asks.</summary>
public interface IValue : INodeExecutor
{
    /// <summary>Gives the value at a port, or nothing if there is none.</summary>
    object? Read(string port, INodeContext context);
}

/// <summary>A node that begins a way of its own, each time something happens.</summary>
public interface ITrigger : INodeExecutor
{
    /// <summary>Begins to listen.</summary>
    /// <returns>What stops it.</returns>
    IDisposable Listen(ITriggerContext context);
}

/// <summary>What a node can see of the run it is in.</summary>
public interface INodeContext
{
    /// <summary>Gets the node.</summary>
    Node Node { get; }

    /// <summary>Gets the node and its scenario, as a place where something is wrong.</summary>
    IssueLocation Where { get; }

    /// <summary>Gets the project.</summary>
    SimulationProject Project { get; }

    /// <summary>Gets the clock that everything in the run goes by.</summary>
    TimeProvider Clock { get; }

    /// <summary>Gets the trace.</summary>
    ITraceSink Trace { get; }

    /// <summary>Gets what is in a field: what somebody wrote, or else the default, or nothing.</summary>
    /// <remarks>A variable in it is already what the variable holds.</remarks>
    /// <exception cref="NodeFailedException">The variable holds what the field does not take.</exception>
    ParameterValue? this[string parameter] { get; }

    /// <summary>Gets the machine the node is about.</summary>
    /// <exception cref="NodeFailedException">It does not say which.</exception>
    Endpoint Machine { get; }

    /// <summary>Gets what is at an input, or nothing.</summary>
    object? Input(string port);

    /// <summary>Gets what a variable of the scenario holds, or what the lot has under one of the <see cref="Domain.Production.Blanks"/>.</summary>
    /// <exception cref="NodeFailedException">There is no such variable.</exception>
    ParameterValue Variable(string name);

    /// <summary>Fills in what a text has in braces for the lot. What is in a field has been filled in already.</summary>
    /// <exception cref="NodeFailedException">There is no lot, and the text is about one.</exception>
    string Filled(string text);
}

/// <summary>What a node can see and do when its turn has come.</summary>
public interface IStepContext : INodeContext
{
    /// <summary>
    /// Gets the place in the trace from which on something counts as an answer to what this way did last.
    /// </summary>
    /// <remarks>
    /// A machine may report an event before the node that waits for it has its turn: the reply to a command
    /// and the event are on the link together. So a wait looks back to where the last step before it began.
    /// </remarks>
    long Since { get; }

    /// <summary>Puts a value at an output.</summary>
    void Output(string port, object value);

    /// <summary>Changes a variable of the scenario.</summary>
    /// <exception cref="NodeFailedException">There is no such variable.</exception>
    void SetVariable(string name, ParameterValue value);

    /// <summary>Gives a number from nought to one, less than one. It is chance, and the same again for the same seed.</summary>
    double Roll();

    /// <summary>Says that a unit of the lot came out bad here.</summary>
    /// <exception cref="NodeFailedException">There is no lot, or none of its units is meant.</exception>
    void Reject(string reason);

    /// <summary>Asks whether an earlier wait of this way has had something already.</summary>
    bool HasTaken(object what);

    /// <summary>Says that no other wait of this way is to have it.</summary>
    void Take(object what);

    /// <summary>Says in the trace that the node waits.</summary>
    /// <remarks>It is said when the timer of the wait has begun, so whoever reads it can move the clock.</remarks>
    /// <param name="limit">How long it may take, or nothing if that is not for this node to say.</param>
    void Waiting(TimeSpan? limit = null);
}

/// <summary>What a node that listens can see and do.</summary>
public interface ITriggerContext : INodeContext
{
    /// <summary>Begins a way.</summary>
    /// <remarks>The run does not end while it goes, and it counts as going from this call on.</remarks>
    /// <param name="after">What has to be over before its first step, or nothing.</param>
    /// <param name="outputs">What is at the ports of the node, for this way.</param>
    /// <returns>What completes when the way has ended, however that was.</returns>
    Task Begin(Task? after, params ReadOnlySpan<(string Port, object Value)> outputs);

    /// <summary>Asks whether an output is joined to a node of a kind.</summary>
    bool Feeds(string port, string nodeType);
}

/// <summary>A node could not do what it is for.</summary>
/// <param name="issue">Why, and where.</param>
/// <param name="inner">What was thrown underneath, if something was.</param>
public sealed class NodeFailedException(Issue issue, Exception? inner = null) : Exception(issue.ToString(), inner)
{
    /// <summary>Gets why, and where.</summary>
    public Issue Issue { get; } = issue;
}

/// <summary>What a run gives to those who do the work of its nodes.</summary>
/// <param name="Project">The project.</param>
/// <param name="Clock">The simulated clock.</param>
/// <param name="Trace">The trace.</param>
/// <param name="MayLeaveStudio">Whether they may reach real systems.</param>
/// <param name="Pace">What they tell when something is on its way. Nothing, if the clock is one that waits for nobody.</param>
public sealed record RunSetup(SimulationProject Project, TimeProvider Clock, ITraceSink Trace, bool MayLeaveStudio = false, IRunPace? Pace = null);

/// <summary>Makes what does the work of some kinds of node.</summary>
public interface INodeKit
{
    /// <summary>Says what keeps these nodes from running as somebody asks.</summary>
    IEnumerable<Issue> WhyNot(RunRequest request) => [];

    /// <summary>Makes it for one run.</summary>
    INodeSet Open(RunSetup setup);
}

/// <summary>What does the work of some kinds of node, for one run. Disposing it ends whatever it had going.</summary>
public interface INodeSet : IAsyncDisposable
{
    /// <summary>Gets it, by the key of the type of node.</summary>
    IReadOnlyDictionary<string, INodeExecutor> Executors { get; }

    /// <summary>Says which connection to a machine there is, counted from one, or nothing if there is none now.</summary>
    /// <remarks>
    /// A machine that is connected again has forgotten which reports the host had asked for, also if nobody saw that it
    /// was away. One that never lost its link has not, and refuses to define them twice. So a machine that was made ready
    /// on one connection is made ready again if there is another one, and only then.
    /// </remarks>
    /// <param name="machine">The machine.</param>
    int? ConnectionOf(Id<Endpoint> machine) => null;
}
