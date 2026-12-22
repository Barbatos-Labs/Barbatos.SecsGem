// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>What kind of thing a job's material is counted in - <c>MF</c>.</summary>
/// <remarks>
/// The fourteen codes the item defines. 15 to 63 are reserved, and a job that arrives with one is
/// refused: nobody can say what it is asking for. The item may also be the name of a unit in text, which
/// is refused too.
/// </remarks>
public enum ProcessJobMaterialFormat : byte
{
    /// <summary>Wafers.</summary>
    Wafers = 1,

    /// <summary>Cassettes.</summary>
    Cassettes = 2,

    /// <summary>Die, or chips.</summary>
    Die = 3,

    /// <summary>Boats.</summary>
    Boats = 4,

    /// <summary>Ingots.</summary>
    Ingots = 5,

    /// <summary>Leadframes.</summary>
    Leadframes = 6,

    /// <summary>Lots.</summary>
    Lots = 7,

    /// <summary>Magazines.</summary>
    Magazines = 8,

    /// <summary>Packages.</summary>
    Packages = 9,

    /// <summary>Plates.</summary>
    Plates = 10,

    /// <summary>Tubes.</summary>
    Tubes = 11,

    /// <summary>Waterframes.</summary>
    Waterframes = 12,

    /// <summary>Carriers, each with the slots the job is for.</summary>
    Carriers = 13,

    /// <summary>Substrates, by name.</summary>
    Substrates = 14,
}

/// <summary>A carrier a job is for, and which of its slots.</summary>
public sealed class ProcessJobCarrier
{
    /// <summary>Names a carrier and its slots.</summary>
    /// <param name="carrierId"><c>CARRIERID</c>.</param>
    /// <param name="slots"><c>SLOTID</c>, counting from one. None is the whole carrier.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ProcessJobCarrier(string carrierId, IReadOnlyList<byte>? slots = null)
    {
        ArgumentNullException.ThrowIfNull(carrierId);

        CarrierId = carrierId;
        Slots = slots is null ? [] : [.. slots];
    }

    /// <summary>Gets which carrier - <c>CARRIERID</c>.</summary>
    public string CarrierId { get; }

    /// <summary>Gets which of its slots - <c>SLOTID</c>. Empty for the whole carrier.</summary>
    /// <remarks>
    /// No public source says what an empty list means. This library reads it as the whole carrier,
    /// because a job for none of a carrier's slots would not name the carrier.
    /// </remarks>
    public IReadOnlyList<byte> Slots { get; }

    /// <summary>Returns the carrier and its slots.</summary>
    /// <returns>For example <c>CAR-1[1,2]</c>, or <c>CAR-1</c> for a whole one.</returns>
    public override string ToString() => Slots.Count == 0 ? CarrierId : $"{CarrierId}[{string.Join(',', Slots)}]";
}

/// <summary>The material a process job is for.</summary>
/// <remarks>
/// <para>
/// <strong>It has two shapes, and <c>MF</c> says which.</strong> A job for carriers lists each carrier
/// with its slots, and a job for anything else lists names. So exactly one of <see cref="Carriers"/> and
/// <see cref="MaterialIds"/> can have anything in it.
/// </para>
/// <para>
/// Names and not E90 substrates or E87 carriers: a machine can run process jobs over whatever material
/// model it has. <c>Barbatos.SecsGem.MaterialFlow</c> joins the two.
/// </para>
/// </remarks>
public sealed class ProcessJobMaterial
{
    private ProcessJobMaterial(
        ProcessJobMaterialFormat format,
        IReadOnlyList<ProcessJobCarrier> carriers,
        IReadOnlyList<string> materialIds)
    {
        Format = format;
        Carriers = carriers;
        MaterialIds = materialIds;
    }

    /// <summary>Gets no material: an empty list of substrates.</summary>
    /// <remarks>A job can be created before anybody knows which material it will get.</remarks>
    public static ProcessJobMaterial None { get; } = new(ProcessJobMaterialFormat.Substrates, [], []);

    /// <summary>Gets what the material is counted in - <c>MF</c>.</summary>
    public ProcessJobMaterialFormat Format { get; }

    /// <summary>Gets the carriers, when <see cref="Format"/> is <see cref="ProcessJobMaterialFormat.Carriers"/>.</summary>
    public IReadOnlyList<ProcessJobCarrier> Carriers { get; }

    /// <summary>Gets the names - <c>MID</c> - when <see cref="Format"/> is anything else.</summary>
    public IReadOnlyList<string> MaterialIds { get; }

    /// <summary>Gets a value indicating whether nothing is listed.</summary>
    public bool IsEmpty => Carriers.Count == 0 && MaterialIds.Count == 0;

    /// <summary>Material that is in carriers.</summary>
    /// <param name="carriers">Which carriers, and which slots of each.</param>
    /// <returns>The material.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="carriers"/> is <see langword="null"/>.</exception>
    public static ProcessJobMaterial InCarriers(params IReadOnlyList<ProcessJobCarrier> carriers)
    {
        ArgumentNullException.ThrowIfNull(carriers);

        return new(ProcessJobMaterialFormat.Carriers, [.. carriers], []);
    }

    /// <summary>Material that is substrates with names.</summary>
    /// <param name="materialIds">Their names - <c>MID</c>.</param>
    /// <returns>The material.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="materialIds"/> is <see langword="null"/>.</exception>
    public static ProcessJobMaterial Substrates(params IReadOnlyList<string> materialIds)
        => Named(ProcessJobMaterialFormat.Substrates, materialIds);

    /// <summary>Material of any kind that has names.</summary>
    /// <param name="format">What kind.</param>
    /// <param name="materialIds">The names - <c>MID</c>.</param>
    /// <returns>The material.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="materialIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="format"/> is not one of the item's codes, or is
    /// <see cref="ProcessJobMaterialFormat.Carriers"/>, which <see cref="InCarriers"/> is for.
    /// </exception>
    public static ProcessJobMaterial Named(ProcessJobMaterialFormat format, IReadOnlyList<string> materialIds)
    {
        ArgumentNullException.ThrowIfNull(materialIds);

        if (!Enum.IsDefined(format) || format is ProcessJobMaterialFormat.Carriers)
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, "not a kind of material that is listed by name.");
        }

        return new(format, [], [.. materialIds]);
    }

    /// <summary>Returns the kind and what is listed.</summary>
    /// <returns>For example <c>Substrates W01, W02</c>.</returns>
    public override string ToString()
        => $"{Format} {(Carriers.Count > 0 ? string.Join(", ", Carriers) : string.Join(", ", MaterialIds))}".TrimEnd();
}
