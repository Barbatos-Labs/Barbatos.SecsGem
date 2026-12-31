// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using System.Text.Json;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Serialization.Json;
using Barbatos.SecsGem.Serialization.Sml;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.SecsGem.Messages;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem;

/// <summary>Makes something that a person can read of a frame, when somebody looks at it.</summary>
internal sealed class FrameReader : IFrameReader
{
    public string? NameOf(FrameSent frame)
        => frame.Kind == FrameKind.Data && SecsCatalog.TryGetMessage(frame.Stream, frame.Function, out var message) ? message?.Name : null;

    public string ToSml(FrameSent frame)
    {
        if (frame.Kind != FrameKind.Data)
        {
            return string.Empty;
        }

        try
        {
            using var message = new SecsMessage(frame.Stream, frame.Function, frame.ReplyExpected) { Item = Bodies.Read(frame) };
            return message.ToSml().TrimEnd();
        }
        catch (SecsDecodeException exception)
        {
            // Bytes that are not SECS-II are what somebody looks for here, so they are shown as they are.
            var text = new StringBuilder(exception.Message);

            foreach (var line in frame.Bytes.ToArray().Chunk(16))
            {
                text.AppendLine().Append(Convert.ToHexString(line));
            }

            return text.ToString();
        }
    }

    public string ToJson(FrameSent frame)
    {
        if (frame.Kind != FrameKind.Data)
        {
            return string.Empty;
        }

        try
        {
            using var message = new SecsMessage(frame.Stream, frame.Function, frame.ReplyExpected) { Item = Bodies.Read(frame) };
            using var text = new MemoryStream();

            using (var writer = new Utf8JsonWriter(text, new JsonWriterOptions { Indented = true }))
            {
                JsonFormatWriter.WriteMessage(writer, message);
            }

            return Encoding.UTF8.GetString(text.ToArray());
        }
        catch (SecsDecodeException)
        {
            // JSON has no way to say what these bytes are, and SML shows them.
            return string.Empty;
        }
    }

    public ParameterValue? SubjectOf(FrameSent frame)
    {
        int? place = (frame.Stream, frame.Function) switch
        {
            (6, 11) or (5, 1) => 1,
            (2, 41) => 0,
            _ => null,
        };

        if (place is not { } at)
        {
            return null;
        }

        try
        {
            using var body = Bodies.Read(frame);

            return body is null || Items.At(body, [at]) is not { } item ? null
                : frame.Stream == 2 ? Items.ToValue(item) as TextValue
                : Items.ToId(item) is { } id ? new NumberValue(id) : null;
        }
        catch (SecsDecodeException)
        {
            // Nobody can tell what it was about, and it is shown as it is.
            return null;
        }
    }
}
