// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>S7F22's body: what the machine takes in a formatted process program.</summary>
/// <remarks>
/// Everything is read or nothing is. A command left out of the answer is one the host would go on
/// to say the machine does not have.
/// </remarks>
internal static class GemProcessCapabilitiesCodec
{
    private const int NumericFields = 9;
    private const int TextFields = 5;
    private const int BooleanFields = 4;

    /// <summary>Writes the body.</summary>
    internal static SecsItem Write(GemProcessCapabilities capabilities)
        => SecsItem.L(
            SecsItem.A(capabilities.ModelName).Named("MDLN"),
            SecsItem.A(capabilities.SoftwareRevision).Named("SOFTREV"),
            SecsItem.U4(capabilities.MaximumCommands).Named("CMDMAX"),
            SecsItem.U4(capabilities.MaximumBytes).Named("BYTMAX"),
            SecsItem.L([.. capabilities.Commands.Select(WriteCommand)]));

    /// <summary>Reads the body.</summary>
    /// <returns>The description, or <see langword="null"/> when any part of it cannot be read.</returns>
    internal static GemProcessCapabilities? Read(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 5 }
            || !GemItems.TryReadText(body[0], out var model)
            || !GemItems.TryReadText(body[1], out var revision)
            || !GemItems.TryReadU4(body[2], out var commands)
            || !GemItems.TryReadU4(body[3], out var bytes)
            || !body[4].IsList)
        {
            return null;
        }

        var read = new GemProcessCommandSpecification[body[4].Count];

        for (var i = 0; i < read.Length; i++)
        {
            if (ReadCommand(body[4][i]) is not { } command)
            {
                return null;
            }

            read[i] = command;
        }

        return GemProcessCapabilities.Received(model, revision, commands, bytes, read);
    }

    private static SecsItem WriteCommand(GemProcessCommandSpecification command)
        => SecsItem.L(
            SecsItem.U2(command.Code).Named("CCODE"),
            SecsItem.A(command.Name).Named("CNAME"),
            SecsItem.Boolean(command.IsRequired).Named("RQCMD"),
            SecsItem.I1(command.BlockDefinition).Named("BLKDEF"),
            Codes(command.Before).Named("BCDS"),
            Codes(command.ImmediatelyBefore).Named("IBCDS"),
            Codes(command.NotBefore).Named("NBCDS"),
            Codes(command.After).Named("ACDS"),
            Codes(command.ImmediatelyAfter).Named("IACDS"),
            Codes(command.NotAfter).Named("NACDS"),
            SecsItem.L([.. command.Parameters.Select(WriteParameter)]));

    private static SecsItem Codes(IReadOnlyList<ushort> codes) => SecsItem.U2([.. codes]);

    private static SecsItem WriteParameter(GemProcessParameterSpecification parameter)
    {
        List<SecsItem> fields =
        [
            SecsItem.A(parameter.Name).Named("PNAME"),
            SecsItem.Boolean(parameter.IsRequired).Named("RQPAR"),
            (parameter.Default?.ToItem() ?? Nothing(parameter.Kind)).Named("PDFLT"),
            SecsItem.U4(parameter.MaximumCount).Named("PMAX"),
        ];

        if (parameter.Kind == GemProcessParameterKind.Numeric)
        {
            fields.Add(Number(parameter.LowerLimit).Named("LLIM"));
            fields.Add(Number(parameter.UpperLimit).Named("ULIM"));
            fields.Add(SecsItem.A(parameter.Units).Named("UNITS"));
            fields.Add(SecsItem.I1(parameter.ResolutionCode).Named("RESC"));
            fields.Add(Number(parameter.Resolution).Named("RESV"));
        }
        else if (parameter.Kind == GemProcessParameterKind.Text)
        {
            fields.Add(SecsItem.L([.. parameter.Templates.Select(static one => SecsItem.A(one).Named("STEMP"))]));
        }

        return SecsItem.L(fields);
    }

    private static SecsItem Nothing(GemProcessParameterKind kind) => SecsItem.Empty(kind switch
    {
        GemProcessParameterKind.Text => SecsFormat.ASCII,
        GemProcessParameterKind.Boolean => SecsFormat.Boolean,
        _ => SecsFormat.U4,
    });

    private static SecsItem Number(GemProcessParameter? value)
        => value?.ToItem() ?? Nothing(GemProcessParameterKind.Numeric);

    private static GemProcessCommandSpecification? ReadCommand(SecsItem item)
    {
        if (item is not { IsList: true, Count: 11 }
            || ReadCodes(item[0]) is not [var code]
            || !GemItems.TryReadText(item[1], out var name)
            || !TryReadFlag(item[2], out var required)
            || !TryReadSmall(item[3], out var block)
            || ReadCodes(item[4]) is not { } before
            || ReadCodes(item[5]) is not { } immediatelyBefore
            || ReadCodes(item[6]) is not { } notBefore
            || ReadCodes(item[7]) is not { } after
            || ReadCodes(item[8]) is not { } immediatelyAfter
            || ReadCodes(item[9]) is not { } notAfter
            || !item[10].IsList)
        {
            return null;
        }

        List<GemProcessParameterSpecification> parameters = [];

        foreach (var entry in item[10].Items)
        {
            if (ReadParameter(entry) is not { } parameter)
            {
                return null;
            }

            parameters.Add(parameter);
        }

        return new GemProcessCommandSpecification(code, name, parameters)
        {
            IsRequired = required,
            BlockDefinition = block,
            Before = before,
            ImmediatelyBefore = immediatelyBefore,
            NotBefore = notBefore,
            After = after,
            ImmediatelyAfter = immediatelyAfter,
            NotAfter = notAfter,
        };
    }

    private static GemProcessParameterSpecification? ReadParameter(SecsItem item)
    {
        if (item is not { IsList: true, Count: NumericFields or TextFields or BooleanFields }
            || !GemItems.TryReadText(item[0], out var name)
            || !TryReadFlag(item[1], out var required)
            || !TryReadValue(item[2], out var fallback)
            || !GemItems.TryReadU4(item[3], out var maximum))
        {
            return null;
        }

        if (item.Count == BooleanFields)
        {
            return new GemProcessParameterSpecification(name, GemProcessParameterKind.Boolean)
            {
                IsRequired = required,
                Default = fallback,
                MaximumCount = maximum,
            };
        }

        if (item.Count == TextFields)
        {
            if (!item[4].IsList)
            {
                return null;
            }

            List<string> templates = [];

            foreach (var entry in item[4].Items)
            {
                // Not trimmed: a template of three characters and a space matches less than one of
                // three.
                if (!entry.Format.IsText())
                {
                    return null;
                }

                templates.Add(entry.Count == 0 ? string.Empty : entry.GetString());
            }

            return new GemProcessParameterSpecification(name, GemProcessParameterKind.Text)
            {
                IsRequired = required,
                Default = fallback,
                MaximumCount = maximum,
                Templates = templates,
            };
        }

        return TryReadLimit(item[4], out var lower)
            && TryReadLimit(item[5], out var upper)
            && GemItems.TryReadText(item[6], out var units)
            && TryReadSmall(item[7], out var resolutionCode)
            && TryReadLimit(item[8], out var resolution)
                ? new GemProcessParameterSpecification(name, GemProcessParameterKind.Numeric)
                {
                    IsRequired = required,
                    Default = fallback,
                    MaximumCount = maximum,
                    LowerLimit = lower,
                    UpperLimit = upper,
                    Units = units,
                    ResolutionCode = resolutionCode,
                    Resolution = resolution,
                }
                : null;
    }

    /// <summary>Reads a value that may be absent, which is an item of no values.</summary>
    private static bool TryReadValue(SecsItem item, out GemProcessParameter? value)
    {
        value = null;

        return item.Count == 0 || GemProcessParameter.TryFrom(item, out value);
    }

    private static bool TryReadLimit(SecsItem item, out GemProcessParameter? value)
        => TryReadValue(item, out value) && (value is null || value.Number is not null);

    private static bool TryReadFlag(SecsItem item, out bool value)
    {
        value = false;

        if (item.Format != SecsFormat.Boolean || item.Count != 1)
        {
            return false;
        }

        value = item.FirstValueOrDefault<bool>();
        return true;
    }

    private static bool TryReadSmall(SecsItem item, out sbyte value)
    {
        value = 0;

        if (item.Count != 1)
        {
            return false;
        }

        if (item.Format == SecsFormat.I1)
        {
            value = item.FirstValueOrDefault<sbyte>();
            return true;
        }

        if (item.Format != SecsFormat.U1 || item.FirstValueOrDefault<byte>() is var read && read > sbyte.MaxValue)
        {
            return false;
        }

        value = (sbyte)item.FirstValueOrDefault<byte>();
        return true;
    }

    /// <summary>Reads an item of command codes, each as itself.</summary>
    private static ushort[]? ReadCodes(SecsItem item)
    {
        if (item.Count == 0)
        {
            return [];
        }

        var ids = GemItems.ReadIds(item);
        var codes = new ushort[ids.Count];

        for (var i = 0; i < codes.Length; i++)
        {
            if (ids[i] is not { } id || id > ushort.MaxValue)
            {
                return null;
            }

            codes[i] = (ushort)id;
        }

        return codes;
    }
}
