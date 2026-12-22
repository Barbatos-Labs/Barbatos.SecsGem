// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Gem;

/// <summary>One exception, as S5F9 posts it and S5F11 clears it.</summary>
/// <remarks>
/// <para>
/// An alarm has a numeric <c>ALID</c> the host can look up; an exception is named by whatever the
/// machine calls it, in text, and can offer the host a choice of ways out of it.
/// </para>
/// <para>
/// <strong>Nothing here is a code.</strong> <c>EXTYPE</c> has no table, so this layer does not turn
/// it into an enumeration: a machine's exception types are its own.
/// </para>
/// </remarks>
public sealed class GemExceptionPost
{
    /// <summary>Initialises a post.</summary>
    /// <param name="postedAt">TIMESTAMP, or <see langword="null"/> when it would not parse.</param>
    /// <param name="id">EXID.</param>
    /// <param name="type">EXTYPE.</param>
    /// <param name="message">EXMESSAGE.</param>
    /// <param name="recoveries">Each EXRECVRA, or <see langword="null"/> for none.</param>
    /// <exception cref="ArgumentNullException">A text argument is <see langword="null"/>.</exception>
    public GemExceptionPost(
        DateTime? postedAt,
        string id,
        string type,
        string message,
        IReadOnlyList<string>? recoveries = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(message);

        PostedAt = postedAt;
        Id = id;
        Type = type;
        Message = message;
        Recoveries = recoveries is null ? [] : [.. recoveries];
    }

    /// <summary>Gets TIMESTAMP in UTC, or <see langword="null"/> when the machine sent something unreadable.</summary>
    /// <remarks>
    /// Null rather than an exception, because a post with a timestamp that will not parse is still
    /// a post: the exception is the news and the instant is metadata about it.
    /// </remarks>
    public DateTime? PostedAt { get; }

    /// <summary>Gets EXID - what the machine calls this exception.</summary>
    public string Id { get; }

    /// <summary>Gets EXTYPE - how the machine classifies it. Empty for a completed recovery, which has none.</summary>
    public string Type { get; }

    /// <summary>Gets EXMESSAGE - the text for a person to read. Empty for a completed recovery, which has none.</summary>
    public string Message { get; }

    /// <summary>Gets each EXRECVRA - what the machine offers to do about it. Empty for none.</summary>
    /// <remarks>
    /// One of these is what <see cref="GemHost.RecoverExceptionAsync"/> asks for. Only a post
    /// carries them: a clear and a completed recovery have nothing left to choose.
    /// </remarks>
    public IReadOnlyList<string> Recoveries { get; }

    /// <summary>Returns the type, the identifier and the text.</summary>
    /// <returns>For example <c>ALARM E-1 pressure spiked</c>.</returns>
    public override string ToString()
        => string.Join(' ', new[] { Type, Id, Message }.Where(static part => part.Length > 0));
}

/// <summary>Which part of an exception's life a notice reports.</summary>
/// <remarks>
/// The values are the functions they travel on. There is no stage for a recovery starting: S5F13
/// is the host's, asking for one, so the host already knows.
/// </remarks>
public enum GemExceptionStage
{
    /// <summary>S5F9 - the machine has an exception.</summary>
    Posted = 9,

    /// <summary>S5F11 - the condition has gone.</summary>
    Cleared = 11,

    /// <summary>S5F15 - a recovery is over, and <see cref="GemHostExceptionEventArgs.Recovery"/> says how.</summary>
    RecoveryComplete = 15,
}

/// <summary>
/// Whether a recovery was accepted, stopped or completed, and why not - what S5F14, S5F15 and S5F18
/// carry beside the exception's name.
/// </summary>
/// <remarks>
/// <strong><c>ACKA</c> is a <c>BOOLEAN</c></strong>, where most acknowledgements are a code: TRUE
/// is accepted. The reason stands beside it as an <c>ERRCODE</c> and an <c>ERRTEXT</c>, and is
/// left out altogether when there is nothing to explain.
/// </remarks>
public sealed class GemExceptionRecoveryResult
{
    private GemExceptionRecoveryResult(bool accepted, uint? errorCode, string errorText)
    {
        Accepted = accepted;
        ErrorCode = errorCode;
        ErrorText = errorText;
    }

    /// <summary>Gets <c>ACKA</c>.</summary>
    public bool Accepted { get; }

    /// <summary>
    /// Gets <c>ERRCODE</c>. Zero is what an acceptance has; <see langword="null"/> is a refusal
    /// whose code was not there or could not be read.
    /// </summary>
    /// <remarks>
    /// A reason and never the verdict, so one that cannot be read does not cost the caller the
    /// refusal it came with.
    /// </remarks>
    public uint? ErrorCode { get; }

