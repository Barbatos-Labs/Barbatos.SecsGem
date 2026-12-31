// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Runtime.InteropServices;
using System.Windows;
using Barbatos.SecsGemStudio.Presentation;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>The clipboard of Windows.</summary>
internal sealed class StudioClipboard : IStudioClipboard
{
    public bool Put(string text)
    {
        try
        {
            // It stays there after Studio has ended.
            Clipboard.SetDataObject(text, copy: true);
            return true;
        }
        catch (ExternalException)
        {
            // WPF has tried it several times by now.
            return false;
        }
    }
}
