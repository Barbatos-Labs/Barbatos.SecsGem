// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.ControlJobs.Internal;
using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.ControlJobs;

/// <summary>The host side of <c>S16F27</c>: it commands a control job and hears why not.</summary>
/// <remarks>
/// It has no primary to answer. Creating, reading and deleting a job is stream 14's, through
/// <c>ObjectServices</c>.
/// </remarks>
public sealed class ControlJobHost
{
    private readonly HsmsConnection _connection;

    /// <summary>Initialises the host side over a connection.</summary>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public ControlJobHost(HsmsConnection connection)
        => _connection = connection ?? throw new ArgumentNullException(nameof(connection));

    /// <summary>Commands a control job - S16F27.</summary>
    /// <param name="controlJobId">Which job - <c>CTLJOBID</c>.</param>
    /// <param name="command">What to do - <c>CTLJOBCMD</c>.</param>
    /// <param name="parameter">A parameter of the machine's own. This library's equipment refuses one that nobody there takes.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was obeyed, and what was wrong when it was not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, so whether the command was obeyed is unknown.</exception>
    /// <remarks>
    /// The message is printed with exactly one parameter and says nothing about a command that has none.
    /// One is sent as a name and a value that are both empty; an empty list from the other end is read
    /// the same way.
    /// </remarks>
    public async ValueTask<ControlJobResult> CommandAsync(
        string controlJobId,
        ControlJobCommand command,
        ControlJobCommandParameter? parameter = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        using var primary = new SecsMessage(16, 27, replyExpected: true)
        {
            Name = "ControlJobCommandRequest",
            Item = ControlJobCodec.CommandBody(controlJobId, command, parameter),
        };

        using var reply = await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);

        return ControlJobCodec.ReadAcknowledge(reply.Item);
    }

    /// <summary>Cancels, stops or aborts a control job, and says what becomes of its process jobs - S16F27.</summary>
    /// <param name="controlJobId">Which job - <c>CTLJOBID</c>.</param>
    /// <param name="command">
    /// <see cref="ControlJobCommand.Cancel"/>, <see cref="ControlJobCommand.Stop"/> or
    /// <see cref="ControlJobCommand.Abort"/>: no other command has an action.
    /// </param>
    /// <param name="action">What becomes of its process jobs.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was obeyed, and what was wrong when it was not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, so whether the command was obeyed is unknown.</exception>
    /// <remarks>One of the two manuals this comes from has the parameter as required with these three.</remarks>
    public async ValueTask<ControlJobResult> CommandAsync(
        string controlJobId,
        ControlJobCommand command,
        ControlJobAction action,
        CancellationToken cancellationToken = default)
    {
        using var value = SecsItem.U1((byte)action);

        return await CommandAsync(
            controlJobId,
            command,
            new ControlJobCommandParameter(ControlJobCommandParameter.ActionName, value),
            cancellationToken).ConfigureAwait(false);
    }
}
