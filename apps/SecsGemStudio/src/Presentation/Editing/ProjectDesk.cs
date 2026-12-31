// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Texts;

namespace Barbatos.SecsGemStudio.Presentation.Editing;

/// <summary>What every part of the window edits the project with.</summary>
/// <remarks>
/// It says when the project has changed, on the thread of the window and with nothing but the latest state: an
/// agent that makes ten edits while the window draws is seen once.
/// </remarks>
public sealed class ProjectDesk : IDisposable
{
    private readonly IProjectSession _session;
    private readonly IProjectCommandBus _bus;
    private readonly IUiThread _ui;
    private readonly Notice _notice;
    private ProjectState? _shown;
    private Id<CustomerProfile>? _customer;

    /// <summary>Makes it.</summary>
    public ProjectDesk(IProjectSession session, IProjectCommandBus bus, IUiThread ui, Notice notice)
    {
        (_session, _bus, _ui, _notice) = (session, bus, ui, notice);
        _session.Changed += OnSessionChanged;
        _shown = session.Current;
    }

    /// <summary>Occurs when the project is another one, on the thread of the window.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets what the window shows, as <see cref="Customer"/> has it, or null if no project is open.</summary>
    public ProjectState? State => _shown;

    /// <summary>Gets the project that the window shows, or null.</summary>
    public SimulationProject? Project => _shown?.Project;

    /// <summary>Gets the customer as whom the window shows the project and changes it, or null for what all have.</summary>
    public CustomerProfile? Customer => _shown?.Customer;

    /// <summary>Shows the project as a customer has it.</summary>
    /// <remarks>What is changed from now on is changed for them, as far as it can be another for one of them.</remarks>
    /// <param name="customer">The customer, or null for what all have.</param>
    public void ShowAs(Id<CustomerProfile>? customer)
    {
        _customer = customer;
        Look();
    }

    /// <summary>Changes the project, or says why not.</summary>
    /// <param name="label">The key of what the change is called, for the list of steps.</param>
    /// <param name="edits">What to do, all of it or nothing.</param>
    /// <returns>Whether the project is now as the edits say.</returns>
    public bool Apply(string label, params ValueList<ProjectEdit> edits)
    {
        var result = _bus.Apply(new EditRequest(edits) { Label = label, Customer = _customer });

        if (result.Refusal is { } refusal)
        {
            _notice.Refused(refusal);
            return false;
        }

        _notice.Clear();
        return true;
    }

    /// <summary>Takes the last change back.</summary>
    public void Undo() => Step(_bus.Undo());

    /// <summary>Does again what was taken back.</summary>
    public void Redo() => Step(_bus.Redo());

    /// <summary>Makes an identifier out of a name.</summary>
    /// <param name="name">What it is to remind of.</param>
    /// <param name="isTaken">Whether there is one already.</param>
    /// <typeparam name="TOwner">Whose it is.</typeparam>
    public static Id<TOwner> NextId<TOwner>(string name, Func<Id<TOwner>, bool> isTaken)
    {
        var plain = Plain(name);

        for (var number = 1; ; number++)
        {
            if (Id<TOwner>.TryParse(number == 1 ? plain : $"{plain}-{number}", out var id) && !isTaken(id))
            {
                return id;
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _session.Changed -= OnSessionChanged;

    /// <summary>Leaves small letters and digits: "Máy khắc 01" becomes "may-khac-01".</summary>
    private static string Plain(string name)
    {
        var plain = new StringBuilder();

        foreach (var letter in Folding.Fold(name))
        {
            if (char.IsAsciiLetterOrDigit(letter))
            {
                plain.Append(letter);
            }
            else if (plain is { Length: > 0 } && plain[^1] != '-')
            {
                plain.Append('-');
            }
        }

        // Room for a number behind it.
        var text = plain.ToString(0, Math.Min(plain.Length, Id<SimulationProject>.MaxLength - 8)).Trim('-');
        return text.Length == 0 ? "new" : text;
    }

    private void Step(EditResult result)
    {
        if (result.Refusal is { } refusal)
        {
            _notice.Refused(refusal);
        }
        else
        {
            _notice.Clear();
        }
    }

    private void OnSessionChanged(object? sender, ProjectChangedEventArgs e) => _ = _ui.InvokeAsync(Look);

    private void Look()
    {
        var current = _session.Current;

        // Another project has other customers, whatever they are called. And one may be gone.
        if (current?.Project.Id != _shown?.Project.Id || (_customer is { } known && current?.Project.FindCustomer(known) is null))
        {
            _customer = null;
        }

        var shown = _customer is { } customer ? current?.For(customer) : current;

        if (_shown != shown)
        {
            _shown = shown;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
