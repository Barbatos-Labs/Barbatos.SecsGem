// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;
using CommunityToolkit.HighPerformance.Buffers;

namespace Barbatos.SecsGem.Recipes;

/// <summary>Reads the fields of one list, and remembers the first that could not be read.</summary>
/// <remarks>
/// A field that could not be read gives nothing worth using, so whoever reads looks at <see cref="Unread"/>
/// before it uses any of them.
/// </remarks>
internal sealed class RecipeFields
{
    private readonly SecsItem? _body;

    /// <summary>Begins on a list that has to have so many fields.</summary>
    internal RecipeFields(SecsItem? body, int count)
    {
        if (body is { IsList: true } && body.Count == count)
        {
            _body = body;
        }
        else
        {
            Unread = "The message";
        }
    }

    private RecipeFields(string? unread) => Unread = unread;

    /// <summary>Gets the name of the first field that could not be read, or null.</summary>
    internal string? Unread { get; private set; }

    /// <summary>Reads a body that is one text and no list.</summary>
    internal static RecipeFields OfText(SecsItem? body, string name, out string text)
    {
        var isText = body is not null && body.Format.IsText();
        text = isText ? body!.GetString() : string.Empty;

        return new RecipeFields(isText ? null : name);
    }

    internal string Text(int index, string name)
        => Read(index, name, static item => item.Format.IsText() ? item.GetString() : null) ?? string.Empty;

    internal bool Flag(int index, string name)
        => Read(index, name, static item => ServiceReplyItems.TryReadFlag(item, out var flag) ? (bool?)flag : null) ?? false;

    /// <summary>Reads a number that identifies something, as itself or not at all.</summary>
    internal uint Identifier(int index, string name)
        => (uint)(Read(index, name, static item => ServiceReplyItems.TryReadUnsigned(item, uint.MaxValue, out var number) ? (ulong?)number : null) ?? 0);

    /// <summary>Reads a number of bytes. An empty item is no number, and is not an error.</summary>
    internal ulong? Size(int index, string name)
    {
        if (_body is not null && !_body[index].IsList && _body[index].Count == 0)
        {
            return null;
        }

        return Read(index, name, static item => ServiceReplyItems.TryReadUnsigned(item, ulong.MaxValue, out var number) ? (ulong?)number : null);
    }

    /// <summary>Reads a code of one byte, whether or not there is a name for it.</summary>
    internal byte Code(int index, string name)
        => Read(index, name, static item => RecipeCodec.ReadCode(item)) ?? 0;

    /// <summary>Reads a code that has to have a name, because it says what to do.</summary>
    internal T Command<T>(int index, string name)
        where T : struct, Enum
        => Read(index, name, static item => RecipeCodec.ReadCode(item) is { } code && Enum.IsDefined((T)(object)code) ? (T?)(T)(object)code : null) ?? default;

    internal List<string> Texts(int index, string name)
        => List(index, name, static item => item.Format.IsText() ? item.GetString() : null);

    internal List<RecipeAttribute> Attributes(int index)
        => Read(index, "RCPATTRID", static item => RecipeCodec.ReadAttributes(item)) ?? [];

    internal List<T> List<T>(int index, string name, Func<SecsItem, T?> read)
        where T : class
        => Read(index, name, item => RecipeCodec.ReadList(item, read)) ?? [];

    internal RecipeBody Body(int index)
        => Read(index, "RCPBODY", static item => RecipeCodec.ReadBody(item)) ?? RecipeBody.Empty;

    internal RecipeReply Reply(int index)
        => Read(index, "RMACK", static item => RecipeCodec.ReadReply(item)) ?? RecipeReply.Successful;

    internal T? Read<T>(int index, string name, Func<SecsItem, T?> read)
        where T : class
    {
        var value = _body is null ? null : read(_body[index]);

        return value ?? Note<T>(name);
    }

    internal T? Read<T>(int index, string name, Func<SecsItem, T?> read)
        where T : struct
    {
        if (_body is not null && read(_body[index]) is { } value)
        {
            return value;
        }

        Unread ??= name;

        return null;
    }

    /// <summary>Says that a field says something that cannot be.</summary>
    internal void Refuse(string name) => Unread ??= name;

    private T? Note<T>(string name)
        where T : class
    {
        Unread ??= name;

        return null;
    }
}

/// <summary>Reads and writes the items of stream 15 and of S6F25.</summary>
internal static class RecipeCodec
{
    // ------------------------------------------------------------------ writing

    internal static SecsItem Text(string value, string name) => SecsItem.A(value).Named(name);

