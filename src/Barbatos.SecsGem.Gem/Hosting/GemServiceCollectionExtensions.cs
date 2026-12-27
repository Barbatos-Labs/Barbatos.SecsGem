// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Gem;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds the GEM equipment layer to a connection built by <c>AddSecsGem</c>.</summary>
public static class GemServiceCollectionExtensions
{
    /// <summary>Adds the GEM equipment layer, with a model that needs nothing from the container.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="configureModel">Declares what this equipment publishes.</param>
    /// <param name="configuration">Binds <c>Barbatos:Gem</c> when given.</param>
    /// <param name="configure">Adjusts the options after binding.</param>
    /// <param name="runAsHostedService">Whether to run the GEM loop for the lifetime of the host.</param>
    /// <returns>The builder, for chaining.</returns>
    public static ISecsGemBuilder AddGemEquipment(
        this ISecsGemBuilder builder,
        Action<GemEquipmentModelBuilder> configureModel,
        IConfiguration? configuration = null,
        Action<GemOptions>? configure = null,
        bool runAsHostedService = true)
    {
        ArgumentNullException.ThrowIfNull(configureModel);

        return builder.AddGemEquipment(
            (model, _) => configureModel(model),
            configuration,
            configure,
            runAsHostedService);
    }

    /// <summary>Adds the GEM equipment layer, with a model built from the container.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="configureModel">Declares what this equipment publishes, with services to hand.</param>
    /// <param name="configuration">Binds <c>Barbatos:Gem</c> when given.</param>
    /// <param name="configure">Adjusts the options after binding.</param>
    /// <param name="runAsHostedService">Whether to run the GEM loop for the lifetime of the host.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// This is the overload real equipment wants. A status variable reads the machine, and the
    /// machine is a service - so the model cannot be built until the container is, and a
    /// <c>Read</c> delegate written during configuration would have nothing to read from.
    /// </para>
    /// <para>
    /// The GEM loop is registered as a hosted service by default. It is what establishes
    /// communications, so an equipment object whose loop never runs would sit in
    /// <see cref="GemCommunicationState.WaitingToRetry"/> for ever while looking perfectly
    /// configured. Pass <paramref name="runAsHostedService"/> as <see langword="false"/> only when
    /// something else drives <see cref="GemEquipment.RunAsync"/> - a test, usually.
    /// </para>
    /// <para>
    /// The connection still needs its own <c>RunAsHostedService()</c>. Two loops, two services,
    /// one job each.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemEquipment(
        this ISecsGemBuilder builder,
        Action<GemEquipmentModelBuilder, IServiceProvider> configureModel,
        IConfiguration? configuration = null,
        Action<GemOptions>? configure = null,
        bool runAsHostedService = true)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configureModel);

        var optionsBuilder = builder.Services.AddOptions<GemOptions>();

        if (configuration is not null)
        {
            optionsBuilder.Bind(configuration.GetSection(GemOptions.SectionName));
        }

        if (configure is not null)
        {
            optionsBuilder.Configure(configure);
        }

        optionsBuilder.ValidateOnStart();
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<GemOptions>, GemOptionsValidator>());

        builder.Services.TryAddSingleton(provider =>
        {
            var model = new GemEquipmentModelBuilder();
            configureModel(model, provider);
            return model.Build();
        });

        // Built by hand rather than by the activator, for the same reason the connection is: the
        // logger is optional, and an application that never called AddLogging should still get a
        // working piece of equipment.
        builder.Services.TryAddSingleton(provider => new GemEquipment(
            provider.GetRequiredService<IOptions<GemOptions>>().Value,
            provider.GetRequiredService<GemEquipmentModel>(),
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetService<ILogger<GemEquipment>>(),

            // GetService, not GetRequiredService: process programs are opt-in, and equipment that
            // does not manage them resolves null here and never declares stream 7. Order does not
            // matter - AddGemProcessPrograms may come before or after this call.
            provider.GetService<IGemProcessProgramStore>(),

            // Also GetService: spooling is opt-in the same way, and null here is what makes
            // IsSpooling false and leaves S6F23 undeclared.
            provider.GetService<IGemSpool>(),

            // The other half of stream 7, opt-in independently of the first: a formatted process
            // program is structure E5 defines where an unformatted one is a block of bytes, so
            // equipment may offer either, both, or neither.
            provider.GetService<IGemFormattedProcessProgramStore>(),

            // And the operator's terminal. Also GetService: a machine with no screen answers S9F3
            // for stream 10, which is a different thing from refusing each message with ACKC10 2.
            provider.GetService<IGemTerminal>(),

            // Service programs, opt-in like the rest. Null here leaves S2F1 to S2F11 undeclared,
            // so the connection answers S9F5 - the function, not the stream, because stream 2 is
            // understood whatever this machine does with service programs.
            provider.GetService<IGemServiceProgramStore>(),

            // Which program is for which material.
            provider.GetService<IGemProcessMatrix>(),

            // What checks a formatted program, and what the machine says one may hold.
            provider.GetService<IGemProcessProgramVerifier>(),
            provider.GetService<GemProcessCapabilities>()));

        // Every GEM message, registered as a factory - and the equipment is resolved inside the
        // handler rather than inside the factory. That distinction is the whole game.
        //
        // The cycle is real: the equipment needs the connection, the connection needs the router,
        // and the router is what these handlers are being registered into. The factory runs while
        // the router is being built, so resolving the equipment there would re-enter the
        // half-built router and recurse until the stack ran out. Resolving when a message arrives
        // costs one cached singleton lookup and happens long after the graph is complete.
        builder.DeclareOnce(GemEquipment.HandledMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<GemEquipment>().HandleAsync(transaction, token));

        if (runAsHostedService)
        {
            builder.Services.AddHostedService<GemEquipmentHostedService>();
        }

        return builder;
    }

    /// <summary>Adds the GEM host layer: the other end of a GEM conversation.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="configuration">Binds <c>Barbatos:GemHost</c> when given.</param>
    /// <param name="configure">Adjusts the options after binding.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Registers <see cref="GemHost"/> and a handler for every pair in
    /// <see cref="GemHost.HandledMessages"/> - S1F1, S1F13, S5F1, S6F11, S6F13 and stream 9.
    /// Everything else a host does, it initiates, so there is nothing more to declare and no
    /// hosted service to run: a host has its own control flow, and E30 gives the <em>equipment</em>
    /// the duty of retrying until communications are established.
    /// </para>
    /// <para>
    /// A host connection is normally the active end - <c>link.Mode = HsmsConnectionMode.Active</c> -
    /// which is the opposite of the equipment's. Nothing here enforces that; E37 allows either end
    /// to be either, and a fab occasionally needs the unusual one.
    /// </para>
    /// <para>
    /// Do not call this and <c>AddGemEquipment</c> on the same builder. Both declare S1F1 and
    /// S1F13, which the routing table refuses - and one process answering as both ends of the same
    /// link is not a thing E30 describes. Two connections in one process, as the host sample does,
    /// means two builders.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemHost(
        this ISecsGemBuilder builder,
        IConfiguration? configuration = null,
        Action<GemHostOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var optionsBuilder = builder.Services.AddOptions<GemHostOptions>();

        if (configuration is not null)
        {
            optionsBuilder.Bind(configuration.GetSection(GemHostOptions.SectionName));
        }

        if (configure is not null)
        {
            optionsBuilder.Configure(configure);
        }

        optionsBuilder.ValidateOnStart();
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<GemHostOptions>, GemHostOptionsValidator>());

        // Built by hand for the same reason the equipment is: the logger is optional, and an
        // application that never called AddLogging should still get a working host.
        builder.Services.TryAddSingleton(provider => new GemHost(
            provider.GetRequiredService<IOptions<GemHostOptions>>().Value,
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetService<ILogger<GemHost>>(),

            // Opt-in, as they are at the machine: a host that keeps no programs resolves null here and
            // never declares these messages.
            provider.GetService<IGemProcessProgramStore>(),
            provider.GetService<IGemFormattedProcessProgramStore>(),
            provider.GetService<IGemProcessMatrix>()));

        // Resolved inside the handler rather than inside the factory, the same cycle the equipment
        // registration solves the same way: the host needs the connection, the connection needs
        // the router, and the router is what this is being registered into.
        builder.DeclareOnce(GemHost.HandledMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<GemHost>().HandleAsync(transaction, token));

        return builder;
    }

    /// <summary>Has the host keep process programs, and answer a machine that asks for one.</summary>
    /// <param name="builder">The builder, which has <see cref="AddGemHost"/> before or after.</param>
    /// <param name="store">
    /// The one to use, unless the container has one already. <see langword="null"/> is a new one in
    /// memory, on the same terms.
    /// </param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// Declares <see cref="GemHost.ProcessProgramMessages"/> and S7F33. The store is the interface a
    /// machine's own programs are behind, so a <see cref="GemFileProcessProgramStore"/> does here too, and
    /// a host with programs somewhere else implements it over that.
    /// </para>
    /// <para>
    /// <see cref="AddGemProcessPrograms(ISecsGemBuilder)"/> is the machine's and not this: it declares
    /// messages for a <see cref="GemEquipment"/>, and a host has none.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemHostProcessPrograms(this ISecsGemBuilder builder, IGemProcessProgramStore? store = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton(store ?? new GemInMemoryProcessProgramStore());

        return DeclareHost(DeclareHost(builder, GemHost.ProcessProgramMessages), GemHost.SharedProcessProgramMessages);
    }

    /// <summary>Has the host keep formatted process programs, and answer a machine that asks for one.</summary>
    /// <param name="builder">The builder, which has <see cref="AddGemHost"/> before or after.</param>
    /// <param name="store">
    /// The one to use, unless the container has one already. <see langword="null"/> is a new one in
    /// memory, on the same terms.
    /// </param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Declares <see cref="GemHost.FormattedProcessProgramMessages"/> and S7F33. Independent of
    /// <see cref="AddGemHostProcessPrograms"/>.
    /// </remarks>
    public static ISecsGemBuilder AddGemHostFormattedProcessPrograms(this ISecsGemBuilder builder, IGemFormattedProcessProgramStore? store = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton(store ?? new GemInMemoryFormattedProcessProgramStore());

        return DeclareHost(DeclareHost(builder, GemHost.FormattedProcessProgramMessages), GemHost.SharedProcessProgramMessages);
    }

    /// <summary>Has the host say which program is for a lot, and answer a machine that asks.</summary>
    /// <param name="builder">The builder, which has <see cref="AddGemHost"/> before or after.</param>
    /// <param name="matrix">
    /// The one to use, unless the container has one already. <see langword="null"/> is a new one in
    /// memory, on the same terms.
    /// </param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// Declares <see cref="GemHost.ProcessMatrixMessages"/>. S7F35 asks for the program itself, which
    /// comes out of <see cref="AddGemHostProcessPrograms"/>.
    /// </para>
    /// <para>
    /// A host that works the program out when it is asked implements
    /// <see cref="IGemProcessMatrix.FindProgramAsync"/>, and
    /// <see cref="IGemProcessMatrix.ListAsync"/> if a machine may ask for all of it. No machine can call
    /// the other three.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemHostProcessMatrix(this ISecsGemBuilder builder, IGemProcessMatrix? matrix = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton(matrix ?? new GemInMemoryProcessMatrix());

        return DeclareHost(builder, GemHost.ProcessMatrixMessages);
    }

    /// <summary>Adds process program management, backed by the in-memory store.</summary>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// Enough for a simulator or equipment whose recipes are small and regenerated at start-up.
    /// Anything that must survive a restart wants its own store.
    /// </remarks>
    public static ISecsGemBuilder AddGemProcessPrograms(this ISecsGemBuilder builder)
        => builder.AddGemProcessPrograms<GemInMemoryProcessProgramStore>();

    /// <summary>Adds process program management, backed by a directory that outlives the process.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="directory">Where the records live. Created if it is not there.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="directory"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// <see cref="GemFileProcessProgramStore"/>, which adopts what is still in the directory - so a
    /// recipe a host spent a shift validating is not something to send again because the controller
    /// was upgraded. <see cref="AddGemFileSpooling"/> is the same offer for the spool.
    /// </para>
    /// <para>
    /// The directory is a required parameter where the spool's is optional and falls back to
    /// <see cref="GemOptions.SpoolDirectory"/>: spooling is a capability a machine configures, and
    /// these stores are capabilities an application opts into in code. More near-identical paths in
    /// <see cref="GemOptions"/> would be a configuration surface nobody asked for. <strong>Give each
    /// store its own directory</strong> - the records of the two program stores are an identifier and
    /// a payload apiece and only their extensions tell them apart, so sharing one directory works but
    /// the sweep of unfinished writes is directory-wide.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemFileProcessPrograms(this ISecsGemBuilder builder, string directory)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(directory);

        builder.Services.TryAddSingleton<IGemProcessProgramStore>(provider => new GemFileProcessProgramStore(
            directory,
            provider.GetService<ILogger<GemFileProcessProgramStore>>()));

        return DeclareProcessPrograms(builder);
    }

    /// <summary>Adds process program management, backed by a store of your own.</summary>
    /// <typeparam name="TStore">The store.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// This is what declares the unformatted half of stream 7 - S7F1, S7F3 and S7F5 - along with
    /// S7F17, S7F19 and S7F33, which both halves share. Equipment that
    /// does not call it answers none of those, and the connection reports S9F3 - which is the
    /// honest answer rather than an acknowledgement code meaning "no". For the structured half, see
    /// <see cref="AddGemFormattedProcessPrograms(ISecsGemBuilder)"/>.
    /// </para>
    /// <para>
    /// Calling it twice is harmless: its set goes in through the builder's <c>DeclareOnce</c>,
    /// which declares a capability's messages once however many times it is asked for.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemProcessPrograms<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TStore>(
        this ISecsGemBuilder builder)
        where TStore : class, IGemProcessProgramStore
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IGemProcessProgramStore, TStore>();
        return DeclareProcessPrograms(builder);
    }

    /// <summary>Adds process program management, backed by a store you have already built.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="store">The store.</param>
    /// <returns>The builder, for chaining.</returns>
    public static ISecsGemBuilder AddGemProcessPrograms(this ISecsGemBuilder builder, IGemProcessProgramStore store)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(store);

        builder.Services.TryAddSingleton(store);
        return DeclareProcessPrograms(builder);
    }

    /// <summary>Adds formatted process program management, backed by the in-memory store.</summary>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// The structured half of stream 7: S7F23 and S7F25, where a process program is a PPID, the
    /// MDLN and SOFTREV it was written for, and a list of CCODE commands rather than a block of
    /// bytes. Independent of <see cref="AddGemProcessPrograms(ISecsGemBuilder)"/> - equipment may
    /// offer either half, both, or neither.
    /// </para>
    /// <para>
    /// S7F17, S7F19 and S7F33 come with either half, since deleting a program, listing what is there
    /// and asking whether one is available are not per-format. With both halves they cover both
    /// stores: a formatted program appears in S7F20 beside the unformatted ones.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemFormattedProcessPrograms(this ISecsGemBuilder builder)
        => builder.AddGemFormattedProcessPrograms<GemInMemoryFormattedProcessProgramStore>();

    /// <summary>Adds formatted process program management, backed by a directory that outlives the process.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="directory">Where the records live. Created if it is not there.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="directory"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <see cref="GemFileFormattedProcessProgramStore"/>, which writes each program down as the body
    /// S7F23 carries rather than as a second format invented for a disk. Its own directory, for the
    /// reason <see cref="AddGemFileProcessPrograms"/> gives.
    /// </remarks>
    public static ISecsGemBuilder AddGemFileFormattedProcessPrograms(
        this ISecsGemBuilder builder,
        string directory)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(directory);

        builder.Services.TryAddSingleton<IGemFormattedProcessProgramStore>(
            provider => new GemFileFormattedProcessProgramStore(
                directory,
                provider.GetService<ILogger<GemFileFormattedProcessProgramStore>>()));

        return DeclareFormattedProcessPrograms(builder);
    }

    /// <summary>Adds formatted process program management, backed by a store of your own.</summary>
    /// <typeparam name="TStore">The store.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// Calling it twice is harmless: its set goes in through the builder's <c>DeclareOnce</c>,
    /// which declares a capability's messages once however many times it is asked for.
    /// </remarks>
    public static ISecsGemBuilder AddGemFormattedProcessPrograms<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TStore>(
        this ISecsGemBuilder builder)
        where TStore : class, IGemFormattedProcessProgramStore
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IGemFormattedProcessProgramStore, TStore>();
        return DeclareFormattedProcessPrograms(builder);
    }

    /// <summary>Adds formatted process program management, backed by a store you have already built.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="store">The store.</param>
    /// <returns>The builder, for chaining.</returns>
    public static ISecsGemBuilder AddGemFormattedProcessPrograms(
        this ISecsGemBuilder builder,
        IGemFormattedProcessProgramStore store)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(store);

        builder.Services.TryAddSingleton(store);
        return DeclareFormattedProcessPrograms(builder);
    }

    /// <summary>Says what the machine takes in a formatted process program, and checks programs against it.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="capabilities">What the machine takes.</param>
    /// <param name="verify">
    /// Whether to check programs with a <see cref="GemCapabilityVerifier"/>. A verifier registered
    /// before this call is kept.
    /// </param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// It declares S7F21, and with <paramref name="verify"/> S7F31 as well. Programs that S7F23
    /// stores are then checked too, and what the check finds goes to the host in S7F27.
    /// </remarks>
    public static ISecsGemBuilder AddGemProcessCapabilities(
        this ISecsGemBuilder builder,
        GemProcessCapabilities capabilities,
        bool verify = true)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(capabilities);

        builder.Services.TryAddSingleton(capabilities);
        Declare(builder, GemEquipment.ProcessCapabilitiesMessages);

        return verify ? builder.AddGemProcessProgramVerifier(new GemCapabilityVerifier(capabilities)) : builder;
    }

    /// <summary>Has formatted process programs checked by a verifier of your own.</summary>
    /// <typeparam name="TVerifier">The verifier.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// It declares S7F31. Programs that S7F23 stores are checked too, and what the check finds goes
    /// to the host in S7F27.
    /// </remarks>
    public static ISecsGemBuilder AddGemProcessProgramVerifier<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TVerifier>(
        this ISecsGemBuilder builder)
        where TVerifier : class, IGemProcessProgramVerifier
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IGemProcessProgramVerifier, TVerifier>();
        return Declare(builder, GemEquipment.ProcessProgramVerificationMessages);
    }

    /// <summary>Has formatted process programs checked by a verifier you have already built.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="verifier">The verifier.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddGemProcessProgramVerifier(
        this ISecsGemBuilder builder,
        IGemProcessProgramVerifier verifier)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(verifier);

        builder.Services.TryAddSingleton(verifier);
        return Declare(builder, GemEquipment.ProcessProgramVerificationMessages);
    }

    /// <summary>Has the machine keep which program is for which material, in memory.</summary>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// Declares <see cref="GemEquipment.ProcessMatrixMessages"/>. S7F35 sends a program as well, so
    /// it also wants <see cref="AddGemProcessPrograms(ISecsGemBuilder)"/> or one of its kind.
    /// </remarks>
    public static ISecsGemBuilder AddGemProcessMatrix(this ISecsGemBuilder builder)
        => builder.AddGemProcessMatrix<GemInMemoryProcessMatrix>();

    /// <summary>Has the machine keep which program is for which material, in a directory.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="directory">Where the record lives. Created if it does not exist.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>As above, over <see cref="GemFileProcessMatrix"/>. Give it a directory of its own.</remarks>
    public static ISecsGemBuilder AddGemFileProcessMatrix(this ISecsGemBuilder builder, string directory)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(directory);

        builder.Services.TryAddSingleton<IGemProcessMatrix>(provider => new GemFileProcessMatrix(
            directory,
            provider.GetService<ILogger<GemFileProcessMatrix>>()));

        return Declare(builder, GemEquipment.ProcessMatrixMessages);
    }

    /// <summary>Has the machine keep which program is for which material, in a matrix of your own.</summary>
    /// <typeparam name="TMatrix">The matrix.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    public static ISecsGemBuilder AddGemProcessMatrix<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TMatrix>(
        this ISecsGemBuilder builder)
        where TMatrix : class, IGemProcessMatrix
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IGemProcessMatrix, TMatrix>();
        return Declare(builder, GemEquipment.ProcessMatrixMessages);
    }

    /// <summary>Has the machine keep which program is for which material, in a matrix you have already built.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="matrix">The matrix.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddGemProcessMatrix(this ISecsGemBuilder builder, IGemProcessMatrix matrix)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(matrix);

        builder.Services.TryAddSingleton(matrix);
        return Declare(builder, GemEquipment.ProcessMatrixMessages);
    }

    /// <summary>Adds spooling, backed by a bounded in-memory spool sized from the options.</summary>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// Uses <see cref="GemOptions.SpoolCapacity"/> and <see cref="GemOptions.SpoolOverflow"/>.
    /// Nothing here is durable: equipment that must hold reports across its own restart wants an
    /// <see cref="IGemSpool"/> over a file or a database.
    /// </remarks>
    public static ISecsGemBuilder AddGemSpooling(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IGemSpool>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<GemOptions>>().Value;
            return new GemInMemorySpool(options.SpoolCapacity, options.SpoolOverflow);
        });

        return DeclareSpooling(builder);
    }

    /// <summary>Adds spooling that survives the equipment's own restart, backed by a directory.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="directory">
    /// Where the records live. <see langword="null"/> takes <see cref="GemOptions.SpoolDirectory"/>,
    /// so the path can come from configuration.
    /// </param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Uses <see cref="GemOptions.SpoolCapacity"/> and <see cref="GemOptions.SpoolOverflow"/>, the
    /// same as the in-memory spool. The difference is where the messages are when the process comes
    /// back: <see cref="GemFileSpool"/> adopts what is still in the directory, and the equipment
    /// adopts what the spool is holding, so a host can ask for reports raised before an upgrade or
    /// a power cut.
    /// </para>
    /// <para>
    /// Throws <see cref="InvalidOperationException"/> when the spool is resolved with no directory
    /// from either source - at the first resolve rather than at the first held message, because a
    /// spool that cannot be built is a configuration fault and not a runtime one.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemFileSpooling(this ISecsGemBuilder builder, string? directory = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IGemSpool>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<GemOptions>>().Value;
            var path = directory ?? options.SpoolDirectory;

            if (string.IsNullOrWhiteSpace(path))
            {
                throw new InvalidOperationException(
                    $"{nameof(AddGemFileSpooling)} needs a directory. Pass one to the call, or set "
                    + $"{nameof(GemOptions)}.{nameof(GemOptions.SpoolDirectory)} "
                    + $"({GemOptions.SectionName}:{nameof(GemOptions.SpoolDirectory)} in configuration).");
            }

            return new GemFileSpool(
                path,
                options.SpoolCapacity,
                options.SpoolOverflow,
                provider.GetService<ILogger<GemFileSpool>>());
        });

        return DeclareSpooling(builder);
    }

    /// <summary>Adds spooling, backed by a spool of your own.</summary>
    /// <typeparam name="TSpool">The spool.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    public static ISecsGemBuilder AddGemSpooling<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TSpool>(
        this ISecsGemBuilder builder)
        where TSpool : class, IGemSpool
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IGemSpool, TSpool>();
        return DeclareSpooling(builder);
    }

    /// <summary>Adds spooling, backed by a spool you have already built.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="spool">The spool.</param>
    /// <returns>The builder, for chaining.</returns>
    public static ISecsGemBuilder AddGemSpooling(this ISecsGemBuilder builder, IGemSpool spool)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(spool);

        builder.Services.TryAddSingleton(spool);
        return DeclareSpooling(builder);
    }

    /// <summary>Adds trace data collection: S2F23, S2F61 and S2F63, and the S6F1 groups.</summary>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// The one capability here that needs nothing registered with it - a trace samples status
    /// variables the model already has - so this declares <see cref="GemEquipment.TraceMessages"/>
    /// and nothing else. Equipment that leaves it out answers S9F5 for S2F23, which is better than
    /// accepting a trace it will not run.
    /// </para>
    /// <para>
    /// Bounded by <see cref="GemOptions.MaxTraces"/> and
    /// <see cref="GemOptions.MaxTraceVariables"/>, which are what TIAACK 2 and TIAACK 1 report.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemTraces(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.DeclareOnce(GemEquipment.TraceMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<GemEquipment>().HandleAsync(transaction, token));

        return builder;
    }

    /// <summary>Adds the data reports and traces of stream 17, S6F29, and the S6F27 groups.</summary>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// The reports are the ones S2F33 defines and the links the ones S2F35 makes, so a host may use
    /// either. What this adds is a request for one at a time that says why it was refused, and a trace of
    /// whole reports that events start and end. It declares <see cref="GemEquipment.DataReportMessages"/>
    /// and needs nothing registered with it.
    /// </para>
    /// <para>
    /// Bounded by <see cref="GemOptions.MaxTraces"/>, <see cref="GemOptions.MaxTraceVariables"/>,
    /// <see cref="GemOptions.MaxTraceGroupSize"/> and <see cref="GemOptions.MinTracePeriod"/>.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemDataReports(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.DeclareOnce(GemEquipment.DataReportMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<GemEquipment>().HandleAsync(transaction, token));

        return builder;
    }

    /// <summary>Adds limits monitoring: S2F45 and S2F47.</summary>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// The host sets the limits it cares about and the equipment reports a collection event when a
    /// variable goes through one - which is one message per crossing rather than one per second for
    /// ever. Needs nothing registered with it, like traces; what it does need is a
    /// <see cref="GemVariable.LimitEventId"/> on the variables worth watching, and
    /// <c>GemEquipment.CheckLimitsAsync</c> called when a value changes.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemLimits(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.DeclareOnce(GemEquipment.LimitMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<GemEquipment>().HandleAsync(transaction, token));

        return builder;
    }

    /// <summary>Adds terminal services, backed by a terminal that only remembers.</summary>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// Uses <see cref="GemInMemoryTerminal"/>, which keeps the messages and shows them to nobody.
    /// Enough for a simulator or for equipment whose operator interface is somewhere else; real
    /// equipment implements <see cref="IGemTerminal"/> over whatever its operators look at.
    /// </remarks>
    public static ISecsGemBuilder AddGemTerminal(this ISecsGemBuilder builder)
        => builder.AddGemTerminal<GemInMemoryTerminal>();

    /// <summary>Adds terminal services, backed by a terminal of your own.</summary>
    /// <typeparam name="TTerminal">The terminal.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// This is what declares stream 10 - S10F3, S10F5 and S10F9. Equipment that does not call it
    /// answers S9F3 for the stream, which is the honest answer for a machine with no terminal
    /// rather than ACKC10 2 for every message, since that one means the terminal exists and cannot
    /// be reached.
    /// </para>
    /// <para>
    /// The other direction needs nothing registered: <c>GemEquipment.SendTerminalRequestAsync</c>
    /// sends S10F1 whether or not there is a terminal here, because that one is the application
    /// speaking for an operator rather than the host speaking to one.
    /// </para>
    /// <para>
    /// Calling it twice is harmless: its set goes in through the builder's <c>DeclareOnce</c>,
    /// which declares a capability's messages once however many times it is asked for.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemTerminal<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TTerminal>(
        this ISecsGemBuilder builder)
        where TTerminal : class, IGemTerminal
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IGemTerminal, TTerminal>();
        return DeclareTerminal(builder);
    }

    /// <summary>Adds terminal services, backed by a terminal you have already built.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="terminal">The terminal.</param>
    /// <returns>The builder, for chaining.</returns>
    public static ISecsGemBuilder AddGemTerminal(this ISecsGemBuilder builder, IGemTerminal terminal)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(terminal);

        builder.Services.TryAddSingleton(terminal);
        return DeclareTerminal(builder);
    }

    private static ISecsGemBuilder DeclareHost(
        ISecsGemBuilder builder,
        IReadOnlyList<(byte Stream, byte Function)> messages)
        => builder.DeclareOnce(messages, static provider =>
            (transaction, token) => provider.GetRequiredService<GemHost>().HandleAsync(transaction, token));

    private static ISecsGemBuilder DeclareTerminal(ISecsGemBuilder builder)
    {
        builder.DeclareOnce(GemEquipment.TerminalMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<GemEquipment>().HandleAsync(transaction, token));

        return builder;
    }

    private static ISecsGemBuilder DeclareSpooling(ISecsGemBuilder builder)
    {
        builder.DeclareOnce(GemEquipment.SpoolMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<GemEquipment>().HandleAsync(transaction, token));

        return builder;
    }

    private static ISecsGemBuilder DeclareProcessPrograms(ISecsGemBuilder builder)
        => Declare(Declare(builder, GemEquipment.ProcessProgramMessages), GemEquipment.SharedProcessProgramMessages);

    /// <summary>Adds service program management, kept in memory.</summary>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// E5's own stream 2 capability, and nothing to do with E30: a service program is something the host
    /// sends, the machine runs, and the host reads the results of. See
    /// <see cref="IGemServiceProgramStore"/> for why that makes it a capability of its own rather
    /// than a second flavour of stream 7.
    /// </remarks>
    public static ISecsGemBuilder AddGemServicePrograms(this ISecsGemBuilder builder)
        => builder.AddGemServicePrograms<GemInMemoryServiceProgramStore>();

    /// <summary>Adds service program management, backed by a directory that outlives the process.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="directory">Where the records live. Created if it is not there.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="directory"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// <see cref="GemFileServiceProgramStore"/>, which adopts what is still in the directory. A
    /// service program is something a host wrote and asked this machine to keep, so losing it on a
    /// restart means asking for it again.
    /// </para>
    /// <para>
    /// <strong>What this overload cannot give it is a way to run anything.</strong>
    /// <see cref="GemFileServiceProgramStore.Run"/> defaults to refusing, exactly as the in-memory
    /// store's does, so a machine wired this way holds programs, hands them back and lists them,
    /// and answers S2F7 with <c>CSAACK</c> 3. A machine that really runs service programs builds the store
    /// with its own delegate and calls
    /// <see cref="AddGemServicePrograms(ISecsGemBuilder, IGemServiceProgramStore)"/> - the run is
    /// the machine's own wiring, which is why it is a property and not a durable fact.
    /// </para>
    /// <para>
    /// The <strong>results</strong> of a run are never written down: a result is what the machine
    /// produced, and after a restart it has produced nothing, so S2F9 answers empty until the host
    /// sends S2F7 again.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemFileServicePrograms(this ISecsGemBuilder builder, string directory)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(directory);

        builder.Services.TryAddSingleton<IGemServiceProgramStore>(provider => new GemFileServiceProgramStore(
            directory,
            provider.GetService<ILogger<GemFileServiceProgramStore>>()));

        return DeclareServicePrograms(builder);
    }

    /// <summary>Adds service program management, backed by a store of your own.</summary>
    /// <typeparam name="TStore">The store.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// This is what declares S2F1 to S2F11. Equipment that does not call it answers none of them,
    /// and the connection reports S9F5 - <em>that function</em> is not understood, where stream 7
    /// gets an S9F3 for the whole stream. Stream 2 is understood by every piece of GEM equipment
    /// because S2F13 and the rest live there, so the refusal has to be narrower.
    /// </para>
    /// <para>
    /// Calling it twice is harmless: its set goes in through the builder's <c>DeclareOnce</c>.
    /// </para>
    /// </remarks>
    public static ISecsGemBuilder AddGemServicePrograms<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TStore>(
        this ISecsGemBuilder builder)
        where TStore : class, IGemServiceProgramStore
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IGemServiceProgramStore, TStore>();
        return DeclareServicePrograms(builder);
    }

    /// <summary>Adds service program management, backed by a store you have already built.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="store">The store.</param>
    /// <returns>The builder, for chaining.</returns>
    public static ISecsGemBuilder AddGemServicePrograms(this ISecsGemBuilder builder, IGemServiceProgramStore store)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(store);

        builder.Services.TryAddSingleton(store);
        return DeclareServicePrograms(builder);
    }

    private static ISecsGemBuilder DeclareServicePrograms(ISecsGemBuilder builder)
    {
        builder.DeclareOnce(GemEquipment.ServiceProgramMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<GemEquipment>().HandleAsync(transaction, token));

        return builder;
    }

    private static ISecsGemBuilder DeclareFormattedProcessPrograms(ISecsGemBuilder builder)
        => Declare(Declare(builder, GemEquipment.FormattedProcessProgramMessages), GemEquipment.SharedProcessProgramMessages);

    private static ISecsGemBuilder Declare(
        ISecsGemBuilder builder,
        IReadOnlyList<(byte Stream, byte Function)> messages)
        => builder.DeclareOnce(messages, static provider =>
            (transaction, token) => provider.GetRequiredService<GemEquipment>().HandleAsync(transaction, token));
}

/// <summary>Runs the GEM state models for the lifetime of the host.</summary>
internal sealed class GemEquipmentHostedService(GemEquipment equipment) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => equipment.RunAsync(stoppingToken);
}
