// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Inspector;

/// <summary>A number with a name that somebody can type.</summary>
public sealed partial class NumberField(string name, string help, Action<NumberField> changed) : ObservableObject
{
    /// <summary>Gets what it is called. Timers have the names of the standard, so it is not always translated.</summary>
    public string Name => name;

    /// <summary>Gets what it is for.</summary>
    public string Help => help;

    /// <summary>Gets or sets what it says.</summary>
    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    /// <summary>Gets a value indicating whether that is no number.</summary>
    [ObservableProperty]
    public partial bool IsWrong { get; private set; }

    internal decimal? Number => ValueInput.TryNumber(Text, out var number) ? number : null;

    partial void OnTextChanged(string value)
    {
        IsWrong = Number is null;
        changed(this);
    }
}

/// <summary>A link: who dials, the device ids, the timers and how long a frame takes.</summary>
public sealed partial class LinkPage : InspectorPage
{
    private readonly Id<Link> _id;
    private readonly ProjectDesk _desk;
    private readonly ISelection _selection;
    private readonly IStudioTexts _texts;
    private readonly List<(NumberField Field, Func<Link, decimal> Read, Func<Link, decimal, Link> Write)> _fields = [];
    private bool _isShowing;

    /// <summary>Makes it.</summary>
    public LinkPage(Id<Link> id, ProjectDesk desk, ISelection selection, IStudioTexts texts)
    {
        (_id, _desk, _selection, _texts) = (id, desk, selection, texts);

        Add(DeviceIds, "HOST", "link.device-id", link => link.Host.DeviceId, (link, number) => link with { Host = link.Host with { DeviceId = Whole(number) } });
        Add(DeviceIds, texts["link.machine"], "link.device-id", link => link.Equipment.DeviceId, (link, number) => link with { Equipment = link.Equipment with { DeviceId = Whole(number) } });
        Add(Timers, "T3", "link.t3", link => Seconds(link.Timers.T3), (link, number) => link with { Timers = link.Timers with { T3 = Span(number) } });
        Add(Timers, "T5", "link.t5", link => Seconds(link.Timers.T5), (link, number) => link with { Timers = link.Timers with { T5 = Span(number) } });
        Add(Timers, "T6", "link.t6", link => Seconds(link.Timers.T6), (link, number) => link with { Timers = link.Timers with { T6 = Span(number) } });
        Add(Timers, "T7", "link.t7", link => Seconds(link.Timers.T7), (link, number) => link with { Timers = link.Timers with { T7 = Span(number) } });
        Add(Timers, "T8", "link.t8", link => Seconds(link.Timers.T8), (link, number) => link with { Timers = link.Timers with { T8 = Span(number) } });
        Add(Timers, "Linktest", "link.linktest", link => Seconds(link.Timers.LinkTest), (link, number) => link with { Timers = link.Timers with { LinkTest = Span(number) } });
        Add(Delays, texts["link.delay"], "link.delay-help", link => (decimal)link.Delay.Ticks / TimeSpan.TicksPerMillisecond, (link, number) => link with { Delay = Span(number / 1000) });
    }

    /// <summary>Puts a link on TCP, or back into memory.</summary>
    /// <remarks>
    /// At first it goes to this computer, and to the port that E37 is most often at. How long a frame takes there is for
    /// the network to say, so what somebody has set for the cable goes.
    /// </remarks>
    internal static Link Over(Link link, bool isTcp) => isTcp
        ? link with { Transport = new TcpTransport { Address = "127.0.0.1", Port = 5000 }, Delay = TimeSpan.Zero }
        : link with { Transport = new InMemoryTransport() };

    /// <summary>Gets the names of its two ends.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = string.Empty;

    /// <summary>Gets the device ids.</summary>
    public IList<NumberField> DeviceIds { get; } = [];

    /// <summary>Gets the timers, in seconds.</summary>
    public IList<NumberField> Timers { get; } = [];

    /// <summary>Gets how long a frame takes, in milliseconds.</summary>
    public IList<NumberField> Delays { get; } = [];

