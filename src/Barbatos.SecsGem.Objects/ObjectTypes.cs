// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Objects;

/// <summary>Whether a service of stream 14 was done - <c>OBJACK</c>.</summary>
/// <remarks>
/// Yes or no, and nothing more. What was wrong is in the list of errors beside it: see
/// <see cref="ObjectStatus.Errors"/>.
/// </remarks>
public enum ObjectAcknowledgement : byte
{
    /// <summary>It was done, all of it.</summary>
    Successful = 0,

    /// <summary>Something was wrong. Part of it may still have been done.</summary>
    Error = 1,

    /// <summary>A code from 2 up, which is reserved. Never a yes.</summary>
    Other = 2,
}

/// <summary>How a reply of stream 14 ends - <c>OBJACK</c> and the errors.</summary>
/// <remarks>
/// <strong>An error does not mean that nothing came back.</strong> A get that names three objects and one
/// that does not exist answers with the three, <see cref="ObjectAcknowledgement.Error"/>, and why.
/// </remarks>
public sealed class ObjectStatus
{
    /// <summary>Whether it was done - <c>OBJACK</c>.</summary>
    public required ObjectAcknowledgement Acknowledgement { get; init; }

    /// <summary>What was wrong - <c>ERRCODE</c> and <c>ERRTEXT</c>. See <see cref="ServiceErrorCodes"/>.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];

    /// <summary>Gets a value indicating whether all of it was done.</summary>
    public bool IsSuccessful => Acknowledgement == ObjectAcknowledgement.Successful;

    /// <summary>Returns the code and the errors.</summary>
    /// <returns>For example <c>Error: 3 there is no Carrier called FOUP9</c>.</returns>
    public override string ToString()
        => Errors.Count == 0 ? Acknowledgement.ToString() : $"{Acknowledgement}: {string.Join("; ", Errors)}";
}

/// <summary>An object's type and identifier: what tells one object from every other at one end.</summary>
/// <param name="ObjectType">What kind of object - <c>OBJTYPE</c>. Empty where a specifier leaves it out.</param>
/// <param name="ObjectId">Which of them - <c>OBJID</c>.</param>
/// <remarks>
/// An <c>OBJSPEC</c> is a path of these: <c>type:id&gt;</c> for each, from the outside in. The type may be
/// left out where the identifier says enough, and the last <c>&gt;</c> may be left out too. This library
/// writes both.
/// </remarks>
public readonly record struct ObjectName(string ObjectType, string ObjectId)
{
    /// <summary>Writes a path as an <c>OBJSPEC</c>.</summary>
    /// <param name="path">The objects, the outermost first.</param>
    /// <returns>For example <c>Equipment:ETCH01&gt;ControlJob:CJ1&gt;</c>. Empty for no objects.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    public static string Format(params ObjectName[] path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return string.Concat(path.Select(static name => name.ToString()));
    }

    /// <summary>Reads an <c>OBJSPEC</c>.</summary>
    /// <param name="specification">The text.</param>
    /// <param name="path">The objects, the outermost first. Empty for empty text.</param>
    /// <returns><see langword="false"/> when a part of it has no identifier.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="specification"/> is <see langword="null"/>.</exception>
    public static bool TryParse(string specification, out IReadOnlyList<ObjectName> path)
    {
        ArgumentNullException.ThrowIfNull(specification);

        path = [];

        if (specification.Length == 0)
        {
            return true;
        }

        var text = specification.EndsWith('>') ? specification[..^1] : specification;
        List<ObjectName> names = [];

        foreach (var part in text.Split('>'))
        {
            var colon = part.IndexOf(':', StringComparison.Ordinal);
            var name = new ObjectName(colon < 0 ? string.Empty : part[..colon], part[(colon + 1)..]);

            if (name.ObjectId.Length == 0)
            {
                return false;
            }

            names.Add(name);
        }

        path = names;
        return true;
    }

    /// <summary>Returns the object as one part of an <c>OBJSPEC</c>.</summary>
    /// <returns>For example <c>ControlJob:CJ1&gt;</c>.</returns>
    public override string ToString()
        => string.IsNullOrEmpty(ObjectType) ? $"{ObjectId}>" : $"{ObjectType}:{ObjectId}>";
}

