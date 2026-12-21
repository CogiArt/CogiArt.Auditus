// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Lists the source accounts of every kind without their secrets, with the effective processing mode and, for a Microsoft mailbox
/// only, the state of its open links in Outlook (every other account lists as not set up). A channel plugin account carries its plugin id
/// and the plugin's name.
/// </summary>
/// <param name="repository">Reads the accounts</param>
/// <param name="plugins">Reads the names of the installed channel plugins</param>
public sealed class ListSourceAccountsQueryHandler(ISourceAccountRepository repository, IChannelPluginRepository plugins)
    : IRequestHandler<ListSourceAccountsQuery, List<SourceAccountSummary>>
{
    public async Task<List<SourceAccountSummary>> Handle(ListSourceAccountsQuery request, CancellationToken cancellationToken)
    {
        var accounts = await repository.ListAsync(cancellationToken);
        var pluginNames = accounts.Any(SourceAccountKinds.IsPlugin)
            ? await plugins.ListNamesAsync(cancellationToken)
            : new Dictionary<string, string>();
        return accounts
            .Select(account => new SourceAccountSummary(
                account.Id, account.DisplayName, account.Host, account.UserName, account.Folder,
                account.IsEnabled, account.LastSyncUtc, account.LastError, account.AuthKind, account.NeedsSignIn,
                account.Kind,
                SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode),
                SourceProcessingRules.AllowsAi(account.Kind),
                account.NotifyPreviewEnabled,
                account.IncludeBotMessages,
                AccountIconKeys.OrNull(account.IconKey),
                SourceAccountKinds.IsMicrosoftMailbox(account) ? account.MailOpenLinkState : MailOpenLinkState.NotSetUp,
                account.StepBackWhenRead,
                SourceAccountKinds.IsMicrosoftMailbox(account) && account.MailOpenLinksDeclined,
                account.Port,
                account.UseSsl,
                account.StepBackWhenAnswered,
                account.PluginId,
                account.PluginId is { } pluginId ? pluginNames.GetValueOrDefault(pluginId) : null))
            .ToList();
    }
}
