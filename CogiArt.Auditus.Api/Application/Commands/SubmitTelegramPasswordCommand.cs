// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Sends the two-step password of a waiting Telegram sign-in. The string form shows the sign-in id only.
/// </summary>
public sealed record SubmitTelegramPasswordCommand(Guid SignInId, string Password) : IRequest<SubmitTelegramSignInOutcome>
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(SignInId)).Append(" = ").Append(SignInId);
        return true;
    }
}
