// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.SignIn.Linked;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Auditus' own sessions for the shared sign-in of the library. A derived session is an owner session with the method
/// <see cref="OwnerAuthMethod.House"/>, every other method makes an own one; the owner's stamp is the credential version. A proof of the
/// owner given at the other app renews the freshness of an unrestricted session. The session of an emergency link is a restricted owner session with the
/// method <see cref="OwnerAuthMethod.EmergencyLink"/>, neither derived nor own. The library is told the current session, derived or own, and that of an emergency link always as
/// restricted; every unrestricted one is named the other apps of the shared sign-in.
/// Calls without a request come from the library's background work, so their rows of the sign-in log name no device.
/// </summary>
/// <param name="owners">The owner row with the credential version and the mark of the own door</param>
/// <param name="sessions">The owner sessions</param>
/// <param name="issuer">Opens a derived session</param>
/// <param name="emergencyIssuer">Opens the session of an emergency link</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="time">The clock</param>
public sealed class AuditusSignInAppSessions(
    IOwnerAccountRepository owners,
    IOwnerSessionRepository sessions,
    DerivedOwnerSessionIssuer issuer,
    EmergencyOwnerSessionIssuer emergencyIssuer,
    SignInEventRecorder events,
    TimeProvider time) : ISignInAppSessions
{
    private static readonly SignInDevice NoDevice = new(DevicePlatform.Unknown, DeviceBrowser.Other, null);

    public bool AcceptsRestricted => true;

    public bool ReportsHouseChanges => true;

    public bool AcceptsEmergencyLink => true;

    public Task EmergencyLinkCreatedAsync(DateTime createdUtc) =>
        events.RecordAsync(
            SignInEventKind.EmergencyLinkCreated, SignInEventOutcome.Succeeded, OwnerAuthMethod.EmergencyLink, NoDevice, null);

    public async Task<string?> AddEmergencyAsync(HttpContext http, EmergencyLinkSession session, string ownerStamp) =>
        long.TryParse(ownerStamp, NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            ? (await emergencyIssuer.OpenAsync(
                session.Id, version, session.EndsUtc, SignInDeviceReader.Read(http), CancellationToken.None))?.PlainToken
            : null;

    public async Task SignInEmergencyAsync(HttpContext http, Guid sessionId, string secret)
    {
        await http.SignInOwnerAsync(secret);
        await events.RecordAsync(
            SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.EmergencyLink, SignInDeviceReader.Read(http), sessionId);
    }

    public Task<bool> IsEmergencyAsync(Guid sessionId) => sessions.IsEmergencyAsync(sessionId, CancellationToken.None);

    public Task<Guid?> EmergencySessionOfAsync(HttpContext http) =>
        Task.FromResult(OwnerSessionFeature.Of(http) is { AuthMethod: OwnerAuthMethod.EmergencyLink } session ? session.Id : (Guid?)null);

    public Task<bool> HasUnrestrictedSessionAsync(HttpContext http) =>
        Task.FromResult(OwnerSessionFeature.Of(http) is { RecoveryRestricted: false });

    public Task RevokeEmergencyAsync(Guid sessionId) => sessions.RevokeEmergencyAsync(sessionId, Now(), CancellationToken.None);

    public async Task<string?> OwnerStampAsync(CancellationToken cancellationToken) =>
        (await owners.FindAsync(cancellationToken))?.CredentialVersion.ToString(CultureInfo.InvariantCulture);

    public Task<bool> HasSessionAsync(HttpContext http) => Task.FromResult(OwnerSessionFeature.Of(http) is not null);

    public Task<SignInAppSession?> CurrentSessionAsync(HttpContext http, CancellationToken cancellationToken) =>
        Task.FromResult(OwnerSessionFeature.Of(http) is { } session
            ? new SignInAppSession(session.Id, session.RecoveryRestricted || session.AuthMethod == OwnerAuthMethod.EmergencyLink)
            : null);

    public Task<bool> ConfirmAtSourceAsync(Guid sessionId, DateTime confirmedUtc) =>
        sessions.ConfirmByHouseAsync(sessionId, confirmedUtc, CancellationToken.None);

    public Task<string?> AddDerivedAsync(HttpContext http, Guid sessionId, DateTime endsAtLatestUtc, string ownerStamp) =>
        OpenAsync(http, sessionId, endsAtLatestUtc, ownerStamp, restricted: false);

    public Task<string?> AddRestrictedDerivedAsync(HttpContext http, Guid sessionId, DateTime endsAtLatestUtc, string ownerStamp) =>
        OpenAsync(http, sessionId, endsAtLatestUtc, ownerStamp, restricted: true);

    public async Task SignInDerivedAsync(HttpContext http, Guid sessionId, string secret)
    {
        await http.SignInOwnerAsync(secret);
        await events.RecordAsync(
            SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.House, SignInDeviceReader.Read(http), sessionId);
    }

    public Task<bool> IsActiveAsync(Guid sessionId) => sessions.IsActiveAsync(sessionId, Now(), CancellationToken.None);

    public Task RevokeDerivedAsync(Guid sessionId) => sessions.RevokeDerivedAsync(sessionId, Now(), CancellationToken.None);

    public Task EndDerivedOpenedUntilAsync(DateTime untilUtc) =>
        sessions.EndDerivedOpenedUntilAsync(untilUtc, Now(), CancellationToken.None);

    public async Task EndOwnOpenedUntilAsync(DateTime untilUtc)
    {
        await sessions.EndOwnOpenedUntilAsync(untilUtc, Now(), CancellationToken.None);
        await events.RecordAsync(
            SignInEventKind.SignOutEverywhere, SignInEventOutcome.Succeeded, OwnerAuthMethod.House, NoDevice, null);
    }

    public Task OwnSessionsKeptAsync(DateTime signalUtc) =>
        events.RecordAsync(SignInEventKind.OwnSessionsKept, SignInEventOutcome.Succeeded, OwnerAuthMethod.House, NoDevice, null);

    public async Task<bool> OwnerComesFromHouseAsync(CancellationToken cancellationToken) =>
        (await owners.FindAsync(cancellationToken))?.OwnDoorMark == OwnDoorMarks.AtHouse;

    private async Task<string?> OpenAsync(HttpContext http, Guid sessionId, DateTime endsAtLatestUtc, string ownerStamp, bool restricted)
    {
        if (!long.TryParse(ownerStamp, NumberStyles.None, CultureInfo.InvariantCulture, out var version))
        {
            return null;
        }

        var opened = await issuer.OpenAsync(
            sessionId, version, endsAtLatestUtc, SignInDeviceReader.Read(http), restricted, CancellationToken.None);
        return opened?.PlainToken;
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
