// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Changes the voice that reads the answers and returns the effective voice before the change; engine, address, key and switch stay.
/// </summary>
/// <param name="ReplyVoice">One of the ten voices</param>
public sealed record SetReplyVoiceCommand(string ReplyVoice) : IRequest<string>;
