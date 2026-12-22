// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Gem;

/// <summary><c>VLAACK</c> - what the equipment said to a whole S2F45.</summary>
public enum GemLimitDefinitionAcknowledgement : byte
{
    /// <summary>The definition will be performed.</summary>
    Accepted = 0,

    /// <summary>Something in it is wrong, and none of it was applied. The errors say what.</summary>
    DefinitionError = 1,

    /// <summary>Understood, and not now.</summary>
    CannotPerformNow = 2,

    /// <summary>A code the table reserves, which is not an acceptance.</summary>
    Other = 3,
}

/// <summary><c>LVACK</c> - what is wrong with one variable of an S2F45.</summary>
public enum GemLimitVariableAcknowledgement : byte
{
    /// <summary>Nothing. A machine lists only what is in error, so this is rarely on the wire.</summary>
    Accepted = 0,

    /// <summary>There is no such variable.</summary>
    NoSuchVariable = 1,

    /// <summary>The variable is there and cannot be watched.</summary>
    /// <remarks>
    /// This equipment says it for a data value, and for a status variable with no
    /// <see cref="GemVariable.LimitEventId"/>: a limit nobody can be told about is not a limit.
    /// </remarks>
    NoLimitsCapability = 2,

    /// <summary>The message named the variable more than once.</summary>
    RepeatedVariable = 3,

    /// <summary>One of its limits is wrong, and <see cref="GemVariableLimitAcknowledgement"/> says how.</summary>
    LimitValueError = 4,

    /// <summary>A code the table reserves, or no code this end could read.</summary>
    Other = 5,
}

/// <summary><c>LIMITACK</c> - what is wrong with one limit of an S2F45.</summary>
public enum GemVariableLimitAcknowledgement : byte
{
    /// <summary>Nothing. A machine lists only what is in error, so this is rarely on the wire.</summary>
    Accepted = 0,

    /// <summary>There is no limit with that <c>LIMITID</c>.</summary>
    /// <remarks>
    /// This equipment has all 256 of them on every variable that can be watched, so it says this
    /// only of a <c>LIMITID</c> that is not one byte.
    /// </remarks>
    NoSuchLimit = 1,

    /// <summary><c>UPPERDB</c> is above the variable's <c>LIMITMAX</c>.</summary>
    UpperAboveMaximum = 2,

    /// <summary><c>LOWERDB</c> is below the variable's <c>LIMITMIN</c>.</summary>
    LowerBelowMinimum = 3,

    /// <summary><c>UPPERDB</c> is below <c>LOWERDB</c>.</summary>
    UpperBelowLower = 4,

    /// <summary>A boundary arrived in a format that cannot be one.</summary>
    IllegalFormat = 5,

    /// <summary>A boundary arrived as text that is not a number.</summary>
    UntranslatableText = 6,

    /// <summary>The message defined the limit twice on this variable.</summary>
    DuplicateLimit = 7,

    /// <summary>A code the table reserves, or no code this end could read.</summary>
    Other = 8,
}

/// <summary>Which way a variable went through a limit - the item E30 calls <c>TransitionType</c>.</summary>
/// <remarks>
/// The two numbers are the ones a public draft of E30 prints. Neither source behind this
/// repository's catalogue carries the item, because it is a data variable and not a message field.
/// </remarks>
public enum GemLimitTransition : byte
{
    /// <summary>Up: from below the limit to above it.</summary>
    LowerToUpper = 0,

    /// <summary>Down: from above the limit to below it.</summary>
    UpperToLower = 1,
}