/// <summary>An attribute of an object - <c>ATTRID</c> and <c>ATTRDATA</c>.</summary>
/// <remarks>
/// <para>
/// <see cref="Value"/> is a whole <see cref="SecsItem"/>, because <c>ATTRDATA</c> has no format of its
/// own: an attribute is whatever the object's own standard says it is, a list of structures included.
/// </para>
/// <para>
/// <strong>Who owns the item</strong> depends on the direction, and the rule is the same for every item
/// in this package:
/// </para>
/// <list type="bullet">
/// <item>
/// <description>
/// <strong>One you hand to this library becomes the library's</strong>, and is disposed with the message it
/// travels in. Build a fresh one each time. That goes for a value an <see cref="IObjectProvider"/>
/// returns and for one given to <see cref="ObjectServices"/>.
/// </description>
/// </item>
/// <item>
/// <description>
/// <strong>One this library hands you is a view</strong> into the message it arrived in, and is gone when
/// the call or the callback it came with returns. Copy what is kept.
/// </description>
/// </item>
/// </list>
/// </remarks>
public sealed class ObjectAttribute
{
    /// <summary>What the attribute is called - <c>ATTRID</c>.</summary>
    public required string Name { get; init; }

    /// <summary>What it is - <c>ATTRDATA</c>. See the remarks on this class for who disposes it.</summary>
    public required SecsItem Value { get; init; }
}

/// <summary>How a value stands to an attribute, for a get that only wants some objects - <c>ATTRRELN</c>.</summary>
/// <remarks>
/// <strong>It is said of the value, not of the attribute.</strong> The item is the relation that the
/// qualifying value has to the attribute's. To ask for the carriers with a capacity over 13, send 13 and
/// <see cref="ValueIsLess"/>.
/// </remarks>
public enum ObjectAttributeRelation : byte
{
    /// <summary>The value equals the attribute.</summary>
    ValueEquals = 0,

    /// <summary>The value differs from the attribute.</summary>
    ValueDiffers = 1,

    /// <summary>The value is less than the attribute.</summary>
    ValueIsLess = 2,

    /// <summary>The value is the attribute's or less.</summary>
    ValueIsLessOrEqual = 3,

    /// <summary>The value is greater than the attribute.</summary>
    ValueIsGreater = 4,

    /// <summary>The value is the attribute's or greater.</summary>
    ValueIsGreaterOrEqual = 5,

    /// <summary>The attribute is a set, and the value is in it.</summary>
    ValueIsInSet = 6,

    /// <summary>The attribute is a set, and the value is not in it.</summary>
    ValueIsNotInSet = 7,
}

/// <summary>One condition an object has to meet - <c>ATTRID</c>, <c>ATTRDATA</c> and <c>ATTRRELN</c>.</summary>
/// <remarks>
/// Numbers are compared as numbers whatever their formats are, and text by its characters. A list or a
/// <c>BOOLEAN</c> can only be the same as the attribute or not. Two that have no such relation, text and
/// a number for one, are an error and not a "no".
/// </remarks>
public sealed class ObjectQualifier
{
    /// <summary>Which attribute - <c>ATTRID</c>.</summary>
    public required string Name { get; init; }

    /// <summary>What it is compared with - <c>ATTRDATA</c>. Owned as an attribute's value is.</summary>
    public required SecsItem Value { get; init; }

    /// <summary>How the value stands to the attribute - <c>ATTRRELN</c>. Mind which way round it is.</summary>
    public ObjectAttributeRelation Relation { get; init; }
}

/// <summary>What a get asks for - S14F1.</summary>
public sealed class ObjectAttributeRequest
{
    /// <summary>Whose objects - <c>OBJSPEC</c>. Empty for the other end's own.</summary>
    public string ObjectSpecification { get; init; } = string.Empty;

