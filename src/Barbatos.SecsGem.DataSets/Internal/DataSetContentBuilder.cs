// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;

namespace Barbatos.SecsGem.DataSets;

/// <summary>Collects the pieces of a data set, and remembers where each ended in case they are records.</summary>
internal sealed class DataSetContentBuilder
{
    private readonly ChunkedBytesBuilder _bytes = new();
    private readonly List<long> _ends = [];

    internal long Length => _bytes.Length;

    internal int Pieces => _ends.Count;

    internal void Append(ReadOnlySpan<byte> piece)
    {
        _bytes.Append(piece);
        _ends.Add(_bytes.Length);
    }

    internal DataSetContent Build(DataSetRecordType recordType)
        => new(_bytes.Build(), recordType is DataSetRecordType.Discrete ? _ends : null);
}
