// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Manual;

/// <summary>What the build starts: where the texts are, and where the pages go.</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args is not [var texts, var output])
        {
            Console.Error.WriteLine("Usage: <folder with a folder of texts for each language> <folder for the pages>");
            return 2;
        }

        // A page whose text is gone may not stay behind.
        if (Directory.Exists(output))
        {
            Directory.Delete(output, recursive: true);
        }

        foreach (var language in Directory.EnumerateDirectories(texts))
        {
            ManualPages.Make(language, Path.Combine(output, Path.GetFileName(language)));
        }

        return 0;
    }
}