/// <summary>One limit on a variable: a threshold, and the deadband around it.</summary>
/// <remarks>
/// <para>
/// E30's limits monitoring exists so a host does not have to poll. The host says where the
/// thresholds are, and the equipment reports a collection event when the value goes through one -
/// which is one message per crossing rather than one per second for ever.
/// </para>
/// <para>
/// <strong>One limit is one threshold, not a window.</strong> <c>UPPERDB</c> and <c>LOWERDB</c> are
/// the upper and the lower boundary of the limit's <em>deadband</em>. A value below the limit is
/// above it once it reaches <c>UPPERDB</c>, and is below it again only once it is back down to
/// <c>LOWERDB</c>. Between the two it keeps whichever side it had, so a value sitting on the
/// threshold does not report a crossing every time it wobbles.
/// </para>
/// <para>
/// To hear when a pressure leaves a range, use two limits, one at each end of it.
/// </para>
/// </remarks>
public sealed class GemVariableLimit
{
    /// <summary>Initialises a limit.</summary>
    /// <param name="id">LIMITID.</param>
    /// <param name="lower">LOWERDB, the bottom of the deadband.</param>
    /// <param name="upper">UPPERDB, the top of the deadband.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="upper"/> is below <paramref name="lower"/>, or either is not a number.</exception>
    public GemVariableLimit(byte id, double lower, double upper)
    {
        if (double.IsNaN(lower) || double.IsNaN(upper))
        {
            throw new ArgumentOutOfRangeException(
                nameof(lower),
                "A limit needs two numbers. NaN is not a boundary a value can reach.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(upper, lower);

        Id = id;
        Lower = lower;
        Upper = upper;
    }

    /// <summary>Gets the limit identifier, unique on its variable and nowhere else.</summary>
    public byte Id { get; }

    /// <summary>Gets the bottom of the deadband: at or under it, the variable is below the limit.</summary>
    public double Lower { get; }

    /// <summary>Gets the top of the deadband: at or over it, the variable is above the limit.</summary>
    public double Upper { get; }

    /// <summary>Works out which side of this limit a value is on.</summary>
    /// <param name="value">The value.</param>
    /// <param name="wasAbove">The side it was on before, or <see langword="null"/> when nobody has looked.</param>
    /// <returns>
    /// <see langword="true"/> above, <see langword="false"/> below, and <paramref name="wasAbove"/>
    /// unchanged inside the deadband.
    /// </returns>
    /// <remarks>
    /// Reaching a boundary is enough; the value does not have to pass it. A limit whose two
    /// boundaries are one number has no deadband, and the number itself counts as above.
    /// </remarks>
    public bool? SideOf(double value, bool? wasAbove)
        => value >= Upper ? true : value <= Lower ? false : wasAbove;

    /// <summary>Returns the identifier and the deadband.</summary>
    /// <returns>For example <c>limit 1 [900, 1100]</c>.</returns>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"limit {Id} [{Lower}, {Upper}]");
}

/// <summary>What a host wants done to the limits of one variable - one entry of S2F45.</summary>
/// <remarks>
/// <strong>It changes the limits it names and leaves the others alone.</strong> An entry that names
/// none is the exception: it removes every limit the variable has.
/// </remarks>
public sealed class GemVariableLimitDefinition
{
    /// <summary>Initialises a definition.</summary>
    /// <param name="variableId">VID.</param>
    /// <param name="limits">The limits to define or move. Copied.</param>
    /// <param name="removed">
    /// The limits to remove, sent with no boundaries. Copied. When this and
    /// <paramref name="limits"/> are both empty, every limit on the variable is removed.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="limits"/>, or one of them, is <see langword="null"/>.</exception>
    public GemVariableLimitDefinition(
        uint variableId,
        IReadOnlyList<GemVariableLimit> limits,
        IReadOnlyList<byte>? removed = null)
    {
        ArgumentNullException.ThrowIfNull(limits);

        var copy = new GemVariableLimit[limits.Count];

        for (var i = 0; i < limits.Count; i++)
        {
            copy[i] = limits[i] ?? throw new ArgumentNullException(nameof(limits), $"Limit {i} is null.");
        }

        VariableId = variableId;
        Limits = copy;
        Removed = removed is null ? [] : [.. removed];
    }

    /// <summary>Gets the variable.</summary>
    public uint VariableId { get; }

    /// <summary>Gets the limits to define or move.</summary>
    public IReadOnlyList<GemVariableLimit> Limits { get; }

    /// <summary>Gets the limits to remove.</summary>
    public IReadOnlyList<byte> Removed { get; }

    /// <summary>Gets whether this removes every limit on the variable, because it names none.</summary>
    public bool RemovesAll => Limits.Count == 0 && Removed.Count == 0;

    /// <summary>Returns the variable and what is to happen to it.</summary>
    /// <returns>For example <c>variable 2: 2 defined, 1 removed</c>.</returns>
    public override string ToString() => RemovesAll
        ? $"variable {VariableId}: no limits"
        : $"variable {VariableId}: {Limits.Count} defined, {Removed.Count} removed";
}

/// <summary>One thing the equipment found wrong in an S2F45 - one entry of S2F46.</summary>
/// <remarks>
/// An entry this end could not read keeps its place: a machine that found fault with two limits is
/// not one that found fault with one.
/// </remarks>
/// <param name="VariableId">VID, or <see langword="null"/> when the entry named none this end could read.</param>
/// <param name="Acknowledgement">LVACK.</param>
/// <param name="LimitId">
/// LIMITID, or <see langword="null"/> when the fault is the variable's own or the identifier could
/// not be read.
/// </param>
/// <param name="LimitAcknowledgement">
/// LIMITACK, or <see langword="null"/> when the entry named no limit at all.
/// </param>
public readonly record struct GemVariableLimitError(
    ulong? VariableId,
    GemLimitVariableAcknowledgement Acknowledgement,
    byte? LimitId = null,
    GemVariableLimitAcknowledgement? LimitAcknowledgement = null)
{
    /// <summary>Returns the variable, the limit when there is one, and the reason.</summary>
    /// <returns>For example <c>variable 2, limit 1: UpperBelowLower</c>.</returns>
    public override string ToString()
    {
        var variable = VariableId?.ToString(CultureInfo.InvariantCulture) ?? "?";

        return LimitAcknowledgement is { } reason
            ? $"variable {variable}, limit {LimitId?.ToString(CultureInfo.InvariantCulture) ?? "?"}: {reason}"
            : $"variable {variable}: {Acknowledgement}";
    }
}

/// <summary>The answer to a definition - S2F46.</summary>
/// <remarks>
/// <strong>All or nothing.</strong> A definition with one thing wrong in it changes nothing, so a
/// host never has to work out which half of what it asked for is in force.
/// </remarks>
public sealed class GemVariableLimitReply
{
    /// <summary>Initialises an answer.</summary>
    /// <param name="acknowledgement">VLAACK.</param>
    /// <param name="errors">What was wrong. Empty when nothing was.</param>
    /// <exception cref="ArgumentNullException"><paramref name="errors"/> is <see langword="null"/>.</exception>
    public GemVariableLimitReply(
        GemLimitDefinitionAcknowledgement acknowledgement,
        IReadOnlyList<GemVariableLimitError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        Acknowledgement = acknowledgement;
        Errors = errors;
    }

    /// <summary>Gets VLAACK.</summary>
    public GemLimitDefinitionAcknowledgement Acknowledgement { get; }

    /// <summary>Gets what was wrong, one entry per fault. Only faults are listed.</summary>
    public IReadOnlyList<GemVariableLimitError> Errors { get; }

    /// <summary>Gets whether the whole definition was taken.</summary>
    public bool IsAccepted => Acknowledgement == GemLimitDefinitionAcknowledgement.Accepted;

    /// <summary>Returns the code and how many faults came with it.</summary>
    /// <returns>For example <c>DefinitionError, 2 error(s)</c>.</returns>
    public override string ToString() => $"{Acknowledgement}, {Errors.Count} error(s)";
}

/// <summary>Everything the equipment reports about one variable's limits - one entry of S2F48.</summary>
public sealed class GemVariableLimitAttributes
{
    internal GemVariableLimitAttributes(ulong variableId)
    {
        VariableId = variableId;
        Units = string.Empty;
        Limits = [];
    }

    internal GemVariableLimitAttributes(
        ulong variableId,
        string units,
        double? minimum,
        double? maximum,
        IReadOnlyList<GemVariableLimit> limits)
    {
        VariableId = variableId;
        SupportsLimits = true;
        Units = units;
        Minimum = minimum;
        Maximum = maximum;
        Limits = limits;
    }

    /// <summary>Gets the variable.</summary>
    public ulong VariableId { get; }

    /// <summary>Gets whether the variable can be watched at all.</summary>
    /// <remarks>
    /// <see langword="false"/> is the machine's answer for a variable without the capability, and
    /// for one it does not have: the row has one form for both. A variable that can be watched and
    /// has no limits is <see langword="true"/> with nothing in <see cref="Limits"/>.
    /// </remarks>
    public bool SupportsLimits { get; }

    /// <summary>Gets the units, or an empty string for a dimensionless value.</summary>
    public string Units { get; }

    /// <summary>Gets LIMITMIN, or <see langword="null"/> when the equipment documents none.</summary>
    /// <remarks>
    /// The least a boundary on this variable may be, which the machine's maker decides and which is
    /// usually the least the variable itself can be.
    /// </remarks>
    public double? Minimum { get; }

    /// <summary>Gets LIMITMAX, or <see langword="null"/> when the equipment documents none.</summary>
    public double? Maximum { get; }

    /// <summary>Gets the limits in force, in the order the equipment reported them.</summary>
    public IReadOnlyList<GemVariableLimit> Limits { get; }

    /// <summary>Returns the variable, its units and how many limits are in force.</summary>
    /// <returns>For example <c>variable 2 (mbar): 2 limit(s)</c>.</returns>
    public override string ToString() => !SupportsLimits
        ? $"variable {VariableId}: no limits capability"
        : Units.Length == 0
            ? $"variable {VariableId}: {Limits.Count} limit(s)"
            : $"variable {VariableId} ({Units}): {Limits.Count} limit(s)";
}

/// <summary>The limits a variable has just gone through - see <see cref="GemEquipment.LimitsCrossed"/>.</summary>
public sealed class GemLimitsCrossedEventArgs : EventArgs
{
    internal GemLimitsCrossedEventArgs(
        GemVariable variable,
        double value,
        GemLimitTransition transition,
        IReadOnlyList<byte> limitIds)
    {
        Variable = variable;
        Value = value;
        Transition = transition;
        LimitIds = limitIds;
    }

    /// <summary>Gets the variable. Its identifier is what E30 calls <c>LimitVariable</c>.</summary>
    public GemVariable Variable { get; }

    /// <summary>Gets the value that did it.</summary>
    public double Value { get; }

    /// <summary>Gets which way it went. One value goes one way, through however many limits.</summary>
    public GemLimitTransition Transition { get; }

    /// <summary>Gets the limits it went through, which is what E30 calls <c>EventLimit</c>.</summary>
    public IReadOnlyList<byte> LimitIds { get; }
}
