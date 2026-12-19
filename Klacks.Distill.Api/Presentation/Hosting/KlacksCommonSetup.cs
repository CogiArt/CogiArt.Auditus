// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Core.Usage;
using Klacks.Common.Api.Hosting;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Api.Speech;
using Klacks.Common.Api.Speech.Cloud;
using Klacks.Common.Api.Speech.Correction;
using Klacks.Common.Api.Speech.Glossary;
using Klacks.Common.Api.Speech.Synthesis;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.SpeechCorrection;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Preferences;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Services.Speech;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Presentation.Mcp;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// Includes the Klacks.Common library (submodule <c>common/Klacks.Common</c>) over <see cref="DistillDbContext"/> (plan
/// <c>docs/plans/2026-12-17-klacks-common-adoption.md</c>): the owner's colour theme and UI language (slice 1) and the speech area
/// (slice 2: recognition, name list, cleanup, AI correction, voice, model installation), with the routes, JSON and tables Distill had
/// before. Distill's ports are registered before the library, which adds its defaults only where none exists: the owner is
/// <see cref="DistillOwnerId"/>, a stored UI language lets the note language follow (<see cref="NoteLanguageFollowsUiLanguage"/>), the
/// AI correction asks the default model through the assistant's masking (<see cref="DistillSpeechCorrectionModelResolver"/>), the
/// cloud recognition uses Distill's stored providers and guarded client (<see cref="DistillCloudSpeechProviderSource"/>), the name list
/// takes account and sender names only for a local model (<see cref="SpeechGlossaryNameSource"/>), correction and cleanup count against
/// the daily budget (<see cref="DistillLlmUsageMeter"/>) and the voice never reads a pseudonym token (<see cref="DistillSpokenTextFilter"/>).
/// The start fails while the library's own correction resolver or cloud source would answer (<c>RequireAppCorrectionResolver</c>,
/// <c>RequireAppCloudSpeechProviderSource</c>), because those send the text unmasked or use the library's keys. The speech addresses
/// come from <see cref="SpeechServiceOptions"/> (section <c>Distill:Speech</c>) after Distill's own rules: the speech service only over
/// https, to this machine or to the internal service host with a key (otherwise the start fails), and the cleanup service only on a
/// local host (otherwise there is none). The LLM area stays switched off (Distill's own LLM code serves it until slice 4); the MCP area
/// is on with Distill's tools, scopes and limits (<see cref="DistillMcpSetup"/>). The library's hosting area stays in its local mode; its host filter and Origin rule run in
/// front of Distill's own rules (<see cref="DeploymentSetup"/>, the request guard, the security headers) as
/// <see cref="DistillHostingProfile"/> derives them per setup, and stay off only on the native server behind Caddy. On the company
/// server the host filter is narrowed back to exactly the public host after the library's setup. The library's server mode is a later,
/// separately reviewed step (<c>docs/klacks-divergences.md</c>). The routes get
/// Distill's session rules by their kind (<see cref="KcEndpointKindPolicies"/>); their JSON writes enums as strings, as
/// Distill's controllers do (the converter applies to every minimal-API route; today only the library maps such routes in Distill).
/// The library's two speech clients keep no cookie jar (the library sets it, <see cref="CommonSpeechHttpClients"/>).
/// </summary>
public static class KlacksCommonSetup
{
    /// <param name="services">The application's services</param>
    /// <param name="configuration">The configuration (speech addresses, deployment section, listeners, <c>AllowedHosts</c>)</param>
    /// <param name="isDevelopment">True in the Development environment (the UI's development server may then write)</param>
    public static IServiceCollection AddDistillKlacksCommon(
        this IServiceCollection services, IConfiguration configuration, bool isDevelopment = false)
    {
        var hosting = HostingProfileOf(configuration, isDevelopment);
        if (hosting.Problems.Count > 0)
        {
            throw new InvalidOperationException(DistillHostingProfile.StartRefusedPrefix + string.Join(' ', hosting.Problems));
        }

        services.AddOptions<SpeechServiceOptions>()
            .Bind(configuration.GetSection(SpeechServiceOptions.SectionName))
            .Validate(options => options.NormalizedLocalSttUrl is not null, SpeechServiceOptions.InvalidAddressMessage)
            .ValidateOnStart();
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddScoped<ICurrentOwnerId, DistillOwnerId>();
        services.AddScoped<IUiLanguageChangedHook, NoteLanguageFollowsUiLanguage>();
        services.AddScoped<ISpeechCorrectionModelResolver, DistillSpeechCorrectionModelResolver>();
        services.AddScoped<ICloudSpeechProviderSource, DistillCloudSpeechProviderSource>();
        services.AddScoped<ISpeechGlossaryNameSource, SpeechGlossaryNameSource>();
        services.AddScoped<ILlmUsageMeter, DistillLlmUsageMeter>();
        services.AddScoped<ISpokenTextFilter, DistillSpokenTextFilter>();
        services.AddScoped<ISpeechSettingsReader, SpeechSettingsReader>();
        services.AddKlacksCommon<DistillDbContext>(options =>
        {
            options.SupportedUiLanguages = UiLanguages.All;
            options.Speech.Enabled = true;
            options.Speech.RequireAppCorrectionResolver = true;
            options.Speech.RequireAppCloudSpeechProviderSource = true;
            options.Speech.BuiltInGlossary = SpeechGlossaryBuiltIns.All;
            options.Llm.Enabled = false;
            DistillMcpSetup.Apply(options.Mcp);
            hosting.Apply(options.Hosting);
        });
        if (hosting.NarrowsHostFilter)
        {
            services.PostConfigure<HostFilteringOptions>(hosting.NarrowHostFilter);
        }

        services.AddOptions<KlacksCommonOptions>().Configure<IOptions<SpeechServiceOptions>>(
            (options, speech) => DistillSpeechAddresses.Apply(speech.Value, options.Speech));
        return services;
    }

    private static DistillHostingProfile HostingProfileOf(IConfiguration configuration, bool isDevelopment) =>
        DistillHostingProfile.From(
            configuration.GetSection(DeploymentOptions.SectionName).Get<DeploymentOptions>() ?? new DeploymentOptions(),
            configuration[DeploymentDefaults.AllowedHostsKey],
            DeploymentSetup.ReadListeners(configuration),
            isDevelopment);

    public static IEndpointRouteBuilder MapDistillKlacksCommon(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapKlacksCommonPreferences(KcEndpointKindPolicies.Apply);
        endpoints.MapKlacksCommonSpeech(KcEndpointKindPolicies.Apply);
        endpoints.MapDistillMcp();
        return endpoints;
    }
}
