// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Something whose words are written where they stand on the canvas.</summary>
public interface IWrittenInPlace
{
    /// <summary>Gets a value indicating whether somebody is writing.</summary>
    bool IsWriting { get; }

    /// <summary>Lets somebody write.</summary>
    void BeginWriting();

    /// <summary>Ends it.</summary>
    /// <param name="isKept">Whether what was written counts.</param>
    void EndWriting(bool isKept);
}
