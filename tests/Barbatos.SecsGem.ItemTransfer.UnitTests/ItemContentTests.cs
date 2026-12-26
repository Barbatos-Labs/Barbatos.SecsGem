// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>The bytes of an item, whatever pieces they came in.</summary>
public sealed class ItemContentTests
{
    private const int Chunk = ItemContent.ChunkSize;

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(Chunk - 1, 1)]
    [InlineData(Chunk, 1)]
    [InlineData(Chunk + 1, 2)]
    [InlineData((2 * Chunk) + 5, 3)]
    public void Every_chunk_is_full_but_the_last(int length, int chunks)
    {
        var bytes = Items.Large("x", length).Content.Bytes();
        var content = ItemContent.From(bytes);

        Assert.Equal(length, content.Length);
        Assert.Equal(chunks, content.Chunks.Count);
        Assert.All(content.Chunks.SkipLast(1), static chunk => Assert.Equal(Chunk, chunk.Length));
        Assert.Equal(bytes, content.Bytes());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1_000)]
    [InlineData(Chunk - 1)]
    [InlineData(Chunk)]
    [InlineData(Chunk + 1)]
    public async Task Pieces_of_any_size_become_the_same_item(int size)
    {
        var whole = Items.Large("x", (size == 1 ? 1 : 2 * Chunk) + 77).Content.Bytes();
        var builder = new List<byte>();

        // Through a stream that gives no more than so many bytes at a time.
        var content = await ItemContent.ReadFromAsync(new Dribble(whole, size), TestContext.Current.CancellationToken);

        foreach (var chunk in content.Chunks)
        {
            builder.AddRange(chunk.Span);
        }

        Assert.Equal(whole, builder);
        Assert.All(content.Chunks.SkipLast(1), static chunk => Assert.Equal(Chunk, chunk.Length));
    }

    [Fact]
    public async Task It_is_written_to_a_stream_as_it_was_read_from_one()
    {
        var content = Items.Large("x", Chunk + 9).Content;
        using var stream = new MemoryStream();

        await content.WriteToAsync(stream, TestContext.Current.CancellationToken);

        Assert.Equal(content.Bytes(), stream.ToArray());
        Assert.Equal("65545 byte(s)", content.ToString());
    }

    [Fact]
    public void Text_is_text_even_where_a_character_lies_across_two_chunks()
    {
        var text = new string('a', Chunk - 1) + "ệ" + "the end";

        Assert.Equal(text, ItemContent.FromText(text).GetText());
        Assert.Equal(string.Empty, ItemContent.Empty.GetText());
    }

    [Fact]
    public void It_keeps_a_copy_of_what_it_was_given()
    {
        var mine = "LOT"u8.ToArray();
        var content = ItemContent.From(mine);

        mine[0] = (byte)'X';

        Assert.Equal("LOT", content.GetText());
    }

    [Fact]
    public async Task What_is_not_there_or_does_not_fit_throws()
    {
        Assert.Throws<ArgumentNullException>("text", static () => ItemContent.FromText(null!));
        Assert.Throws<ArgumentException>("destination", static () => ItemContent.From("LOT"u8).CopyTo(new byte[2]));
        await Assert.ThrowsAsync<ArgumentNullException>("source", static async () => await ItemContent.ReadFromAsync(null!, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentNullException>("destination", static async () => await ItemContent.Empty.WriteToAsync(null!, TestContext.Current.CancellationToken));
    }

    private sealed class Dribble(byte[] bytes, int size) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => base.ReadAsync(buffer[..Math.Min(size, buffer.Length)], cancellationToken);
    }
}
