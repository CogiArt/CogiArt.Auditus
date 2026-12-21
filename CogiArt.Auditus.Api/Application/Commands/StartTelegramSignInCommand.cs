// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Starts a Telegram sign-in: for a new account with <paramref name="Input"/>, or to renew <paramref name="AccountId"/> with the stored
/// api_id and api_hash. The string form shows the account id only (the input holds the api_hash and the phone number).
/// </summary>
public sealed record StartTelegramSignInCommand(TelegramSignInInput? Input, Guid? AccountId, string PhoneNumber)
    : IRequest<StartTelegramSignInOutcome>
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AccountId)).Append(" = ").Append(AccountId);
        return true;
    }
}
