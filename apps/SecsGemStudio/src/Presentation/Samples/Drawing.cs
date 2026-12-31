// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Presentation.Samples;

/// <summary>What the samples are drawn with. A step has a column and a row here, and nobody counts points.</summary>
internal static class Drawing
{
    private const double Column = 290;
    private const double Row = 320;

    /// <summary>Makes a step.</summary>
    public static Node Step(double column, double row, string id, string type, string comment = "", params ReadOnlySpan<(string Name, ParameterValue Value)> fields)
    {
        List<Field> values = [];

        foreach (var (name, value) in fields)
        {
            values.Add(new Field(name, value));
        }

        return new Node { Id = new(id), Type = type, Parameters = [.. values], Comment = comment, Position = new CanvasPoint(column * Column, row * Row) };
    }

    /// <summary>Says which machine steps are about. Those that are about none stay as they are.</summary>
    public static ValueList<Node> On(string machine, params ReadOnlySpan<Node> steps)
    {
        List<Node> nodes = [];

        foreach (var step in steps)
        {
            nodes.Add(StandardNodes.Catalog.Find(step.Type)?.NeedsEndpoint == true ? step with { Endpoint = new Id<Endpoint>(machine) } : step);
        }

        return [.. nodes];
    }

    /// <summary>Joins steps, each time an output to an input: "start.next", "connect.in".</summary>
    public static Edge Join(string from, string to)
    {
        return new Edge(Port(from), Port(to));

        static PortRef Port(string text)
        {
            var dot = text.IndexOf('.', StringComparison.Ordinal);
            return new PortRef(new(text[..dot]), text[(dot + 1)..]);
        }
    }

    /// <summary>Draws a frame around steps.</summary>
    /// <param name="id">What names it.</param>
    /// <param name="colour">Its colour: blue for what the host does, orange for what a machine does, as their steps have it.</param>
    /// <param name="title">Its title.</param>
    /// <param name="nodes">The steps.</param>
    public static NodeGroup Frame(string id, CanvasColour colour, string title, params ReadOnlySpan<string> nodes)
    {
        List<Id<Node>> inside = [];

        foreach (var node in nodes)
        {
            inside.Add(new(node));
        }

        return new NodeGroup { Id = new(id), Title = title, Colour = colour, Nodes = [.. inside] };
    }

    /// <summary>Puts a note beside the steps.</summary>
    public static Note Paper(double column, double row, string id, string text)
        => new() { Id = new(id), Text = text, Width = 260, Position = new CanvasPoint(column * Column, row * Row) };

    public static ListValue List(params ReadOnlySpan<ParameterValue> items) => new([.. items]);

    public static GroupValue Group((string Name, ParameterValue Value) one, (string Name, ParameterValue Value) other)
        => new([new Field(one.Name, one.Value), new Field(other.Name, other.Value)]);

    /// <summary>Joins a host to a machine with a cable that takes a moment, so that a message is seen on its way.</summary>
    public static Link Cable(string host, string machine) => new()
    {
        Id = new($"{host}-{machine}"),
        Host = new LinkEnd { Endpoint = new(host), DeviceId = 1, Mode = ConnectionMode.Active },
        Equipment = new LinkEnd { Endpoint = new(machine), DeviceId = 1, Mode = ConnectionMode.Passive },
        Delay = TimeSpan.FromMilliseconds(20),
    };
}
