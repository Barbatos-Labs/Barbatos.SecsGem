// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds control jobs - SEMI E94 - to a connection built by <c>AddSecsGem</c>.</summary>
/// <remarks>
/// Two methods, one for each end. The equipment answers <c>S16F27</c>, which commands a job, and stream
/// 14, which creates, reads and deletes one.
/// </remarks>
public static class ControlJobServiceCollectionExtensions
{
    /// <summary>Adds the equipment side: the manager, the command it answers, and the job as an object.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="configure">Queues the jobs a machine starts life with, and anything else to set up first.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Registers <see cref="ControlJobManager"/>, <see cref="ControlJobEquipment"/>,
    /// <see cref="ControlJobObjectProvider"/> as an
    /// <see cref="Barbatos.SecsGem.Objects.IObjectProvider"/>, a handler for
    /// <see cref="ControlJobEquipment.HandledMessages"/> and those of object services.
    /// </para>
    /// <para>
    /// Unlike E87's ports and E90's locations, <paramref name="configure"/> usually leaves the
    /// manager empty: a control job is a host's instruction, not the machine's furniture, and it
    /// arrives as an S14F5. Pre-queueing one is for a machine that keeps its queue across a restart.
    /// </para>
    /// <para>
    /// This composes with <c>AddCarrierEquipment</c> and <c>AddSubstrateTracking</c>: a machine
    /// that does E87, E90 and E94 calls all three, and stream 14 answers for carriers, load ports,
    /// substrates, substrate locations and control jobs together.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddControlJobs(
        this ISecsGemBuilder builder,
        Action<ControlJobManager>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton(_ =>
        {
            var manager = new ControlJobManager();

            configure?.Invoke(manager);

            return manager;
        });

        builder.Services.TryAddSingleton(services => new ControlJobEquipment(
            services.GetRequiredService<ControlJobManager>(),
            services.GetService<ILogger<ControlJobEquipment>>()));

        builder.DeclareOnce(ControlJobEquipment.HandledMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<ControlJobEquipment>().HandleAsync(transaction, token));

        return builder.AddObjectProvider<ControlJobObjectProvider>();
    }

    /// <summary>Adds the host side: <see cref="ControlJobHost"/>, and object services with no objects.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddControlJobHost(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton(services => new ControlJobHost(services.GetRequiredService<HsmsConnection>()));

        return builder.AddObjectServices();
    }
}
