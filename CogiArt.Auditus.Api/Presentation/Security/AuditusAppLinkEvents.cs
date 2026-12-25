// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Alarms the owner when an app connects: a row of the sign-in log, which the security alerts read. The name the app gave itself is
/// left out, because nothing a caller chose reaches the log or its alert.
/// </summary>
/// <param name="recorder">Writes the sign-in log</param>
public sealed class AuditusAppLinkEvents(SignInEventRecorder recorder) : IAppLinkEvents
{
    public Task ConnectedAsync(Guid linkId, string appName, HttpContext context, CancellationToken cancellationToken) =>
        recorder.RecordAsync(
            SignInEventKind.AppConnected, SignInEventOutcome.Succeeded, null, SignInDeviceReader.Read(context), null);
}
