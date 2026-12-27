// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>What an operator did last, which the data variables of its events are read from.</summary>
/// <remarks>
/// Two changes at once are two reports, and each has to say what it is about. A report is built on one
/// thread from beginning to end, so its own change is kept there while that lasts. A lock would do it as
/// well, and would be held while the application's other variables are read.
/// </remarks>
internal sealed class GemOperatorChanges
{
    [ThreadStatic]
    private static (GemOperatorChanges Owner, object Change)? _reported;

    private ProgramChange? _program;
    private ConstantChange? _constant;

    /// <summary>Records a change of a process program, and builds the report of it.</summary>
    internal SecsMessage? Report(string id, GemProcessProgramChange change, Func<SecsMessage?> build)
    {
        var program = new ProgramChange(id, change);
        Volatile.Write(ref _program, program);

        return Report(program, build);
    }

    /// <summary>Records a change of a constant, and builds the report of it.</summary>
    internal SecsMessage? Report(uint constantId, Func<SecsMessage?> build)
    {
        var constant = new ConstantChange(constantId);
        Volatile.Write(ref _constant, constant);

        return Report(constant, build);
    }

    // Of nothing for as long as there has been none. Nought is an ECID, and a status of nought is in
    // the range a machine may document.
    internal SecsItem ConstantId() => Latest(ref _constant) is { } last ? SecsItem.U4(last.Id) : SecsItem.U4();

    internal SecsItem ProgramName() => SecsItem.A(Latest(ref _program)?.Id ?? string.Empty);

    internal SecsItem ProgramStatus() => Latest(ref _program) is { } last ? SecsItem.U1((byte)last.Change) : SecsItem.U1();

    private SecsMessage? Report(object change, Func<SecsMessage?> build)
    {
        _reported = (this, change);

        try
        {
            return build();
        }
        finally
        {
            _reported = null;
        }
    }

    private T? Latest<T>(ref T? last)
        where T : class
        => _reported is { } reported && ReferenceEquals(reported.Owner, this) && reported.Change is T own
            ? own
            : Volatile.Read(ref last);

    private sealed record ProgramChange(string Id, GemProcessProgramChange Change);

    private sealed record ConstantChange(uint Id);
}
