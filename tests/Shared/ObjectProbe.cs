// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Testing;

/// <summary>Asks a provider the way object services does, in one line a question.</summary>
internal static class ObjectProbe
{
    /// <summary>Reads an object.</summary>
    /// <param name="provider">Who has it.</param>
    /// <param name="objectType">Its type.</param>
    /// <param name="objectId">Its identifier.</param>
    /// <param name="attributes">Which attributes. None is every one its type has.</param>
    /// <returns>The attributes by name, or <see langword="null"/> when there is no such object.</returns>
    public static async Task<Dictionary<string, SecsItem>?> LookAsync(
        this IObjectProvider provider,
        string objectType,
        string objectId,
        params string[] attributes)
    {
        var token = TestContext.Current.CancellationToken;
        var names = attributes.Length > 0 ? attributes : await provider.GetAttributeNamesAsync(objectType, token);

        return (await provider.ReadAsync(new ObjectName(objectType, objectId), names, token))
            ?.ToDictionary(static one => one.Name, static one => one.Value);
    }

    /// <summary>Sets attributes of an object.</summary>
    /// <param name="provider">Who has it.</param>
    /// <param name="objectType">Its type.</param>
    /// <param name="objectId">Its identifier.</param>
    /// <param name="attributes">The attributes.</param>
    /// <returns>The codes of what was wrong. None is what was asked for, done.</returns>
    public static async Task<IReadOnlyList<uint>> TellAsync(
        this IObjectProvider provider,
        string objectType,
        string objectId,
        params (string Name, SecsItem Value)[] attributes)
        => Codes(await provider.WriteAsync(new ObjectName(objectType, objectId), List(attributes), TestContext.Current.CancellationToken));

    /// <summary>Creates an object.</summary>
    /// <param name="provider">Who is to have it.</param>
    /// <param name="objectType">Its type.</param>
    /// <param name="objectId">Its identifier, or <see langword="null"/> to leave it to the provider.</param>
    /// <param name="attributes">The attributes.</param>
    /// <returns>What the provider answered.</returns>
    public static ValueTask<ObjectCreateResult> MakeAsync(
        this IObjectProvider provider,
        string objectType,
        string? objectId = null,
        params (string Name, SecsItem Value)[] attributes)
        => provider.CreateAsync(
            new ObjectCreateRequest { ObjectType = objectType, ObjectId = objectId, Attributes = List(attributes) },
            TestContext.Current.CancellationToken);

    /// <summary>Deletes an object.</summary>
    /// <param name="provider">Who has it.</param>
    /// <param name="objectType">Its type.</param>
    /// <param name="objectId">Its identifier.</param>
    /// <returns>The codes of what was wrong.</returns>
    public static async Task<IReadOnlyList<uint>> DropAsync(this IObjectProvider provider, string objectType, string objectId)
        => Codes(await provider.DeleteAsync(new ObjectName(objectType, objectId), [], TestContext.Current.CancellationToken));

    /// <summary>Takes the codes out of a list of errors.</summary>
    /// <param name="errors">The errors.</param>
    /// <returns>Their codes, in order.</returns>
    public static IReadOnlyList<uint> Codes(this IReadOnlyList<ServiceError> errors)
        => [.. errors.Select(static error => error.Code!.Value)];

    private static ObjectAttribute[] List((string Name, SecsItem Value)[] attributes)
        => [.. attributes.Select(static one => new ObjectAttribute { Name = one.Name, Value = one.Value })];
}
