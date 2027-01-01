// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.i18n.DependencyInjection;
using Barbatos.i18n.Json;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Agents;
using Barbatos.SecsGemStudio.Presentation.Arranging;
using Barbatos.SecsGemStudio.Presentation.Customers;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Finding;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Issues;
using Barbatos.SecsGemStudio.Presentation.Machines;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.SecsGemStudio.Presentation.Messages;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Presentation.Projects;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Presentation.Updating;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Barbatos.SecsGemStudio.Presentation;

/// <summary>Registers what the window does.</summary>
public static class PresentationServiceCollectionExtensions
{
    private static readonly string[] Files = ["Shell", "Graph", "Nodes", "Diagnostics", "Guides", "Finding", "Production", "Samples"];

    /// <summary>Gets the languages that Studio speaks, the first for whoever has none of them.</summary>
    public static IReadOnlyList<string> Cultures { get; } = ["en-US", "vi-VN"];

    /// <summary>Adds the view models and their texts.</summary>
    /// <remarks>It needs an <see cref="IUiThread"/>, an <see cref="IStudioDialogs"/>, an <see cref="IStudioSettings"/>, an <see cref="IStudioClipboard"/>, an <see cref="IStudioHelp"/>, an <see cref="IStudioInstaller"/> and an <see cref="IStudioReleases"/> of whoever has a window, and the door for agents.</remarks>
    /// <param name="services">Where they go.</param>
    /// <param name="culture">The language to begin with, such as "vi-VN", or null for that of the computer.</param>
    public static IServiceCollection AddStudioPresentation(this IServiceCollection services, string? culture = null)
    {
        services.AddStringLocalizer(builder =>
        {
            foreach (var name in Cultures)
            {
                foreach (var file in Files)
                {
                    builder.FromJson(typeof(PresentationServiceCollectionExtensions).Assembly, $"Locales.{file}-{name}.json", new CultureInfo(name));
                }
            }

            builder.SetCulture(new CultureInfo(Known(culture) ?? Known(CultureInfo.CurrentUICulture.Name) ?? Cultures[0]));
        });

        services.TryAddSingleton<IStudioTexts, StudioTexts>();
        services.TryAddSingleton<ISelection, Selection>();
        services.TryAddSingleton<StudioPages>();
        services.TryAddSingleton<Notice>();
        services.TryAddSingleton<ProjectDesk>();
        services.TryAddSingleton<RunFeed>();
        services.TryAddSingleton<FollowedLot>();
        services.TryAddSingleton<StepOffers>();
        services.TryAddSingleton<ScenarioGraphViewModel>();
        services.TryAddSingleton<PaletteViewModel>();
        services.TryAddSingleton<FloorViewModel>();
        services.TryAddSingleton<IssuesViewModel>();
        services.TryAddSingleton<IPackageExport, PackageExport>();
        services.TryAddSingleton<CustomersViewModel>();
        services.TryAddSingleton<InspectorViewModel>();
        services.TryAddSingleton<MachineViewModel>();
        services.TryAddSingleton<ProjectTreeViewModel>();
        services.TryAddSingleton<TraceViewModel>();
        services.TryAddSingleton<RunViewModel>();
        services.TryAddSingleton<ProductionViewModel>();
        services.TryAddSingleton<LotsViewModel>();
        services.TryAddSingleton<OutsideViewModel>();
        services.TryAddSingleton<MessagesViewModel>();
        services.TryAddSingleton<GuideViewModel>();
        services.TryAddSingleton<HelpViewModel>();
        services.TryAddSingleton<ManualReader>();
        services.TryAddSingleton<VersionsViewModel>();
        services.TryAddSingleton<ShellViewModel>();
        services.TryAddSingleton<PanelsViewModel>();
        services.TryAddSingleton<AgentsViewModel>();
        services.TryAddSingleton<Deeds>();
        services.TryAddSingleton<KeysViewModel>();
        services.TryAddSingleton<DrawingFinds>();
        services.TryAddSingleton<FinderViewModel>();

        // In this order somebody reads what fits equally well.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IFindSource, CommandFinds>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IFindSource, ProjectFinds>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IFindSource, CatalogueFinds>());
        services.TryAddSingleton<CanvasMenu>();
        services.TryAddSingleton<ProjectMenu>();
        services.TryAddSingleton<FloorMenu>();
        services.TryAddSingleton<TraceMenu>();
        services.TryAddSingleton<MessagesMenu>();
        services.TryAddSingleton<MachineMenu>();
        services.TryAddSingleton<ProductionMenu>();
        services.TryAddSingleton<LotsMenu>();
        services.TryAddSingleton<IssuesMenu>();
        services.TryAddSingleton<PaletteMenu>();
        services.TryAddSingleton<ViewMenu>();
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }

    /// <summary>Finds the language itself, or the one that is spoken elsewhere: "en-GB" reads "en-US".</summary>
    private static string? Known(string? culture)
        => Cultures.FirstOrDefault(name => string.Equals(name, culture, StringComparison.OrdinalIgnoreCase))
            ?? Cultures.FirstOrDefault(name => culture?.StartsWith(name[..2], StringComparison.OrdinalIgnoreCase) == true);
}
