// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Installs the newest Signal helper Auditus may run and can check («Hilfsprogramm einspielen»): a newer signed release, else the one of the built-in pin.
/// </summary>
public sealed record InstallSignalHelperCommand : IRequest<SignalHelperInstallOutcome>;