    internal static SecsItem Number(uint value, string name) => SecsItem.U4(value).Named(name);

    /// <summary>Writes <c>DATAID</c>, which is always nought.</summary>
    /// <remarks>It ties a long message to the inquiry before it, and on HSMS nobody needs to inquire.</remarks>
    internal static SecsItem DataId() => Number(0, "DATAID");

    internal static SecsItem Texts(IReadOnlyList<string> values, string name)
        => SecsItem.L([.. values.Select(value => Text(value, name))]);

    internal static SecsItem Reply(RecipeReply reply)
        => SecsItem.L(SecsItem.U1((byte)reply.Acknowledgement).Named("RMACK"), ServiceReplyItems.Errors(reply.Errors));

    internal static SecsItem Attributes(IReadOnlyList<RecipeAttribute> attributes)
        => SecsItem.L([.. attributes.Select(static attribute => SecsItem.L(
            Text(attribute.Name, "RCPATTRID"),
            attribute.CreateValue().Named("RCPATTRDATA")))]);

    internal static SecsItem Selections(IReadOnlyList<RecipeSelection> selections)
        => SecsItem.L([.. selections.Select(static selection => SecsItem.L(
            Text(selection.RecipeId, "RCPID"),
            SecsItem.L([.. selection.Parameters.Select(static parameter => SecsItem.L(
                Text(parameter.Name, "RCPPARNM"),
                parameter.CreateValue().Named("RCPPARVAL")))])))]);

    internal static SecsItem Rules(IReadOnlyList<RecipeParameter> parameters)
        => SecsItem.L([.. parameters.Select(static parameter => SecsItem.L(
            Text(parameter.Name, "RCPPARNM"),
            parameter.CreateValue().Named("RCPPARVAL"),
            Text(parameter.Rule, "RCPPARRULE")))]);

    /// <summary>Writes a body as what it is.</summary>
    /// <remarks>
    /// A binary one that lies in one chunk is not copied. A longer one is, to memory the message gives back,
    /// because an item is one run of bytes.
    /// </remarks>
    internal static SecsItem Body(RecipeBody body)
    {
        if (body.IsText)
        {
            return Text(body.GetText(), "RCPBODY");
        }

        if (body.Bytes.TryGetSlice(0, (int)Math.Min(body.Length, int.MaxValue), out var bytes))
        {
            return SecsItem.B(System.Runtime.InteropServices.MemoryMarshal.AsMemory(bytes)).Named("RCPBODY");
        }

        var joined = MemoryOwner<byte>.Allocate(checked((int)body.Length));
        body.Bytes.CopyTo(0, joined.Span);

        return SecsItem.B(joined).Named("RCPBODY");
    }

    /// <summary>Writes the parts of a managed recipe. The place of each part is its only name.</summary>
    internal static SecsItem Contents(RecipeContents? contents)
    {
        List<SecsItem> parts = [contents?.Generic is { } generic ? Section(generic) : SecsItem.L()];

        if (contents is { Body: not null } or { AgentSpecific: not null })
        {
            parts.Add(contents.Body is { } body ? Body(body) : SecsItem.B().Named("RCPBODY"));
        }

        if (contents?.AgentSpecific is { } sections)
        {
            parts.Add(SecsItem.L([.. sections.Select(Section)]));
        }

        return SecsItem.L([.. parts]);

        static SecsItem Section(RecipeSection section)
            => SecsItem.L(Text(section.Name, "RCPSECNM"), Attributes(section.Attributes));
    }

    internal static SecsItem Descriptors(IReadOnlyList<IReadOnlyList<RecipeDescriptor>> recipes)
        => SecsItem.L([.. recipes.Select(static recipe => SecsItem.L([.. recipe.Select(static descriptor => SecsItem.L(
            Text(descriptor.Name, "RCPDESCNM"),
            Text(descriptor.Time, "RCPDESCTIME"),
            Size(descriptor.Length, "RCPDESCLTH")))]))]);

    /// <summary>Writes a number of bytes, in the smallest of <c>U4</c> and <c>U8</c> that holds it.</summary>
    internal static SecsItem Size(ulong? size, string name)
        => (size switch
        {
            null => SecsItem.U4(),
            <= uint.MaxValue and { } small => SecsItem.U4((uint)small),
            { } large => SecsItem.U8(large),
        }).Named(name);

    // ------------------------------------------------------------------ reading

    internal static byte? ReadCode(SecsItem item)
        => item is { Format: SecsFormat.Binary or SecsFormat.U1, Count: 1 } ? item.FirstValueOrDefault<byte>() : null;