    /// <summary>Gets or sets a value indicating whether the host dials and the machine listens.</summary>
    [ObservableProperty]
    public partial bool IsHostActive { get; set; }

    /// <summary>Gets or sets a value indicating whether it goes over TCP, and is no cable in memory.</summary>
    [ObservableProperty]
    public partial bool IsTcp { get; set; }

    /// <summary>Gets or sets the address of whoever listens.</summary>
    [ObservableProperty]
    public partial string Address { get; set; } = string.Empty;

    /// <summary>Gets the port, if it goes over TCP.</summary>
    [ObservableProperty]
    public partial NumberField? Port { get; private set; }

    internal override bool Refresh(SimulationProject project)
    {
        if (project.FindLink(_id) is not { } link)
        {
            return false;
        }

        _isShowing = true;
        Title = $"{NameOf(link.Host)} – {NameOf(link.Equipment)}";
        IsHostActive = link.Host.Mode == ConnectionMode.Active;
        IsTcp = link.IsOutside;

        if (link.Transport is TcpTransport place)
        {
            Address = place.Address;
            Port ??= new NumberField(_texts["link.port"], _texts["link.port-help"], OnPortTyped);

            if (Port.Number != place.Port)
            {
                Port.Text = $"{place.Port}";
            }
        }

        foreach (var (field, read, _) in _fields)
        {
            // "5.0" is what somebody has typed for 5, and it stays while they go on.
            if (field.Number != read(link))
            {
                field.Text = ValueInput.Write(read(link));
            }
        }

        _isShowing = false;
        return true;

        string NameOf(LinkEnd end) => project.FindEndpoint(end.Endpoint)?.Name ?? end.Endpoint.Value;
    }

    private static decimal Seconds(TimeSpan time) => (decimal)time.Ticks / TimeSpan.TicksPerSecond;

    /// <summary>A number that no timer can have becomes the nearest, and the check says what is wrong with it.</summary>
    private static TimeSpan Span(decimal seconds) => TimeSpan.FromTicks((long)(Math.Clamp(seconds, -1_000_000m, 1_000_000m) * TimeSpan.TicksPerSecond));

    private static ushort Whole(decimal number) => (ushort)Math.Clamp(number, ushort.MinValue, ushort.MaxValue);

    private void Add(IList<NumberField> list, string name, string help, Func<Link, decimal> read, Func<Link, decimal, Link> write)
    {
        var field = new NumberField(name, _texts[help], OnFieldChanged);
        list.Add(field);
        _fields.Add((field, read, write));
    }

    private void OnFieldChanged(NumberField field)
    {
        if (field.Number is { } number)
        {
            Change(link => _fields.Find(candidate => candidate.Field == field).Write(link, number));
        }
    }

    partial void OnIsHostActiveChanged(bool value) => Change(link => link with
    {
        Host = link.Host with { Mode = value ? ConnectionMode.Active : ConnectionMode.Passive },
        Equipment = link.Equipment with { Mode = value ? ConnectionMode.Passive : ConnectionMode.Active },
    });

    partial void OnIsTcpChanged(bool value) => Change(link => Over(link, value));

    partial void OnAddressChanged(string value) => Change(link => link.Transport is TcpTransport place ? link with { Transport = place with { Address = (value ?? string.Empty).Trim() } } : link);

    private void OnPortTyped(NumberField field)
    {
        if (field.Number is { } number)
        {
            Change(link => link.Transport is TcpTransport place ? link with { Transport = place with { Port = Whole(number) } } : link);
        }
    }

    [RelayCommand]
    private void Remove()
    {
        if (_desk.Apply("edit.remove-link", new RemoveLink(_id)))
        {
            _selection.Select(null);
        }
    }

    private void Change(Func<Link, Link> change)
    {
        if (!_isShowing && _desk.Project?.FindLink(_id) is { } link)
        {
            _desk.Apply("edit.link", new ChangeLink(change(link)));
        }
    }
}
