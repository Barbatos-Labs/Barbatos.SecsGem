// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem;

/// <summary>
/// The base of every error this stack raises for a SECS-level problem.
/// </summary>
/// <remarks>
/// Catch this to handle "the protocol went wrong" without also catching socket and cancellation
/// failures. The message that caused the problem, when there is one, hangs off
/// <see cref="SecsMessage"/>.
/// </remarks>
public class SecsException : Exception
{
    /// <summary>Initialises a new instance with a message.</summary>
    /// <param name="message">What went wrong.</param>
    public SecsException(string message)
        : base(message)
    {
    }

    /// <summary>Initialises a new instance with a message and an inner exception.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The underlying failure.</param>
    public SecsException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initialises a new instance tied to the message that caused the problem.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="secsMessage">The SECS message the failure concerns.</param>
    public SecsException(string message, SecsMessage? secsMessage)
        : base(message)
        => SecsMessage = secsMessage;

    /// <summary>Gets the SECS message this failure concerns, when one is known.</summary>
    public SecsMessage? SecsMessage { get; }
}

/// <summary>
/// Thrown when a byte stream does not decode to a valid SECS-II item tree.
/// </summary>
/// <remarks>
/// <para>
/// The HSMS layer answers this with <c>S9F7 (Illegal Data)</c> when <see cref="Header"/> says
/// which message was at fault - and <see cref="Header"/> is also what tells it whether the link
/// is still usable. A failure with a header came from a frame that was read in full and then found
/// to be malformed, so the next frame starts where it should. A failure without one means the
/// framing itself was wrong, and the only safe move is to drop the link.
/// </para>
/// </remarks>
public sealed class SecsDecodeException : SecsException
{
    /// <summary>Initialises a new instance with a message.</summary>
    /// <param name="message">What was wrong with the data.</param>
    public SecsDecodeException(string message)
        : base(message)
    {
    }

    /// <summary>Initialises a new instance with a message and the byte offset it was found at.</summary>
    /// <param name="message">What was wrong with the data.</param>
    /// <param name="offset">The offset within the message body where decoding failed.</param>
    public SecsDecodeException(string message, long offset)
        : base($"{message} (at byte offset {offset})")
        => Offset = offset;

    /// <summary>Initialises a new instance for a message whose header is known.</summary>
    /// <param name="message">What was wrong with the data.</param>
    /// <param name="header">The header of the frame that failed to decode.</param>
    /// <remarks>
    /// Used by the HSMS decoder, which knows the header by the time it reaches the body. It is
    /// what makes a compliant S9F7 possible: that message has to carry MHEAD, and MHEAD is
    /// exactly these ten bytes.
    /// </remarks>
    public SecsDecodeException(string message, MessageHeader header)
        : base(message)
        => Header = header;

    /// <summary>Gets the offset within the message body where decoding failed, or <c>-1</c> when unknown.</summary>
    public long Offset { get; } = -1;

    /// <summary>Gets the header of the frame that failed, when the failure happened inside a framed message.</summary>
    /// <remarks>
    /// <see langword="null"/> when a bare item tree was being decoded, or when the framing broke
    /// before a header could be read. See the type's remarks for why that distinction matters.
    /// </remarks>
    public MessageHeader? Header { get; }
}

/// <summary>
/// Thrown when the far end said that no answer to a message is coming.
/// </summary>
/// <remarks>
/// <para>
/// There are two ways to say it. Function 0 of the message's own stream aborts the transaction, which
/// is what GEM equipment that is off-line does with nearly everything, and what it refuses now it may
/// take later. A stream 9 report says the message was not understood, and sending it again will not
/// help. <see cref="Refusal"/> says which.
/// </para>
/// <para>
/// Neither is an answer. A caller that asks for something and catches this has not been told that the
/// thing does not exist.
/// </para>
/// </remarks>
public sealed class SecsRefusedException : SecsException
{
    /// <summary>Initialises a new instance.</summary>
    /// <param name="refusal">How the far end refused.</param>
    /// <param name="secsMessage">The message it refused, when there is one to name.</param>
    public SecsRefusedException(SecsRefusal refusal, SecsMessage? secsMessage = null)
        : base(Describe(refusal, secsMessage), secsMessage)
        => Refusal = refusal;

    /// <summary>Gets how the far end refused.</summary>
    public SecsRefusal Refusal { get; }

    private static string Describe(SecsRefusal refusal, SecsMessage? message)
    {
        var name = message is null ? "The message" : $"S{message.S}F{message.F}";

        return refusal is SecsRefusal.Aborted
            ? $"{name} was aborted: the far end replied with function 0."
            : $"{name} was refused: the far end reported S9F{(byte)refusal} ({refusal}).";
    }
}

/// <summary>
/// How the far end refused a message - the function it said so with, 0 of any stream or one of stream 9.
/// </summary>
public enum SecsRefusal : byte
{
    /// <summary>SxF0. The transaction was aborted, and nothing was said about the message itself.</summary>
    Aborted = 0,

    /// <summary>S9F1. The message was for a device that the far end is not.</summary>
    UnrecognizedDeviceId = 1,

    /// <summary>S9F3. The far end has nothing in this stream.</summary>
    UnrecognizedStream = 3,

    /// <summary>S9F5. The far end has the stream and not the function.</summary>
    UnrecognizedFunction = 5,

    /// <summary>S9F7. The far end could not read the body.</summary>
    IllegalData = 7,

    /// <summary>S9F11. The message was longer than the far end takes.</summary>
    DataTooLong = 11,
}

/// <summary>
/// Thrown when one of the HSMS protocol timers expires.
/// </summary>
/// <remarks>
/// <see cref="Timer"/> names which one, so a caller can tell a transaction timeout (T3, worth
/// retrying) from an inter-character timeout (T8, which has already dropped the connection).
/// </remarks>
public sealed class SecsTimeoutException : SecsException
{
    /// <summary>Initialises a new instance.</summary>
    /// <param name="timer">The timer that expired.</param>
    /// <param name="interval">The configured interval.</param>
    /// <param name="secsMessage">The message in flight, when there is one.</param>
    public SecsTimeoutException(SecsTimer timer, TimeSpan interval, SecsMessage? secsMessage = null)
        : base($"{timer} timeout after {interval.TotalSeconds:0.###} s.", secsMessage)
    {
        Timer = timer;
        Interval = interval;
    }

    /// <summary>Gets the timer that expired.</summary>
    public SecsTimer Timer { get; }

    /// <summary>Gets the interval that was exceeded.</summary>
    public TimeSpan Interval { get; }
}

/// <summary>
/// The HSMS protocol timers, as named by SEMI E37.
/// </summary>
public enum SecsTimer
{
    /// <summary>Reply timeout: a primary message was sent and no secondary arrived.</summary>
    T3,

    /// <summary>Connect separation timeout: the minimum wait between two connection attempts.</summary>
    T5,

    /// <summary>Control transaction timeout: a control request got no control response.</summary>
    T6,

    /// <summary>Not-selected timeout: the link reached CONNECTED but never reached SELECTED.</summary>
    T7,

    /// <summary>Network inter-character timeout: a message began arriving and then stalled mid-way.</summary>
    T8,
}
