// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Infrastructure.Security;

/// <summary>
/// Reads the AI providers of the other app over the link root made, with the library's own client, which opens the sealed answer. Only
/// that link counts: an active one that root attested and that the sign-in has not seen revoked. Nothing of the link is written here, and the call never leaves this machine.
/// </summary>
/// <param name="links">The link row</param>
/// <param name="protector">Opens token and link key</param>
/// <param name="client">Talks to the other app</param>
/// <param name="marks">What the sign-in knows about a revoked link</param>
public sealed class HouseAiReader(
    IAppLinkLinkedStore links, AppLinkSecretProtector protector, AppLinkSourceClient client, ISignInLinkedRepository marks)
    : IHouseAiReader
{
    public async Task<Guid?> PairedLinkIdAsync(CancellationToken cancellationToken) =>
        (await PairedAsync(cancellationToken))?.LinkId;

    public async Task<HouseAiRead> ReadAsync(CancellationToken cancellationToken)
    {
        if (await PairedAsync(cancellationToken) is not { } link)
        {
            return new HouseAiRead { Outcome = HouseAiOutcome.NotPaired };
        }

        var token = protector.Unprotect(link.ProtectedToken);
        var linkKey = protector.Unprotect(link.ProtectedLinkKey);
        if (token is null || linkKey is null)
        {
            return Failed(HouseAiOutcome.Unreadable, link);
        }

        var result = await client.FetchAsync(
            link.SourceAddress, Encoding.UTF8.GetString(token), link.LinkId, linkKey, contentTag: null, sameMachineId: null,
            thisMachineOnly: true, cancellationToken);
        return result.Answer switch
        {
            null => Failed(
                result.Problem == AppLinkProblem.Unreachable ? HouseAiOutcome.Unreachable : HouseAiOutcome.Unreadable, link),
            { State: AppLinkAnswerStates.Revoked } => Failed(HouseAiOutcome.Revoked, link),
            { State: AppLinkAnswerStates.NotGranted } => Failed(HouseAiOutcome.NotGranted, link),
            { Content: { } content } => Read(link, content),
            _ => Failed(HouseAiOutcome.Unreadable, link),
        };
    }

    private async Task<AppLinkSource?> PairedAsync(CancellationToken cancellationToken) =>
        await links.ReadAsync(cancellationToken) is { State: AppLinkLinkState.Active } link && link.SameServerLinkId == link.LinkId
        && (await marks.ReadMarkAsync(cancellationToken))?.RevokedLinkId != link.LinkId
            ? link
            : null;

    private static string Name(string name) => TextSanitizer.CleanName(name, FieldLimits.NameLength);

    private static HouseAiRead Failed(HouseAiOutcome outcome, AppLinkSource link) => new() { Outcome = outcome, LinkId = link.LinkId };

    private static HouseAiRead Read(AppLinkSource link, AppLinkAiContent content) => new()
    {
        Outcome = HouseAiOutcome.Content,
        LinkId = link.LinkId,
        OnlyAtSource = content.OnlyAtSource.Select(Name).ToList(),
        Providers = content.Providers.Select(provider => new HouseAiProvider
        {
            ProviderId = provider.ProviderId,
            ProviderName = Name(provider.ProviderName),
            ApiKey = provider.ApiKey,
            BaseUrl = ProviderBaseUrlRule.Normalize(provider.BaseUrl, provider.RequiresApiKey, !string.IsNullOrEmpty(provider.ApiKey))
                ?? provider.BaseUrl,
            ApiVersion = provider.ApiVersion,
            RequiresApiKey = provider.RequiresApiKey,
            Models = provider.Models.Where(model => model.IsEnabled)
                .Select(model => new HouseAiModel(model.ModelId, Name(model.ModelName), model.ApiModelId))
                .ToList(),
        }).ToList(),
    };
}
