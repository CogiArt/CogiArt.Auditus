// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Changes the owner's notification settings, the bot token included.
/// </summary>
/// <param name="Input">The validated settings; its string form shows no token</param>
/// <param name="Device">The device and address of the request, for the sign-in log and the alert to a replaced recipient</param>
public sealed record UpdateOwnerNotificationSettingsCommand(OwnerNotificationSettingsInput Input, SignInDevice Device) : IRequest<UpdateOwnerNotificationSettingsResult>;
