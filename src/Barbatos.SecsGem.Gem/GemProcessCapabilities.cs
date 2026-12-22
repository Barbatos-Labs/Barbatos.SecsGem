// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>Which of the three kinds of value a process command's parameter takes.</summary>
/// <remarks>S7F22 describes each kind with a list of its own length, so the length says which it is.</remarks>
public enum GemProcessParameterKind
{
    /// <summary>A number, with limits.</summary>
    Numeric,

    /// <summary>Text, with the strings it must begin with.</summary>
    Text,

    /// <summary>A boolean.</summary>
    Boolean,
}

/// <summary>What one parameter of a process command may be - an entry of S7F22's innermost list.</summary>
/// <remarks>
/// The limits, units and resolution belong to a <see cref="GemProcessParameterKind.Numeric"/>
/// parameter and the templates to a <see cref="GemProcessParameterKind.Text"/> one. A property the
/// kind has no field for is not sent.
/// </remarks>
public sealed class GemProcessParameterSpecification
{
    /// <summary>Initialises a specification.</summary>
    /// <param name="name">PNAME.</param>
    /// <param name="kind">What the parameter holds.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not one of the three.</exception>
    public GemProcessParameterSpecification(string name, GemProcessParameterKind kind)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not one of the three kinds S7F22 describes.");
        }

        Name = name;
        Kind = kind;
    }

    /// <summary>Gets the parameter's name, PNAME.</summary>
    public string Name { get; }

    /// <summary>Gets what the parameter holds.</summary>
    public GemProcessParameterKind Kind { get; }

    /// <summary>Gets whether a command has to give this parameter, RQPAR.</summary>
    public bool IsRequired { get; init; }

    /// <summary>Gets the value the machine uses when a command leaves the parameter out, PDFLT.</summary>
    /// <remarks>
    /// <see langword="null"/> for none, which is sent as an item of no values. An empty text reads
    /// back as none.
    /// </remarks>
    public GemProcessParameter? Default { get; init; }

    /// <summary>Gets how many characters or values the parameter may have, PMAX. Nought sets no limit.</summary>
    public uint MaximumCount { get; init; }

    /// <summary>Gets the lowest number allowed, LLIM, or <see langword="null"/> for no limit.</summary>
    public GemProcessParameter? LowerLimit { get; init; }

    /// <summary>Gets the highest number allowed, ULIM, or <see langword="null"/> for no limit.</summary>
    public GemProcessParameter? UpperLimit { get; init; }

    /// <summary>Gets the units, UNITS.</summary>
    public string Units { get; init; } = string.Empty;

    /// <summary>Gets the resolution code, RESC, which says what <see cref="Resolution"/> means.</summary>
    /// <remarks>The sources print its format and not its values, so it is passed on as a number.</remarks>
    public sbyte ResolutionCode { get; init; }

    /// <summary>Gets the resolution, RESV, or <see langword="null"/> when the machine gives none.</summary>
    public GemProcessParameter? Resolution { get; init; }

    /// <summary>Gets the strings the text may begin with, STEMP. None allows any text.</summary>
    /// <remarks>
    /// Text matches a template when it is at least as long and each character of the template is
    /// the same in it.
    /// </remarks>
    public IReadOnlyList<string> Templates { get; init; } = [];

    /// <summary>Returns the name and the kind.</summary>
    /// <returns>For example <c>SETPOINT (Numeric)</c>.</returns>
    public override string ToString() => $"{Name} ({Kind})";
}

