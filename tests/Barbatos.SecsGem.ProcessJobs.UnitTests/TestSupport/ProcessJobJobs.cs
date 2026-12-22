// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>A job in one line, for the many tests that do not care what is in it.</summary>
internal static class ProcessJobJobs
{
    /// <summary>Creates a job for named substrates, with its variables in text.</summary>
    /// <remarks>Variables make it a job with variable tuning, which is the only kind that takes them.</remarks>
    public static ProcessJobResult Create(
        this ProcessJobManager manager,
        string? processJobId,
        string recipeId,
        IReadOnlyList<string>? material = null,
        bool startsAutomatically = true,
        params (string Name, string Value)[] parameters)
        => manager.Create(new ProcessJobDefinition
        {
            ProcessJobId = processJobId,
            RecipeId = recipeId,
            Material = ProcessJobMaterial.Substrates(material ?? []),
            StartsAutomatically = startsAutomatically,
            RecipeMethod = parameters.Length > 0
                ? ProcessJobRecipeMethod.WithVariableTuning
                : ProcessJobRecipeMethod.RecipeOnly,
            Parameters = [.. parameters.Select(static one => new ProcessJobParameter(one.Name, one.Value))],
        });

    /// <summary>Reads a job's variables as text.</summary>
    public static IEnumerable<string> Variables(this ProcessJob job)
        => job.Parameters.Select(static parameter =>
        {
            using var value = parameter.CreateValue();

            return $"{parameter.Name}={value.GetString()}";
        });

    /// <summary>The one error code of a refusal.</summary>
    public static uint? Code(this ProcessJobResult result)
    {
        Assert.False(result.IsAccepted);

        return Assert.Single(result.Errors).Code;
    }
}
