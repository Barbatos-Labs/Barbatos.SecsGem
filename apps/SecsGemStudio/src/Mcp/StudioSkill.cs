// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

// The extension for skills is final as a proposal and beta as a specification, and the package says so of all it has.
#pragma warning disable MCPEXP005

using ModelContextProtocol.Extensions.Skills;

namespace Barbatos.SecsGemStudio.Mcp;

/// <summary>How to work with Studio, for an agent that has just come in.</summary>
/// <remarks>
/// It is in this assembly and not only in the folder beside the program. So it is always the one of the tools that
/// go with it, and nobody has to fetch it, copy it, or do that again after an update.
/// </remarks>
internal static class StudioSkill
{
    /// <summary>What an agent asks for to read it.</summary>
    public const string Uri = "skill://secsgem-studio/SKILL.md";

    private const string Folder = "skill/";

    /// <summary>Gets the skill with all of its files.</summary>
    public static McpServerSkillPackage Read()
    {
        var assembly = typeof(StudioSkill).Assembly;

        return McpServerSkillPackage.Create(
            from name in assembly.GetManifestResourceNames()
            where name.StartsWith(Folder, StringComparison.Ordinal)
            select new McpServerSkillFile { Path = name[Folder.Length..].Replace('\\', '/'), Content = Bytes(name) });

        byte[] Bytes(string name)
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }
    }
}
