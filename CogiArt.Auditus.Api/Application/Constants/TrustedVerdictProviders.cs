// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Application.Constants;

/// <summary>
/// The reviewed provider rows (design D2/D3), keyed by the account's IMAP host and the account's address domains. A row is added only
/// after a supervised, read-only look at real headers of that provider with the owner, a self-test with a forged
/// Authentication-Results line and a security review. Admitted on 2026-12-13: Hostpoint (authserv-id
/// <c>mxin-hosts.mail.hostpoint.ch</c>; a forged line in that form sent from outside was removed on arrival), only for the owner's
/// domain <c>klacks-software.ch</c>, because only its inbound path was checked (an address domain hosted at Hostpoint may receive
/// through another exchanger); and Microsoft's consumer mailboxes (authserv-id <c>mx.microsoft.com</c> with version <c>1</c>; a
/// forged line in that form was renamed to <c>Authentication-Results-Original</c> below the real one; a warning needs
/// <c>compauth=fail reason=000</c>), only for <c>hotmail.com</c>, the one domain the check covered (outlook.com and Microsoft 365
/// tenants share the host and were not checked). Neither row has an own ARC set (none was seen), so any ARC set withholds a verdict.
/// Delivery from another mailbox of the same provider was not tested by the self-tests (both came from outside). Without a row every
/// mail of that provider is unverifiable: an ordinary note.
/// </summary>
public static class TrustedVerdictProviders
{
    public const string HostpointImapHost = "imap.mail.hostpoint.ch";
    public const string HostpointAuthServId = "mxin-hosts.mail.hostpoint.ch";
    public const string HostpointAccountDomain = "klacks-software.ch";
    public const string MicrosoftAuthServId = "mx.microsoft.com";
    public const string MicrosoftCompAuthFailReason = "000";
    public const string HotmailAccountDomain = "hotmail.com";

    private const string AdmittedBySelfTest = "Header check + forged-header self-test 2026-12-13";

    public static IReadOnlyList<TrustedVerdictProvider> All { get; } =
    [
        new(HostpointImapHost, HostpointAuthServId, null, null, AdmittedBySelfTest, AccountDomains: [HostpointAccountDomain]),
        new(
            MicrosoftMailboxDefaults.ImapHost, MicrosoftAuthServId, null, MicrosoftCompAuthFailReason, AdmittedBySelfTest,
            AccountDomains: [HotmailAccountDomain]),
    ];

    private const char AddressSeparator = '@';

    /// <param name="rows">The rows to search (the shipped <see cref="All"/>, or a test's own)</param>
    /// <param name="imapHost">The account's IMAP host</param>
    /// <param name="mailboxAddress">The account's login name (for a mailbox its address); its domain must be one of a row's
    /// <see cref="TrustedVerdictProvider.AccountDomains"/> when the row names any</param>
    public static TrustedVerdictProvider? Find(IReadOnlyList<TrustedVerdictProvider> rows, string? imapHost, string? mailboxAddress = null)
    {
        var host = imapHost?.Trim();
        if (string.IsNullOrEmpty(host))
        {
            return null;
        }

        var accountDomain = mailboxAddress is { } address && address.LastIndexOf(AddressSeparator) is var at and >= 0
            ? MailDomain.Normalize(address[(at + 1)..])
            : null;
        return rows.FirstOrDefault(row => string.Equals(row.ImapHost, host, StringComparison.OrdinalIgnoreCase)
            && (row.AccountDomains is null || (accountDomain is not null && row.AccountDomains.Contains(accountDomain, StringComparer.Ordinal))));
    }
}
