// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.IO.Pipelines;
using System.Text.Json;
using Barbatos.SecsGem.Serialization;
using Barbatos.SecsGem.Serialization.Json.Internal;

namespace Barbatos.SecsGem.Serialization.Json;

/// <summary>
/// Writes messages as JSON.
/// </summary>
/// <remarks>
/// <para>
/// Built on <see cref="Utf8JsonWriter"/> straight over the output buffer. There is no
/// intermediate <c>JsonDocument</c>, no <c>JsonNode</c> tree and no <see cref="string"/> per
/// value: numbers go from their binary form to UTF-8 bytes in one step.
/// </para>
/// <para>
/// <see cref="SecsWriteOptions.NewLine"/> and <see cref="SecsWriteOptions.IndentSize"/> are
/// honoured on every runtime, so a document is the same bytes wherever it was written. That took
/// work: <c>Utf8JsonWriter</c> on .NET 8 writes <see cref="Environment.NewLine"/> and two spaces a
/// level whatever it is asked, and until a test ran on Linux this writer passed that straight
/// through - CRLF on Windows, LF elsewhere, and the committed fixtures matching only the first.
/// Where the runtime's writer cannot produce the bytes asked for, the whitespace it writes is
/// rewritten on the way out.
/// </para>
/// </remarks>
public sealed class JsonFormatWriter : ISecsFormatWriter
{
    /// <inheritdoc/>
    public SecsFormatDescriptor Descriptor => JsonFormat.Descriptor;

