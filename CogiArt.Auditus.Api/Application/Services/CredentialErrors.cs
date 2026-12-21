// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The last error a pass writes when an account's credential cannot be produced; shared by the mail and the chat pass.
/// </summary>
internal static class CredentialErrors
{
    internal static string For(MailboxCredentialStatus status) => status switch
    {
        MailboxCredentialStatus.SignInRequired => SourceAccountErrors.SignInRequired,
        MailboxCredentialStatus.SignInNotConfigured => SourceAccountErrors.SignInNotConfigured,
        MailboxCredentialStatus.SignInServiceUnreachable => SourceAccountErrors.SignInServiceUnreachable,
        MailboxCredentialStatus.SignInAppRejected => SourceAccountErrors.SignInAppRejected,
        _ => nameof(CryptographicException),
    };
}
