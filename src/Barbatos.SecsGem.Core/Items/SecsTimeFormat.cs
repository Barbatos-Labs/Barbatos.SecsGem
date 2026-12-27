// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem;

/// <summary>The forms a time has in a SECS-II text.</summary>
/// <remarks>The numbers are those of GEM's <c>TimeFormat</c> constant.</remarks>
public enum SecsTimeFormat : byte
{
    /// <summary><c>YYMMDDhhmmss</c>: no century, and no part of a second.</summary>
    Characters12 = 0,

    /// <summary><c>YYYYMMDDhhmmsscc</c>, with hundredths of a second.</summary>
    Characters16 = 1,

    /// <summary><c>YYYY-MM-DDThh:mm:ss.sTZD</c>, at most 32 characters. The only one that says which zone it is in.</summary>
    Extended = 2,
}