/// <summary>One command a formatted process program may use - an entry of S7F22's list.</summary>
/// <remarks>
/// The six lists of command codes say where the command may stand among the others. Which of them a
/// machine fills in, and how strictly it reads them, is the machine's: the sources give each a name
/// and nothing more.
/// </remarks>
public sealed class GemProcessCommandSpecification
{
    /// <summary>Initialises a specification.</summary>
    /// <param name="code">CCODE.</param>
    /// <param name="name">CNAME, 16 characters at most.</param>
    /// <param name="parameters">The parameters it takes, in the order a command gives them.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public GemProcessCommandSpecification(
        ushort code,
        string name,
        IReadOnlyList<GemProcessParameterSpecification> parameters)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(parameters);

        Code = code;
        Name = name;
        Parameters = [.. parameters];
    }

    /// <summary>Gets the command code, CCODE.</summary>
    public ushort Code { get; }

    /// <summary>Gets the command's name, CNAME.</summary>
    public string Name { get; }

    /// <summary>Gets the parameters it takes, in order.</summary>
    public IReadOnlyList<GemProcessParameterSpecification> Parameters { get; }

    /// <summary>Gets whether every program has to use this command, RQCMD.</summary>
    public bool IsRequired { get; init; }

    /// <summary>Gets the block definition, BLKDEF.</summary>
    /// <remarks>The sources print its format and not its values, so it is passed on as a number.</remarks>
    public sbyte BlockDefinition { get; init; }

    /// <summary>Gets the before command codes, BCDS.</summary>
    public IReadOnlyList<ushort> Before { get; init; } = [];

    /// <summary>Gets the immediately before command codes, IBCDS.</summary>
    public IReadOnlyList<ushort> ImmediatelyBefore { get; init; } = [];

    /// <summary>Gets the not before command codes, NBCDS.</summary>
    public IReadOnlyList<ushort> NotBefore { get; init; } = [];

    /// <summary>Gets the after command codes, ACDS.</summary>
    public IReadOnlyList<ushort> After { get; init; } = [];

    /// <summary>Gets the immediately after command codes, IACDS.</summary>
    public IReadOnlyList<ushort> ImmediatelyAfter { get; init; } = [];

    /// <summary>Gets the not after command codes, NACDS.</summary>
    public IReadOnlyList<ushort> NotAfter { get; init; } = [];

    /// <summary>Returns the code, the name and how many parameters it takes.</summary>
    /// <returns>For example <c>CCODE 12 SETPOINT (1 parameters)</c>.</returns>
    public override string ToString() => $"CCODE {Code} {Name} ({Parameters.Count} parameters)";
}

/// <summary>What a machine can be told to do in a formatted process program - S7F22's body.</summary>
/// <remarks>
/// <para>
/// A host reads it to build a program the machine will take, or to check one before sending it.
/// <see cref="GemCapabilityVerifier"/> makes the same check on the machine.
/// </para>
/// <para>
/// The sources for S7F22 agree on everything but the inside of a parameter entry, so that part is
/// one source's.
/// </para>
/// </remarks>
public sealed class GemProcessCapabilities
{
    /// <summary>Initialises the description.</summary>
    /// <param name="modelName">MDLN, the model a program has to be written for.</param>
    /// <param name="softwareRevision">SOFTREV, the revision a program has to be written for.</param>
    /// <param name="commands">The commands, in any order. Each code once.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Two commands have one code.</exception>
    public GemProcessCapabilities(
        string modelName,
        string softwareRevision,
        IReadOnlyList<GemProcessCommandSpecification> commands)
        : this(modelName, softwareRevision, [.. commands ?? throw new ArgumentNullException(nameof(commands))], check: true)
    {
    }

    private GemProcessCapabilities(
        string modelName,
        string softwareRevision,
        GemProcessCommandSpecification[] commands,
        bool check)
    {
        ArgumentNullException.ThrowIfNull(modelName);
        ArgumentNullException.ThrowIfNull(softwareRevision);

        if (check && commands.GroupBy(static one => one.Code).FirstOrDefault(static group => group.Count() > 1) is { } twice)
        {
            throw new ArgumentException($"CCODE {twice.Key} is described twice.", nameof(commands));
        }

        ModelName = modelName;
        SoftwareRevision = softwareRevision;
        Commands = commands;
    }

    /// <summary>Gets the model, MDLN.</summary>
    public string ModelName { get; }

    /// <summary>Gets the software revision, SOFTREV.</summary>
    public string SoftwareRevision { get; }

    /// <summary>Gets how many commands a program may have, CMDMAX. Nought sets no limit.</summary>
    public uint MaximumCommands { get; init; }

    /// <summary>Gets how many bytes a program may take, BYTMAX. Nought sets no limit.</summary>
    public uint MaximumBytes { get; init; }

    /// <summary>Gets the commands.</summary>
    public IReadOnlyList<GemProcessCommandSpecification> Commands { get; }

    /// <summary>Finds a command by its code.</summary>
    /// <param name="code">CCODE.</param>
    /// <returns>The command, or <see langword="null"/> when the machine has none with that code.</returns>
    public GemProcessCommandSpecification? Find(ushort code)
        => Commands.FirstOrDefault(one => one.Code == code);

    /// <summary>Returns the model, the revision and how many commands there are.</summary>
    /// <returns>For example <c>BRBTOS-1 0.1.0, 4 commands</c>.</returns>
    public override string ToString() => $"{ModelName} {SoftwareRevision}, {Commands.Count} commands";

    /// <summary>Makes one out of what a machine sent, which may describe a code twice.</summary>
    internal static GemProcessCapabilities Received(
        string modelName,
        string softwareRevision,
        uint maximumCommands,
        uint maximumBytes,
        GemProcessCommandSpecification[] commands)
        => new(modelName, softwareRevision, commands, check: false)
        {
            MaximumCommands = maximumCommands,
            MaximumBytes = maximumBytes,
        };
}