    /// <inheritdoc/>
    public async ValueTask WriteAsync(
        PipeWriter output,
        SecsMessage message,
        SecsWriteOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(message);

        options ??= SecsWriteOptions.Default;
        using var whitespace = CreateWriter(output, options, out var writer);
        WriteMessage(writer, message, options);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        await writer.DisposeAsync().ConfigureAwait(false);
        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask<int> WriteAllAsync(
        PipeWriter output,
        IAsyncEnumerable<SecsMessage> messages,
        SecsWriteOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(messages);

        options ??= SecsWriteOptions.Default;
        using var whitespace = CreateWriter(output, options, out var writer);
        var count = 0;

        writer.WriteStartArray();
        await foreach (var message in messages.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            WriteMessage(writer, message, options);
            count++;

            // Flush per message: the array stays open, but the bytes written so far go out, so a
            // long capture does not accumulate in memory.
            await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
            await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        writer.WriteEndArray();
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        await writer.DisposeAsync().ConfigureAwait(false);
        await output.FlushAsync(cancellationToken).ConfigureAwait(false);

        return count;
    }

    /// <summary>Writes one message object.</summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="message">The message.</param>
    /// <param name="options">Formatting options.</param>
    public static void WriteMessage(Utf8JsonWriter writer, SecsMessage message, SecsWriteOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(message);
        options ??= SecsWriteOptions.Default;

        writer.WriteStartObject();

        if (!string.IsNullOrEmpty(message.Name))
        {
            writer.WriteString(JsonFormat.NameProperty, message.Name);
        }

        writer.WriteNumber(JsonFormat.StreamProperty, message.S);
        writer.WriteNumber(JsonFormat.FunctionProperty, message.F);
        writer.WriteBoolean(JsonFormat.ReplyExpectedProperty, message.ReplyExpected);

        if (message.Item is not null)
        {
            writer.WritePropertyName(JsonFormat.ItemProperty);
            WriteItem(writer, message.Item, options);
        }

        writer.WriteEndObject();
    }

    /// <summary>Writes one item object.</summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="item">The item.</param>
    /// <param name="options">Formatting options.</param>
    public static void WriteItem(Utf8JsonWriter writer, SecsItem item, SecsWriteOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(item);
        options ??= SecsWriteOptions.Default;

        writer.WriteStartObject();
        writer.WritePropertyName(item.Format.GetName());

        switch (item.Format)
        {
            case SecsFormat.List:
                writer.WriteStartArray();
                foreach (var child in item.Items)
                {
                    WriteItem(writer, child, options);
                }

                writer.WriteEndArray();
                break;

            case SecsFormat.ASCII:
            case SecsFormat.JIS8:
                writer.WriteStringValue(item.GetString());
                break;

            case SecsFormat.Boolean:
                writer.WriteStartArray();
                foreach (var value in item.GetSpan<bool>())
                {
                    writer.WriteBooleanValue(value);
                }

                writer.WriteEndArray();
                break;

            case SecsFormat.Binary:
            case SecsFormat.U1:
                WriteNumbers(writer, item.GetSpan<byte>(), static (w, v) => w.WriteNumberValue(v));
                break;
            case SecsFormat.I1:
                WriteNumbers(writer, item.GetSpan<sbyte>(), static (w, v) => w.WriteNumberValue(v));
                break;
            case SecsFormat.I2:
                WriteNumbers(writer, item.GetSpan<short>(), static (w, v) => w.WriteNumberValue(v));
                break;
            case SecsFormat.I4:
                WriteNumbers(writer, item.GetSpan<int>(), static (w, v) => w.WriteNumberValue(v));
                break;
            case SecsFormat.U2:
                WriteNumbers(writer, item.GetSpan<ushort>(), static (w, v) => w.WriteNumberValue(v));
                break;
            case SecsFormat.U4:
                WriteNumbers(writer, item.GetSpan<uint>(), static (w, v) => w.WriteNumberValue(v));
                break;
            case SecsFormat.F4:
                WriteNumbers(writer, item.GetSpan<float>(), static (w, v) => w.WriteNumberValue(v));
                break;
            case SecsFormat.F8:
                WriteNumbers(writer, item.GetSpan<double>(), static (w, v) => w.WriteNumberValue(v));
                break;

            // 64-bit integers are the one place JSON cannot be trusted: a reader that parses
            // numbers as doubles rounds anything past 2^53. Quoting keeps them exact.
            case SecsFormat.I8:
                if (options.WriteLargeIntegersAsStrings)
                {
                    WriteNumbers(writer, item.GetSpan<long>(), static (w, v) => w.WriteStringValue(v.ToString(CultureInfo.InvariantCulture)));
                }
                else
                {
                    WriteNumbers(writer, item.GetSpan<long>(), static (w, v) => w.WriteNumberValue(v));
                }

                break;
            case SecsFormat.U8:
                if (options.WriteLargeIntegersAsStrings)
                {
                    WriteNumbers(writer, item.GetSpan<ulong>(), static (w, v) => w.WriteStringValue(v.ToString(CultureInfo.InvariantCulture)));
                }
                else
                {
                    WriteNumbers(writer, item.GetSpan<ulong>(), static (w, v) => w.WriteNumberValue(v));
                }

                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(item), (int)item.Format, "Not a SECS-II item format.");
        }

        if (options.WriteItemLabels && !string.IsNullOrEmpty(item.Label))
        {
            writer.WriteString(JsonFormat.LabelProperty, item.Label);
        }

        writer.WriteEndObject();
    }

    /// <summary>
    /// A JSON writer over <paramref name="output"/> that writes the whitespace
    /// <paramref name="options"/> asks for, and the rewriting buffer it needs to, if it needs one.
    /// </summary>
    /// <param name="output">Where the document goes.</param>
    /// <param name="options">The options whose whitespace the document must have.</param>
    /// <param name="writer">The writer to write the document with.</param>
    /// <returns>The buffer standing between the two, to be disposed after the writer; or <see langword="null"/>.</returns>
    private static JsonWhitespaceWriter? CreateWriter(PipeWriter output, SecsWriteOptions options, out Utf8JsonWriter writer)
    {
        var settings = new JsonWriterOptions { Indented = options.Indent };

        // Compact output has no whitespace to get wrong.
        if (!options.Indent || JsonWhitespaceWriter.IsNative(options.NewLine, options.IndentSize))
        {
#if NET9_0_OR_GREATER
            if (options.Indent)
            {
                settings.NewLine = options.NewLine;
                settings.IndentSize = options.IndentSize;
            }
#endif
            writer = new Utf8JsonWriter(output, settings);
            return null;
        }

        var whitespace = new JsonWhitespaceWriter(output, options.NewLine, options.IndentSize);
        writer = new Utf8JsonWriter(whitespace, settings);
        return whitespace;
    }

    private static void WriteNumbers<T>(Utf8JsonWriter writer, ReadOnlySpan<T> values, Action<Utf8JsonWriter, T> write)
    {
        writer.WriteStartArray();
        foreach (var value in values)
        {
            write(writer, value);
        }

        writer.WriteEndArray();
    }
}
