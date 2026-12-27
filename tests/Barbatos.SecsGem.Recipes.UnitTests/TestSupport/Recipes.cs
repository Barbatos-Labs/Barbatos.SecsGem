// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>Recipes the tests are about, and how the tests write them down.</summary>
internal static class Make
{
    public static Recipe Recipe(string specification, string text = "step 1", params RecipeAttribute[] attributes)
        => new() { Specification = specification, Attributes = attributes, Body = RecipeBody.FromText(text) };

    public static RecipeSelection Selection(string id, params RecipeParameter[] parameters)
        => new() { RecipeId = id, Parameters = parameters };

    public static byte[] Pattern(int length)
    {
        var bytes = new byte[length];

        for (var i = 0; i < length; i++)
        {
            bytes[i] = (byte)((i * 31) ^ (i >> 8) ^ (i >> 16));
        }

        return bytes;
    }

    public static byte[] Bytes(this RecipeBody body)
    {
        var bytes = new byte[body.Length];
        body.CopyTo(bytes);

        return bytes;
    }

    public static string Print(this Recipe recipe)
        => $"{recipe.Specification} [{recipe.Attributes.Print()}] {recipe.Body.Print()}";

    public static string Print(this RecipeBody body) => $"{(body.IsText ? "text" : "bytes")} {Convert.ToHexString(body.Bytes())}";

    public static string Print(this IReadOnlyList<RecipeAttribute> attributes)
        => string.Join(',', attributes.Select(static one => $"{one.Name}={Print(one.CreateValue())}"));

    public static string Print(this RecipeParameter parameter) => $"{parameter.Name}={Print(parameter.CreateValue())}";

    public static string Print(this RecipeSelection selection)
        => $"{selection.RecipeId}({string.Join(';', selection.Parameters.Select(static one => one.Print()))})";

    public static string Print(this RecipeContents contents)
        => string.Join(
            ' ',
            contents.Generic is { } generic ? $"{generic.Name}({generic.Attributes.Print()})" : "-",
            contents.Body is { } body ? body.Print() : "-",
            contents.AgentSpecific is { } agents ? string.Join('|', agents.Select(static one => $"{one.Name}({one.Attributes.Print()})")) + ";" : "-");

    private static string Print(SecsItem item)
    {
        using (item)
        {
            return item.Format switch
            {
                SecsFormat.List => $"L{item.Count}",
                SecsFormat.ASCII => item.GetString(),
                _ => $"{item.Format}:{(item.Count == 0 ? "" : item.FirstValue<byte>())}",
            };
        }
    }
}