    /// <summary>Reads a list, or gives null when an entry of it cannot be read. A shorter list says something else.</summary>
    internal static List<T>? ReadList<T>(SecsItem item, Func<SecsItem, T?> read)
        where T : class
    {
        if (!item.IsList)
        {
            return null;
        }

        List<T> values = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (read(entry) is not { } value)
            {
                return null;
            }

            values.Add(value);
        }

        return values;
    }

    internal static RecipeReply? ReadReply(SecsItem item)
        => item is { IsList: true, Count: 2 }
            && ReadCode(item[0]) is { } code
            && ServiceReplyItems.ReadErrors(item[1]) is { } errors
                ? new RecipeReply { Acknowledgement = (RecipeAcknowledgement)code, Errors = errors }
                : null;

    internal static List<RecipeAttribute>? ReadAttributes(SecsItem item)
        => ReadList(item, static entry => entry is { IsList: true, Count: 2 } && entry[0].Format.IsText()
            ? new RecipeAttribute(entry[0].GetString(), entry[1])
            : null);

    internal static RecipeSelection? ReadSelection(SecsItem item)
        => item is { IsList: true, Count: 2 }
            && item[0].Format.IsText()
            && ReadList(item[1], static entry => ReadParameter(entry, 2)) is { } parameters
                ? new RecipeSelection { RecipeId = item[0].GetString(), Parameters = parameters }
                : null;

    internal static RecipeParameter? ReadParameter(SecsItem item, int fields)
        => item is { IsList: true } && item.Count == fields
            && item[0].Format.IsText()
            && !item[1].IsList
            && (fields < 3 || item[2].Format.IsText())
                ? new RecipeParameter(item[0].GetString(), item[1]) { Rule = fields < 3 ? string.Empty : item[2].GetString() }
                : null;

    internal static List<RecipeDescriptor>? ReadDescriptors(SecsItem recipe)
        => ReadList(recipe, static entry =>
        {
            var fields = new RecipeFields(entry, 3);

            var descriptor = new RecipeDescriptor
            {
                Name = fields.Text(0, "RCPDESCNM"),
                Time = fields.Text(1, "RCPDESCTIME"),
                Length = fields.Size(2, "RCPDESCLTH"),
            };

            return fields.Unread is null ? descriptor : null;
        });

    internal static RecipeBody? ReadBody(SecsItem item)
    {
        if (item.Format is SecsFormat.Binary)
        {
            return RecipeBody.From(item.Count == 0 ? default : item.GetMemory<byte>().Span);
        }

        if (item.Format is not SecsFormat.ASCII)
        {
            return null;
        }

        var text = item.GetString();

        // A character that is not one byte has lost the bytes it was.
        if (text.AsSpan().ContainsAnyExceptInRange('\0', '\u00FF'))
        {
            return null;
        }

        using var bytes = SpanOwner<byte>.Allocate(text.Length);
        Encoding.Latin1.GetBytes(text, bytes.Span);

        return new RecipeBody(ChunkedBytes.From(bytes.Span), isText: true);
    }

    /// <summary>Reads the parts of a managed recipe.</summary>
    /// <param name="item">The list of them.</param>
    /// <param name="sections">What the message was to be about, which says whether an empty body is one.</param>
    /// <returns>The parts, or null when they cannot be read.</returns>
    internal static RecipeContents? ReadContents(SecsItem item, RecipeSectionCode sections)
    {
        if (item is not { IsList: true, Count: <= 3 })
        {
            return null;
        }

        RecipeSection? generic = null;
        RecipeBody? body = null;
        List<RecipeSection>? agents = null;

        if (item.Count > 0 && item[0] is not { IsList: true, Count: 0 } && (generic = ReadSection(item[0])) is null)
        {
            return null;
        }

        if (item.Count > 1 && (body = ReadBody(item[1])) is null)
        {
            return null;
        }

        if (item.Count > 2 && (agents = ReadList(item[2], ReadSection)) is null)
        {
            return null;
        }

        return new RecipeContents
        {
            Generic = generic,
            Body = body is { Length: 0 } && !sections.HasBody() ? null : body,
            AgentSpecific = agents,
        };

        static RecipeSection? ReadSection(SecsItem section)
            => section is { IsList: true, Count: 2 } && section[0].Format.IsText() && ReadAttributes(section[1]) is { } attributes
                ? new RecipeSection { Name = section[0].GetString(), Attributes = attributes }
                : null;
    }
}
