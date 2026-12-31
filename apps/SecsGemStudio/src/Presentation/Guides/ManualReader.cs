// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Presentation.Editing;

namespace Barbatos.SecsGemStudio.Presentation.Guides;

/// <summary>Opens the manual in the language of the window, and says so if this computer has nothing to show it with.</summary>
public sealed class ManualReader(IStudioHelp help, IStudioTexts texts, Notice notice)
{
    /// <summary>Opens a page.</summary>
    /// <param name="page">Which one, such as "index", or "codes/SGS2003" for what a code means.</param>
    public void Show(string page)
    {
        if (!help.ShowManual(texts.Culture.Name, page))
        {
            notice.Say("help.no-browser");
        }
    }
}
