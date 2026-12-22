// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.Objects;

/// <summary>An enhanced service provider that keeps its objects and their commands in memory.</summary>
/// <remarks>
/// An object nobody declared gets <see cref="EnhancedCommandAcknowledgement.NoSuchObject"/>, the code
/// GEM's S2F42 has and can never use, and a command nobody registered gets
/// <see cref="EnhancedCommandAcknowledgement.InvalidCommand"/>. The control state is not checked
/// here, because this class cannot see one: see <see cref="IEnhancedServiceProvider.CommandAsync"/>.
/// </remarks>
public sealed class EnhancedInMemoryProvider : IEnhancedServiceProvider
{
    private readonly ConcurrentDictionary<(string Object, string Command), Func<EnhancedCommandRequest, EnhancedCommandResult>> _commands = new();
    private readonly ConcurrentDictionary<string, byte> _objects = new(StringComparer.Ordinal);

    /// <summary>Gets the objects this store knows about.</summary>
    public IReadOnlyCollection<string> Objects => [.. _objects.Keys];

    /// <summary>Declares an object, so that a command addressed to it is not refused outright.</summary>
    /// <param name="objectSpecification">What it is called.</param>
    /// <exception cref="ArgumentNullException"><paramref name="objectSpecification"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Registering a command declares the object too. This method is for one that has none.
    /// </remarks>
    public void AddObject(string objectSpecification)
    {
        ArgumentNullException.ThrowIfNull(objectSpecification);

        _objects[objectSpecification] = 0;
    }

    /// <summary>Registers a command one object answers to.</summary>
    /// <param name="objectSpecification">Which object.</param>
    /// <param name="command">The <c>RCMD</c>.</param>
    /// <param name="handler">What to do, and what to answer with.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public void SetCommand(
        string objectSpecification,
        string command,
        Func<EnhancedCommandRequest, EnhancedCommandResult> handler)
    {
        ArgumentNullException.ThrowIfNull(objectSpecification);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(handler);

        AddObject(objectSpecification);
        _commands[(objectSpecification, command)] = handler;
    }

    /// <summary>Forgets everything.</summary>
    public void Clear()
    {
        _commands.Clear();
        _objects.Clear();
    }

    /// <inheritdoc/>
    public ValueTask<EnhancedCommandResult> CommandAsync(
        EnhancedCommandRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        // The object first, because "no such object" and "no such command" are different answers
        // and the catalogue gave this stream a code for the first one specially.
        if (!_objects.ContainsKey(request.ObjectSpecification))
        {
            return ValueTask.FromResult(
                EnhancedCommandResult.From(EnhancedCommandAcknowledgement.NoSuchObject));
        }

        return ValueTask.FromResult(
            _commands.TryGetValue((request.ObjectSpecification, request.Command), out var handler)
                ? handler(request)
                : EnhancedCommandResult.From(EnhancedCommandAcknowledgement.InvalidCommand));
    }
}
