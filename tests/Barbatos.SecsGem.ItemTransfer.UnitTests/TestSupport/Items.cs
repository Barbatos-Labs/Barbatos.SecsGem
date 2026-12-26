// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>The items the tests use.</summary>
internal static class Items
{
    public const string Program = ItemType.UnformattedProcessProgram;
    public const string Manual = ItemType.GemDocumentation;

    /// <summary>The two types every store of the tests has: one to write, and one only to read.</summary>
    public static ItemType[] Types => [ItemType.Writable(Program), ItemType.ReadOnly(Manual)];

    public static Item Of(string id, string text, string type = Program, string version = "2026122612000000")
        => new() { Type = type, Id = id, Version = version, Content = ItemContent.From(Encoding.Latin1.GetBytes(text)) };

    /// <summary>Makes an item of so many bytes, no two chunks of which are alike.</summary>
    public static Item Large(string id, int length)
    {
        var bytes = new byte[length];

        for (var i = 0; i < length; i++)
        {
            bytes[i] = (byte)((i * 31) ^ (i >> 8) ^ (i >> 16));
        }

        return new Item { Type = Program, Id = id, Version = "V", Content = ItemContent.From(bytes) };
    }

    public static byte[] Bytes(this ItemContent content)
    {
        var bytes = new byte[content.Length];
        content.CopyTo(bytes);

        return bytes;
    }

    public static string Text(this ItemContent content) => Encoding.Latin1.GetString(content.Bytes());

    public static ItemInMemoryStore Store(params Item[] items)
    {
        var store = new ItemInMemoryStore(Types);

        foreach (var item in items)
        {
            Assert.True(store.Put(item).IsAccepted);
        }

        return store;
    }
}