    /// <summary>What kind of object - <c>OBJTYPE</c>.</summary>
    public required string ObjectType { get; init; }

    /// <summary>Which of them - <c>OBJID</c>. <strong>Empty asks for every one.</strong></summary>
    public IReadOnlyList<string> ObjectIds { get; init; } = [];

    /// <summary>What they have to meet, all of it. Empty for no condition.</summary>
    public IReadOnlyList<ObjectQualifier> Qualifiers { get; init; } = [];

    /// <summary>Which attributes - <c>ATTRID</c>. <strong>Empty asks for every one.</strong></summary>
    public IReadOnlyList<string> Attributes { get; init; } = [];
}

/// <summary>What a set asks for - S14F3.</summary>
public sealed class ObjectAttributeWrite
{
    /// <summary>Whose objects - <c>OBJSPEC</c>. Empty for the other end's own.</summary>
    public string ObjectSpecification { get; init; } = string.Empty;

    /// <summary>What kind of object - <c>OBJTYPE</c>.</summary>
    public required string ObjectType { get; init; }

    /// <summary>Which of them - <c>OBJID</c>. <strong>Empty sets every one.</strong></summary>
    public IReadOnlyList<string> ObjectIds { get; init; } = [];

    /// <summary>The attributes and what to make them.</summary>
    public required IReadOnlyList<ObjectAttribute> Attributes { get; init; }
}

/// <summary>One object and its attributes, as a get or a set answers - S14F2 and S14F4.</summary>
public sealed class ObjectAttributeValues
{
    /// <summary>Which object - <c>OBJID</c>.</summary>
    public required string ObjectId { get; init; }

    /// <summary>Its attributes. Empty in the answer to a set that named an object there is none of.</summary>
    public required IReadOnlyList<ObjectAttribute> Attributes { get; init; }

    /// <summary>Finds an attribute by name.</summary>
    /// <param name="name">The name - <c>ATTRID</c>.</param>
    /// <returns>Its value, or <see langword="null"/> when the answer has none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public SecsItem? Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return Attributes.FirstOrDefault(one => string.Equals(one.Name, name, StringComparison.Ordinal))?.Value;
    }
}

/// <summary>A name with a value of any format: <c>SPNAME</c> and <c>SPVAL</c>, or <c>CPNAME</c> and <c>CEPVAL</c>.</summary>
/// <remarks>
/// The value is owned as an attribute's is; see <see cref="ObjectAttribute"/>. A parameter that is defined
/// as a list is always a list, one with one entry included.
/// </remarks>
public sealed class ObjectParameter
{
    /// <summary>What the parameter is called.</summary>
    public required string Name { get; init; }

    /// <summary>What it is.</summary>
    public required SecsItem Value { get; init; }

    /// <summary>Gets the value as text: itself, or one number's digits.</summary>
    /// <remarks><see langword="null"/> for a list, for several numbers, and for no value at all in a format that is not text.</remarks>
    public string? Text => ObjectCodec.TryReadValue(Value, out var text) ? text : null;

    /// <summary>Makes a parameter that is text.</summary>
    /// <param name="name">What it is called.</param>
    /// <param name="value">What it is.</param>
    /// <returns>The parameter, for one message.</returns>
    public static ObjectParameter Of(string name, string value)
        => new() { Name = name, Value = SecsItem.A(value) };

    /// <summary>Makes a parameter that is a number.</summary>
    /// <param name="name">What it is called.</param>
    /// <param name="value">What it is. Sent as a <c>U4</c>.</param>
    /// <returns>The parameter, for one message.</returns>
    public static ObjectParameter Of(string name, uint value)
        => new() { Name = name, Value = SecsItem.U4(value) };

    /// <summary>Returns the name and the value.</summary>
    /// <returns>For example <c>Speed=450</c>.</returns>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{Name}={Text ?? $"{Value.Format}[{Value.Count}]"}");
}
