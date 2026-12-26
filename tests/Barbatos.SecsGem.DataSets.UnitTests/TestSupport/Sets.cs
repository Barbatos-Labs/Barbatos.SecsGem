// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>Data sets the tests are about.</summary>
internal static class Sets
{
    public static DataSet Of(string name, string text, DataSetKind kind = DataSetKind.Data)
        => new() { Name = name, Kind = kind, Content = DataSetContent.FromText(text) };

    public static DataSet Records(string name, params string[] records)
        => new() { Name = name, Content = DataSetContent.FromRecords(records) };

    /// <summary>Makes a stream of so many bytes, no two chunks of which are alike.</summary>
    public static DataSet Large(string name, int length, DataSetKind kind = DataSetKind.Data)
        => new() { Name = name, Kind = kind, Content = DataSetContent.From(Pattern(length)) };

    /// <summary>Makes records of so many bytes each, no two of which are alike.</summary>
    public static DataSet LargeRecords(string name, params int[] lengths)
    {
        var bytes = Pattern(lengths.Sum());
        var at = 0;

        return new DataSet
        {
            Name = name,
            Content = DataSetContent.FromRecords([.. lengths.Select(length => new ReadOnlyMemory<byte>(bytes, (at += length) - length, length))]),
        };
    }

    public static byte[] Pattern(int length)
    {
        var bytes = new byte[length];

        for (var i = 0; i < length; i++)
        {
            bytes[i] = (byte)((i * 31) ^ (i >> 8) ^ (i >> 16));
        }

        return bytes;
    }

    public static byte[] Bytes(this DataSetContent content)
    {
        var bytes = new byte[content.Length];
        content.CopyTo(bytes);

        return bytes;
    }

    public static string[] RecordTexts(this DataSetContent content)
        => [.. Enumerable.Range(0, content.RecordCount).Select(content.GetRecordText)];

    public static DataSetInMemoryStore Store(params DataSet[] dataSets)
    {
        var store = new DataSetInMemoryStore();

        foreach (var dataSet in dataSets)
        {
            store.Put(dataSet);
        }

        return store;
    }
}
