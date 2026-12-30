// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Core.Usage;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Retention;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Synthesis;
using CogiArt.Auditus.Api.Application.Assistant;
using CogiArt.Auditus.Api.Application.Assistant.SpeechCorrection;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Application.Preferences;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Services.Speech;
using CogiArt.Auditus.Api.Infrastructure.Llm;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Api.Presentation.Mcp;
using CogiArt.Auditus.Api.Presentation.Security;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Includes the CogiArt.Common library (submodule <c>common/CogiArt.Common</c>) over <see cref="AuditusDbContext"/> (plan
/// <c>docs/plans/2026-12-17-cogiart-common-adoption.md</c>): the owner's colour theme and UI language (slice 1) and the speech area
/// (slice 2: recognition, name list, cleanup, AI correction, voice, model installation), with the routes, JSON and tables Auditus had
/// before. Auditus' ports are registered before the library, which adds its defaults only where none exists: the owner is
/// <see cref="AuditusOwnerId"/>, a stored UI language lets the note language follow (<see cref="NoteLanguageFollowsUiLanguage"/>), the
/// AI correction asks the default model through the assistant's masking (<see cref="AuditusSpeechCorrectionModelResolver"/>), the
/// cloud recognition uses Auditus' stored providers and guarded client (<see cref="AuditusCloudSpeechProviderSource"/>), the name list
/// takes account and sender names only for a local model (<see cref="SpeechGlossaryNameSource"/>), correction and cleanup count against
/// the daily budget (<see cref="AuditusLlmUsageMeter"/>) and the voice never reads a pseudonym token (<see cref="AuditusSpokenTextFilter"/>).
/// The start fails while the library's own correction resolver or cloud source would answer (<c>RequireAppCorrectionResolver</c>,
/// <c>RequireAppCloudSpeechProviderSource</c>), because those send the text unmasked or use the library's keys. The speech addresses
/// come from <see cref="SpeechServiceOptions"/> (section <c>Auditus:Speech</c>) after Auditus' own rules: the speech service only over
/// https, to this machine or to the internal service host with a key (otherwise the start fails), and the cleanup service only on a
/// local host (otherwise there is none). The LLM area stays switched off (Auditus' own LLM code serves it until slice 4); the MCP area
/// is on with Auditus' tools, scopes and limits (<see cref="AuditusMcpSetup"/>), and Auditus is the source of AppLink and can take the shared sign-in (<see cref="AuditusAppLinkSetup"/>). The library's hosting area runs in the mode <see cref="AuditusHostingProfile"/> derives: the server mode in the
/// internet mode (its host filter, forwarded headers, Origin rule, security headers and start checks run in front of Auditus' own rules,
/// see <see cref="DeploymentSetup"/>, the request guard and the security headers), the local mode otherwise. The routes get
/// Auditus' session rules by their kind (<see cref="KcEndpointKindPolicies"/>; the speech endpoints with <see cref="SpeechEndpointPolicies"/>); their JSON writes enums as strings, as
/// Auditus' controllers do (the converter applies to every minimal-API route; today only the library maps such routes in Auditus).
/// While linked, the voice chosen in the shared settings reads the answers (<see cref="HouseVoice"/>).
/// How long conversations are kept follows the house over the shared sign-in (<see cref="KeptConversationRetentionStore"/>).
/// The library's two speech clients keep no cookie jar (the library sets it, <see cref="CommonSpeechHttpClients"/>).
/// </summary>
public static class CogiArtCommonSetup
{
    /// <param name="services">The application's services</param>
    /// <param name="configuration">The configuration (speech addresses, deployment section, listeners, <c>AllowedHosts</c>)</param>
    /// <param name="isDevelopment">True in the Development environment (the UI's development server may then write)</param>
    public static IServiceCollection AddAuditusCogiArtCommon(
        this IServiceCollection services, IConfiguration configuration, bool isDevelopment = false)
    {
        var hosting = HostingProfileOf(configuration, isDevelopment);
        if (hosting.Problems.Count > 0)
        {
            throw new InvalidOperationException(AuditusHostingProfile.StartRefusedPrefix + string.Join(' ', hosting.Problems));
        }

        services.AddOptions<SpeechServiceOptions>()
            .Bind(configuration.GetSection(SpeechServiceOptions.SectionName))
            .Validate(options => options.NormalizedLocalSttUrl is not null, SpeechServiceOptions.InvalidAddressMessage)
            .ValidateOnStart();
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddScoped<ICurrentOwnerId, AuditusOwnerId>();
        services.AddScoped<IUiLanguageChangedHook, NoteLanguageFollowsUiLanguage>();
        services.AddScoped<ISpeechCorrectionModelResolver, AuditusSpeechCorrectionModelResolver>();
        services.AddScoped<ICloudSpeechProviderSource, AuditusCloudSpeechProviderSource>();
        services.AddScoped<ISpeechGlossaryNameSource, SpeechGlossaryNameSource>();
        services.AddScoped<ILlmUsageMeter, AuditusLlmUsageMeter>();
        services.AddScoped<ISpokenTextFilter, AuditusSpokenTextFilter>();
        services.AddScoped<ISpeechSettingsReader, SpeechSettingsReader>();
        services.AddScoped<ISharedAiProviderReader, AuditusSharedAiProviderReader>();
        services.AddScoped<IAppLinkEvents, AuditusAppLinkEvents>();
        services.AddScoped<ISignInAppSessions, AuditusSignInAppSessions>();
        AuditusSessionRestriction.Register(services);
        services.AddScoped<IOwnerSecurityNotices, AuditusSecurityNotices>();
        services.AddScoped<IPairedHouse, PairedHouse>();
        services.AddScoped<SignInHandOverCheck>();
        services.AddScoped<AuditusHouseProofGate>();
        services.AddCogiArtCommon<AuditusDbContext>(options =>
        {
            options.SupportedUiLanguages = UiLanguages.All;
            options.Speech.Enabled = true;
            options.Speech.RequireAppCorrectionResolver = true;
            options.Speech.RequireAppCloudSpeechProviderSource = true;
            options.Speech.BuiltInGlossary = SpeechGlossaryBuiltIns.All;
            options.Llm.Enabled = false;
            AuditusMcpSetup.Apply(options.Mcp);
            hosting.Apply(options.Hosting);
            options.Hosting.FrameOrigins = AuditusHostingProfile.FrameOriginsOf(configuration);
            AuditusAppLinkSetup.Apply(options.AppLink, configuration);
        });
        services.AddCogiArtCommonKeptConversationRetention<KeptConversationRetentionStore>();
        AddHouseVoice(services);
        services.AddOptions<CogiArtCommonOptions>().Configure<IOptions<SpeechServiceOptions>>(
            (options, speech) => AuditusSpeechAddresses.Apply(speech.Value, options.Speech));
        return services;
    }

    // The voice of the shared settings is laid over the library's repository, so every reader of the speech settings gets it.
    private static void AddHouseVoice(IServiceCollection services)
    {
        services.AddSingleton<HouseVoiceMemory>();
        services.AddScoped<HouseLinkReader>();
        services.AddScoped<IHouseVoice, HouseVoice>();
        var library = services.Single(descriptor => descriptor.ServiceType == typeof(ISpeechSettingsRepository));
        services.Replace(ServiceDescriptor.Scoped<ISpeechSettingsRepository>(provider => new HouseVoiceSpeechSettingsRepository(
            (ISpeechSettingsRepository)library.ImplementationFactory!(provider), provider.GetRequiredService<IHouseVoice>(),
            provider.GetRequiredService<LocalSpeechTarget>())));
    }

    /// <summary>
    /// Runs the library's start check ahead of the database steps of <c>Program</c> (migration, seeding, <c>OwnerStartup</c>), so a
    /// start it refuses leaves the database and the key ring folder as they were; the check writes the first key of an empty ring only
    /// when it accepts the start. The host runs the same check again when it starts and logs its warnings then.
    /// </summary>
    /// <param name="services">The built application's services</param>
    /// <param name="cancellationToken">Cancels the check</param>
    public static Task RunAuditusHostingStartCheckAsync(this IServiceProvider services, CancellationToken cancellationToken) =>
        ActivatorUtilities.CreateInstance<KcHostingStartCheckService>(services, NullLoggerFactory.Instance)
            .StartingAsync(cancellationToken);

    private static AuditusHostingProfile HostingProfileOf(IConfiguration configuration, bool isDevelopment) =>
        AuditusHostingProfile.From(
            configuration.GetSection(DeploymentOptions.SectionName).Get<DeploymentOptions>() ?? new DeploymentOptions(),
            configuration[DeploymentDefaults.AllowedHostsKey],
            DeploymentSetup.ReadListeners(configuration),
            isDevelopment,
            configuration[DataProtectionSetup.KeyRingPathKey]);

    public static IEndpointRouteBuilder MapAuditusCogiArtCommon(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCogiArtCommonPreferences(KcEndpointKindPolicies.Apply);
        endpoints.MapCogiArtCommonSpeech(SpeechEndpointPolicies.Apply);
        endpoints.MapAuditusMcp();
        endpoints.MapAuditusAppLink();
        endpoints.MapAuditusSharedSignIn();
        return endpoints;
    }
}
