// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Stores the wrapped vault key over the key version the extension saw.
/// </summary>
/// <param name="Input">The expected key version, the key-derivation parameters and the wrapped key</param>
public sealed record SetVaultKeyCommand(SetVaultKeyInput Input) : IRequest<SetVaultKeyResult>;
