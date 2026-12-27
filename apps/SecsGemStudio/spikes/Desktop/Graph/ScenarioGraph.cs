// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Barbatos.SecsGemStudio.Spikes.Desktop.Graph;

/// <summary>What goes through a port. Two ports of different types are never joined.</summary>
internal enum PortType
{
    Flow,
    Endpoint,
    Message,
    Item,
    Value,
}

internal abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (!EqualityComparer<T>.Default.Equals(field, value))
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}

internal sealed class Port(GraphNode node, string name, PortType type, bool isInput) : Observable
{
    private static readonly Dictionary<PortType, Brush> Paints = new()
    {
        [PortType.Flow] = Paint(230, 230, 230),
        [PortType.Endpoint] = Paint(155, 110, 230),
        [PortType.Message] = Paint(70, 150, 240),
        [PortType.Item] = Paint(60, 190, 130),
        [PortType.Value] = Paint(240, 170, 50),
    };

    private Point _anchor;
    private bool _isConnected;

    public GraphNode Node => node;

    public string Name => name;

    public PortType Type => type;

    public bool IsInput => isInput;

    public Brush Colour => Paints[type];

    public Point Anchor
    {
        get => _anchor;
        set => Set(ref _anchor, value);
    }

    public bool IsConnected
    {
        get => _isConnected;
        set => Set(ref _isConnected, value);
    }

    private static SolidColorBrush Paint(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}

internal sealed class GraphNode : Observable
{
    private Point _location;

    public GraphNode(string title, Point location, (string Name, PortType Type)[] inputs, (string Name, PortType Type)[] outputs)
    {
        Title = title;
        _location = location;
        Inputs = [.. inputs.Select(port => new Port(this, port.Name, port.Type, isInput: true))];
        Outputs = [.. outputs.Select(port => new Port(this, port.Name, port.Type, isInput: false))];
    }

    public string Title { get; }

    public IReadOnlyList<Port> Inputs { get; }

    public IReadOnlyList<Port> Outputs { get; }

    public Point Location
    {
        get => _location;
        set => Set(ref _location, value);
    }
}

internal sealed record Edge(Port Source, Port Target);

/// <summary>The line somebody is drawing, and whether it may end where the pointer is.</summary>
internal sealed class PendingEdge(ScenarioGraph graph) : Observable
{
    private Port? _source;
    private object? _over;
    private string? _refusal;

    public Port? Source
    {
        get => _source;
        set => Set(ref _source, value);
    }

    /// <summary>Gets or sets what the pointer is over. Nodify writes it.</summary>
    public object? Over
    {
        get => _over;
        set
        {
            Set(ref _over, value);
            Refusal = value is Port port && Source is { } source && port != source ? graph.WhyNot(source, port) : null;
        }
    }

    public string? Refusal
    {
        get => _refusal;
        private set => Set(ref _refusal, value);
    }
}

internal sealed class ScenarioGraph
{
    private static readonly (string Title, (string, PortType)[] Inputs, (string, PortType)[] Outputs)[] Kinds =
    [
        ("Connect", [("in", PortType.Flow), ("link", PortType.Endpoint)], [("selected", PortType.Flow), ("failed", PortType.Flow)]),
        ("S1F13 Establish", [("in", PortType.Flow), ("link", PortType.Endpoint)], [("accepted", PortType.Flow), ("denied", PortType.Flow), ("reply", PortType.Message)]),
        ("S2F41 Host command", [("in", PortType.Flow), ("link", PortType.Endpoint), ("LOTID", PortType.Value)], [("done", PortType.Flow), ("refused", PortType.Flow), ("reply", PortType.Message)]),
        ("Wait for S6F11", [("in", PortType.Flow), ("link", PortType.Endpoint)], [("arrived", PortType.Flow), ("timeout", PortType.Flow), ("report", PortType.Message)]),
        ("Body of", [("message", PortType.Message)], [("item", PortType.Item)]),
        ("Item at", [("item", PortType.Item)], [("item", PortType.Item), ("value", PortType.Value)]),
        ("If", [("in", PortType.Flow), ("value", PortType.Value)], [("true", PortType.Flow), ("false", PortType.Flow)]),
        ("Equipment", [], [("link", PortType.Endpoint)]),
    ];

    private readonly RelayCommand _connect;

    public ScenarioGraph()
    {
        Pending = new PendingEdge(this);
        _connect = new RelayCommand(parameter =>
        {
            // Nodify 7.3 documents a Tuple here and passes a ValueTuple. This reads either. The second is
            // null over empty space.
            if (parameter is (Port source, Port target))
            {
                TryConnect(source, target);
            }
        });
        Disconnect = new RelayCommand(parameter =>
        {
            if (parameter is Port port)
            {
                foreach (var edge in Edges.Where(edge => edge.Source == port || edge.Target == port).ToList())
                {
                    Remove(edge);
                }
            }
        });
    }

    public ObservableCollection<GraphNode> Nodes { get; } = [];

    public ObservableCollection<Edge> Edges { get; } = [];

    public PendingEdge Pending { get; }

    public ICommand Connect => _connect;

    public ICommand Disconnect { get; }

    /// <summary>Gets why the last attempt was refused.</summary>
    public string? LastRefusal { get; private set; }

    /// <summary>Says why two ports cannot be joined, or nothing if they can.</summary>
    public string? WhyNot(Port one, Port other)
    {
        if (one.IsInput == other.IsInput)
        {
            return one.IsInput ? "both are inputs" : "both are outputs";
        }

        if (one.Node == other.Node)
        {
            return "a node is not joined to itself";
        }

        if (one.Type != other.Type)
        {
            return $"{one.Type} does not go into {other.Type}";
        }

        // One way on from a step, and one source for a value. The other ends take as many as come.
        var single = one.Type == PortType.Flow == one.IsInput ? other : one;
        return single.IsConnected ? $"{single.Name} is joined already" : null;
    }

    public bool TryConnect(Port one, Port other)
    {
        LastRefusal = WhyNot(one, other);

        if (LastRefusal is not null)
        {
            return false;
        }

        Edges.Add(one.IsInput ? new Edge(other, one) : new Edge(one, other));
        one.IsConnected = other.IsConnected = true;
        return true;
    }

    public GraphNode Add(int kind, Point location)
    {
        var (title, inputs, outputs) = Kinds[kind % Kinds.Length];
        var node = new GraphNode(title, location, inputs, outputs);
        Nodes.Add(node);
        return node;
    }

    /// <summary>Makes a graph of a size, joined wherever the types allow it.</summary>
    public void Fill(int count)
    {
        for (var n = 0; n < count; n++)
        {
            Add(n, new Point(n % 20 * 230, (n / 20 * 210) + (n % 2 * 40)));
        }

        foreach (var (node, n) in Nodes.Select((node, n) => (node, n)).ToList())
        {
            foreach (var input in node.Inputs)
            {
                var source = Enumerable.Range(1, 9)
                    .Where(back => n - back >= 0)
                    .SelectMany(back => Nodes[n - back].Outputs)
                    .FirstOrDefault(output => WhyNot(output, input) is null);

                if (source is not null)
                {
                    TryConnect(source, input);
                }
            }
        }
    }

    private void Remove(Edge edge)
    {
        Edges.Remove(edge);
        edge.Source.IsConnected = Edges.Any(other => other.Source == edge.Source);
        edge.Target.IsConnected = Edges.Any(other => other.Target == edge.Target);
    }

    private sealed class RelayCommand(Action<object?> execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => execute(parameter);
    }
}
