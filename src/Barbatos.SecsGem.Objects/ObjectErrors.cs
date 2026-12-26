// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects;

/// <summary>The errors a provider gives most, so that every provider at an end words them alike.</summary>
/// <remarks>
/// A host tells errors apart by their code, and a person by the text. Use a <see cref="ServiceError"/> of your
/// own for anything that is not here.
/// </remarks>
public static class ObjectErrors
{
    /// <summary>There is no such type here.</summary>
    /// <param name="objectType">The type.</param>
    /// <returns>The error, with <see cref="ServiceErrorCodes.UnknownObjectType"/>.</returns>
    public static ServiceError UnknownType(string objectType)
        => new(ServiceErrorCodes.UnknownObjectType, $"there is no object type {objectType}");

    /// <summary>There is no such object here.</summary>
    /// <param name="objectType">Its type. Empty when that was not said.</param>
    /// <param name="objectId">Its identifier.</param>
    /// <returns>The error, with <see cref="ServiceErrorCodes.UnknownObjectInstance"/>.</returns>
    public static ServiceError UnknownInstance(string objectType, string objectId)
    {
        ArgumentNullException.ThrowIfNull(objectType);

        return new(
            ServiceErrorCodes.UnknownObjectInstance,
            objectType.Length == 0 ? $"there is no object called {objectId}" : $"there is no {objectType} called {objectId}");
    }

    /// <summary>Objects of the type have no such attribute.</summary>
    /// <param name="objectType">The type.</param>
    /// <param name="name">The attribute.</param>
    /// <returns>The error, with <see cref="ServiceErrorCodes.UnknownAttributeName"/>.</returns>
    public static ServiceError UnknownAttribute(string objectType, string name)
        => new(ServiceErrorCodes.UnknownAttributeName, $"{objectType} has no attribute {name}");

    /// <summary>The attribute can be read and not set.</summary>
    /// <param name="name">The attribute.</param>
    /// <returns>The error, with <see cref="ServiceErrorCodes.ReadOnlyAttribute"/>.</returns>
    public static ServiceError ReadOnly(string name)
        => new(ServiceErrorCodes.ReadOnlyAttribute, $"{name} is not a host's to set");

    /// <summary>The value given is not one the attribute can have.</summary>
    /// <param name="name">The attribute.</param>
    /// <returns>The error, with <see cref="ServiceErrorCodes.InvalidAttributeValue"/>.</returns>
    public static ServiceError InvalidValue(string name)
        => new(ServiceErrorCodes.InvalidAttributeValue, $"the value given for {name} is not one it can have");

    /// <summary>Objects of the type do not do what was asked.</summary>
    /// <param name="what">What, in words.</param>
    /// <returns>The error, with <see cref="ServiceErrorCodes.UnsupportedOption"/>.</returns>
    public static ServiceError Unsupported(string what) => new(ServiceErrorCodes.UnsupportedOption, what);

    /// <summary>Says which of the attributes sent cannot be set: those there are none of, and those that are read-only.</summary>
    /// <param name="objectType">The type.</param>
    /// <param name="attributes">What was sent.</param>
    /// <param name="known">Every attribute of the type.</param>
    /// <param name="settable">Those a host may set.</param>
    /// <returns>An error for each. Empty when all can be set, and then nothing has been said of their values.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attributes"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<ServiceError> NotSettable(
        string objectType,
        IReadOnlyList<ObjectAttribute> attributes,
        IReadOnlyList<string> known,
        IReadOnlyList<string> settable)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        return
        [
            .. attributes
                .Where(one => !settable.Contains(one.Name, StringComparer.Ordinal))
                .Select(one => known.Contains(one.Name, StringComparer.Ordinal)
                    ? ReadOnly(one.Name)
                    : UnknownAttribute(objectType, one.Name)),
        ];
    }

    internal static ServiceError Unreadable(string what)
        => new(ServiceErrorCodes.SyntaxError, $"{what} could not be read");

    internal static ServiceError[] AtLeastOne(ServiceError[] errors)
        => errors is { Length: > 0 }
            ? errors
            : throw new ArgumentException("A refusal says why: give at least one error.", nameof(errors));
}
