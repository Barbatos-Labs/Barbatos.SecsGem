// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.Globalization;
using Barbatos.SecsGemStudio.Mcp;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Agents;

/// <summary>What the agents may do, in the words of the window.</summary>
/// <param name="Access">What.</param>
/// <param name="Text">How it is called.</param>
public sealed record AccessChoice(AgentAccess Access, string Text)
{
    /// <inheritdoc/>
    public override string ToString() => Text;
}

/// <summary>Something that an agent did.</summary>
/// <param name="Number">Counts them.</param>
/// <param name="Time">When, on the clock of the computer.</param>
/// <param name="Agent">Who.</param>
/// <param name="Tool">With what.</param>
/// <param name="Detail">What of.</param>
/// <param name="IsRefused">Whether nothing came of it.</param>
public sealed record AgentCallRow(long Number, string Time, string Agent, string Tool, string Detail, bool IsRefused);

/// <summary>The agents: whether they can come in, what they may do and what they did.</summary>
public sealed partial class AgentsViewModel : ObservableObject, IDisposable
{
    private readonly IAgentHost _host;
    private readonly IUiThread _ui;
    private readonly IStudioTexts _texts;
    private readonly IStudioSettings _settings;
    private readonly TimeProvider _time;

    /// <summary>Makes it, and lets nobody in yet.</summary>
    public AgentsViewModel(IAgentHost host, IUiThread ui, IStudioTexts texts, IStudioSettings settings, TimeProvider time)
    {
        (_host, _ui, _texts, _settings, _time) = (host, ui, texts, settings, time);

        // What a person has chosen holds before the first agent is there.
        if (Enum.TryParse<AgentAccess>(settings.AgentAccess, out var access) && Enum.IsDefined(access))
        {
            _host.Access = access;
        }

        _host.Changed += OnHostChanged;
        _texts.Changed += OnLanguageChanged;
        ShowChoices();
        Show();
    }

    /// <summary>Gets what the agents can be allowed.</summary>
    public ObservableCollection<AccessChoice> Choices { get; } = [];

    /// <summary>Gets what they did, the latest first.</summary>
    public ObservableCollection<AgentCallRow> Calls { get; } = [];

    /// <summary>Gets or sets what they may do.</summary>
    [ObservableProperty]
    public partial AccessChoice? Choice { get; set; }

    /// <summary>Gets who is there, or why nobody can be.</summary>
    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether an agent can come in.</summary>
    [ObservableProperty]
    public partial bool IsListening { get; private set; }

    /// <summary>Gets a value indicating whether none has asked for anything yet.</summary>
    [ObservableProperty]
    public partial bool IsQuiet { get; private set; } = true;

    /// <summary>Gets what to type once, so that Claude Code knows of this Studio.</summary>
    public string Command { get; } = $"claude mcp add secsgem-studio -- \"{Path.Combine(AppContext.BaseDirectory, "SecsGemStudio.Bridge.exe")}\"";

    /// <summary>Gets what to type so that Claude Code also knows how to work with it.</summary>
    /// <remarks>
    /// A person types it. What stands in that folder is read by every agent of theirs, so Studio puts nothing there
    /// by itself. The command takes nothing away that is there already.
    /// </remarks>
    public string SkillCommand { get; } = $"robocopy \"{Path.Combine(AppContext.BaseDirectory, "skills")}\" \"{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "skills")}\" /E";

    /// <summary>Lets the agents in.</summary>
    public void Start() => _host.Start();

    /// <inheritdoc/>
    public void Dispose()
    {
        _host.Changed -= OnHostChanged;
        _texts.Changed -= OnLanguageChanged;
    }

    partial void OnChoiceChanged(AccessChoice? value)
    {
        if (value is not null && value.Access != _host.Access)
        {
            _host.Access = value.Access;
            _settings.AgentAccess = value.Access.ToString();
        }
    }

    private void OnHostChanged(object? sender, EventArgs e) => _ = _ui.InvokeAsync(Show);

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        ShowChoices();
        Show();
    }

    private void ShowChoices()
    {
        Choice = null;
        Choices.Clear();

        foreach (var access in Enum.GetValues<AgentAccess>())
        {
            Choices.Add(new AccessChoice(access, _texts[$"agents.access.{access}"]));
        }

        Choice = Choices.First(choice => choice.Access == _host.Access);
    }

    private void Show()
    {
        var agents = _host.Agents;
        IsListening = _host.IsListening;
        Status = !IsListening ? _texts["agents.closed"]
            : agents.Count == 0 ? _texts["agents.nobody"]
            : _texts.Fill("agents.there", ("names", string.Join(", ", agents)));

        // The new ones go on top. A row does not change any more, and the list is not made anew under a pointer.
        var calls = _host.Calls;
        var last = Calls.Count == 0 ? 0 : Calls[0].Number;

        foreach (var call in calls.Where(call => call.Number > last).Reverse())
        {
            Calls.Insert(0, new AgentCallRow(
                call.Number,
                TimeZoneInfo.ConvertTime(call.At, _time.LocalTimeZone).ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                call.Agent,
                call.Tool,
                call.IsTrial ? _texts.Fill("agents.trial", ("what", call.Detail)) : call.Detail,
                call.IsRefused));
        }

        while (Calls.Count > calls.Count)
        {
            Calls.RemoveAt(Calls.Count - 1);
        }

        IsQuiet = Calls.Count == 0;
    }
}