    /// <summary>Gets <c>ERRTEXT</c>. Empty for none.</summary>
    public string ErrorText { get; }

    /// <summary>Accepted, or completed.</summary>
    /// <returns>An accepted result, with no reason - an acceptance needs none.</returns>
    public static GemExceptionRecoveryResult Accept() => new(true, 0, string.Empty);

    /// <summary>Refused, or failed, with a reason.</summary>
    /// <param name="errorCode">
    /// ERRCODE, or <see langword="null"/> to send none - a zero-length item. The item has a table:
    /// 38 is a recovery that is not valid now, 39 one that has to wait for another, 40 no recovery
    /// to abort, 41 one that failed and 42 one that was aborted. A machine's own run from 64 to
    /// 32767, and 0 means no error.
    /// </param>
    /// <param name="errorText">ERRTEXT, for a person to read.</param>
    /// <returns>A refusal.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorText"/> is <see langword="null"/>.</exception>
    public static GemExceptionRecoveryResult Refuse(uint? errorCode = null, string errorText = "")
    {
        ArgumentNullException.ThrowIfNull(errorText);

        return new GemExceptionRecoveryResult(false, errorCode, errorText);
    }

    /// <summary>Returns whether it was accepted, and the reason when there is one.</summary>
    /// <returns>For example <c>refused: 42 recovery already finished</c>.</returns>
    public override string ToString() => Accepted
        ? "accepted"
        : $"refused: {ErrorCode?.ToString(CultureInfo.InvariantCulture) ?? "no code"} {ErrorText}".TrimEnd();

    /// <summary>Reads the <c>{ACKA,{ERRCODE,ERRTEXT}}</c> the three messages share.</summary>
    /// <returns><see langword="null"/> when there is no <c>ACKA</c> this end can read.</returns>
    internal static GemExceptionRecoveryResult? Read(SecsItem item)
    {
        if (item is not { IsList: true, Count: >= 1 })
        {
            return null;
        }

        // Tolerant of a machine that sent a B[1] or a U1 instead of a BOOLEAN: the right value in
        // the wrong width has still answered. Nothing at all has not.
        bool accepted;

        if (item[0] is { Format: SecsFormat.Boolean, Count: > 0 } flag)
        {
            accepted = flag.FirstValueOrDefault<bool>();
        }
        else if (GemItems.TryReadCode(item[0], out var code))
        {
            accepted = code != 0;
        }
        else
        {
            return null;
        }

        if (accepted)
        {
            return Accept();
        }

        var reason = item.Count > 1 && item[1].IsList ? item[1] : null;

        return Refuse(
            reason is { Count: > 0 } && GemItems.TryReadU4(reason[0], out var number) ? number : null,
            reason is { Count: > 1 } ? GemItems.ReadText(reason[1]) : string.Empty);
    }

    /// <summary>Writes the <c>{ACKA,{ERRCODE,ERRTEXT}}</c> the three messages share.</summary>
    internal SecsItem ToItem() => SecsItem.L(
        SecsItem.Boolean(Accepted).Named("ACKA"),
        Accepted
            ? SecsItem.L()
            : SecsItem.L(
                (ErrorCode is { } code ? SecsItem.U4(code) : SecsItem.U4()).Named("ERRCODE"),
                SecsItem.A(ErrorText).Named("ERRTEXT")));
}

/// <summary>An exception notice the equipment sent - S5F9, S5F11 or S5F15.</summary>
/// <remarks>
/// There is no acknowledgement to set. S5F10, S5F12 and S5F16 are header-only: they say the notice
/// arrived, and SECS-II gives a host no way to refuse one.
/// </remarks>
public sealed class GemHostExceptionEventArgs : EventArgs
{
    internal GemHostExceptionEventArgs(
        GemExceptionPost exception,
        GemExceptionStage stage,
        GemExceptionRecoveryResult? recovery)
    {
        Exception = exception;
        Stage = stage;
        Recovery = recovery;
    }

    /// <summary>Gets the exception.</summary>
    /// <remarks>
    /// A post and a clear carry its type and text; a completed recovery carries only its name, and
    /// what became of it is in <see cref="Recovery"/>.
    /// </remarks>
    public GemExceptionPost Exception { get; }

    /// <summary>Gets which part of the exception's life this notice reports.</summary>
    public GemExceptionStage Stage { get; }

    /// <summary>
    /// Gets how the recovery ended. <see langword="null"/> unless <see cref="Stage"/> is
    /// <see cref="GemExceptionStage.RecoveryComplete"/>.
    /// </summary>
    public GemExceptionRecoveryResult? Recovery { get; }
}
