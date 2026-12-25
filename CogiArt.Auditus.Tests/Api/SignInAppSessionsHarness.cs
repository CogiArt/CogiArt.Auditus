// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// What the library's contract needs of Auditus: the running application on the real database, its own handlers for every way of the own
/// door. The two marks are the stored one and the marker file of the start check: with the file alone the application does not start, so
/// no way lets the owner through. The local mode has no passkeys. In the internet mode a passkey stays a way in under the mark, so Auditus
/// keeps a door of its own there and declares that way open; every way with password or code is shut in both modes.
/// </summary>
/// <param name="factory">The running application; an owner with <see cref="AuditusApiFactory.TestOwnerPassword"/> exists</param>
/// <param name="scope">The scope the sessions under test come from</param>
/// <param name="markerPath">An existing file that stands for the marker file</param>
/// <param name="hasOwnDoor">True to let the contract also ask whether the derived sessions use up tries of the own sign-in</param>
/// <param name="internet">The owner's authenticator in the internet mode; null in the local mode, whose owner has none</param>
internal sealed class SignInAppSessionsHarness(
    AuditusApiFactory factory, IServiceScope scope, string markerPath, bool hasOwnDoor, InternetOwnerProof? internet = null)
    : ISignInAppSessionsHarness
{
    private const string WrongPassword = "not-the-password-of-the-owner";
    private const string StoredSecret = "stored-authenticator-secret";

    private static readonly SignInDevice Device = new(DevicePlatform.Unknown, DeviceBrowser.Other, null);

    private bool _setting;
    private bool _row;

    public ISignInAppSessions Sessions { get; } = scope.ServiceProvider.GetRequiredService<ISignInAppSessions>();

    public int SessionLimit => OwnerSessionDefaults.MaxActive;

    public bool HasOwnDoor => hasOwnDoor;

    public bool TakesProofOfHouse => true;

    public async Task<bool> IsConfirmedByPasskeyAsync(Guid sessionId) => (await ReadAsync(sessionId)).PasskeyVerifiedUtc is not null;

    // The cookie check puts the session on a request only while it is active; this stands in for it.
    public async Task<HttpContext> RequestWithAsync(Guid sessionId)
    {
        var request = NewRequest();
        var row = await ReadAsync(sessionId);
        if (row.IsActiveAt(DateTime.UtcNow))
        {
            request.Features.Set(new OwnerSessionFeature(new ValidatedOwnerSession(
                row.Id, row.AuthenticatedUtc, row.AuthMethod, row.PasskeyVerifiedUtc, row.RecoveryRestricted)));
        }

        return request;
    }

    public HttpContext NewRequest() => new DefaultHttpContext();

    // An own session opens only with an open door, so the mark is lifted for that moment and put back.
    public async Task<Guid> OpenOwnAsync()
    {
        await StoreMarkAsync(false);
        var opened = await OpenOwnUnderOpenDoorAsync();
        await StoreMarkAsync(_row);
        return opened;
    }

    private async Task<Guid> OpenOwnUnderOpenDoorAsync()
    {
        await using var own = factory.Services.CreateAsyncScope();
        var owner = await own.ServiceProvider.GetRequiredService<IOwnerAccountRepository>().FindAsync(CancellationToken.None);
        var opened = await own.ServiceProvider.GetRequiredService<OwnerSessionIssuer>().OpenAsync(
            owner!.CredentialVersion, internet is null ? OwnerAuthMethod.Password : OwnerAuthMethod.PasswordTotp, Device, null, false, CancellationToken.None);
        return opened!.Id;
    }

    public async Task<bool> IsFreshAsync(Guid sessionId) =>
        OwnerSession.IsFresh((await ReadAsync(sessionId)).AuthenticatedUtc, DateTime.UtcNow);

    public async Task<DateTime> EndsAtAsync(Guid sessionId) => (await ReadAsync(sessionId)).AbsoluteExpiresUtc;

    public async Task<bool> IsRestrictedAsync(Guid sessionId) => (await ReadAsync(sessionId)).RecoveryRestricted;

    public async Task<bool> OwnSignInIsCheckedAsync()
    {
        await SetHouseMarksAsync(setting: false, row: false);
        return await SignInAsync();
    }

    public SignInOwnWayState OwnWay(SignInOwnWay way)
    {
        if (way != SignInOwnWay.Passkey)
        {
            return SignInOwnWayState.Shut;
        }

        return internet is null ? SignInOwnWayState.Absent : SignInOwnWayState.Open;
    }

    public async Task SetHouseMarksAsync(bool setting, bool row)
    {
        _setting = setting;
        _row = row;
        await StoreMarkAsync(row);
    }

    public async Task<bool> OwnDoorAcceptsAsync(SignInOwnWay way)
    {
        if (_setting && !await StartsWithMarkerFileAsync())
        {
            return false;
        }

        return way switch
        {
            SignInOwnWay.SignIn => await SignInAsync(),
            SignInOwnWay.Proof => await ProveAsync(),
            SignInOwnWay.RecoveryCode => await SignInWithRecoveryCodeAsync(),
            SignInOwnWay.Setup => await SetUpAsync(),
            _ => throw new ArgumentOutOfRangeException(nameof(way), way, null),
        };
    }

    public async Task<bool> WrongProofIsCheckedAsync(Guid sessionId) =>
        await StepUpAsync(sessionId, WrongPassword) == SecondFactorResult.Refused;

    // A passkey is added in a freshly confirmed session only, so the strongest proof is tried first.
    public async Task<bool> MayAddPasskeyAsync(Guid sessionId)
    {
        await using var renewal = factory.Services.CreateAsyncScope();
        await renewal.ServiceProvider.GetRequiredService<IOwnerSessionRepository>()
            .RenewAuthenticationAsync(sessionId, DateTime.UtcNow, byPasskey: true, CancellationToken.None);
        return await IsFreshAsync(sessionId);
    }

    public async Task<string?> SignedInViaAsync(Guid sessionId) => SessionOrigins.Of((await ReadAsync(sessionId)).AuthMethod);

    public async Task<bool> IsFreshAfterRightProofAsync(Guid sessionId)
    {
        await StepUpAsync(sessionId, AuditusApiFactory.TestOwnerPassword);
        return await IsFreshAsync(sessionId);
    }

    public IEnumerable<Endpoint> Endpoints => factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;

    // The session of an emergency link is restricted and never fresh: a policy that asks for either refuses it before the route, and on
    // the library's routes the app's own filter does where the library closes them. No request is sent: the filter is asked what it closes.
    public Task<bool> IsRefusedAsync(Guid sessionId, Endpoint endpoint) => Task.FromResult(
        endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => data.Policy
            is UnrestrictedSessionRequirement.PolicyName or UnrestrictedSessionRequirement.SessionPolicyName
            or FreshSignInRequirement.PolicyName)
        || (endpoint.Metadata.GetMetadata<EmergencyLinkRouteMetadata>() is not null && KcEndpointKindPolicies.ClosedToEmergencyLink(endpoint)));

    public async Task<bool> OwnSignInEndsEmergencyLinksAsync()
    {
        var link = new EmergencyLink
        {
            Id = Guid.NewGuid(),
            ValueHash = Guid.NewGuid().ToString("N"),
            CreatedUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.Add(EmergencyLinkRules.LinkLifetime),
        };
        await using (var context = TestDatabase.CreateContext())
        {
            context.Add(link);
            await context.SaveChangesAsync();
        }

        await OpenOwnAsync();
        await using var check = TestDatabase.CreateContext();
        return await check.Set<EmergencyLink>().AnyAsync(row => row.Id == link.Id && row.InvalidatedUtc != null);
    }

    private async Task<bool> StartsWithMarkerFileAsync()
    {
        await using var start = factory.Services.CreateAsyncScope();
        try
        {
            await ActivatorUtilities.CreateInstance<SignInAtHouseStartCheck>(start.ServiceProvider, markerPath)
                .RunAsync(CancellationToken.None);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private async Task<bool> SignInAsync(string? recoveryCode = null)
    {
        var totpCode = recoveryCode is null ? await NextCodeAsync() : null;
        return (await SendAsync(new LoginOwnerCommand(AuditusApiFactory.TestOwnerPassword, Device, null, totpCode, recoveryCode))).Result
            == OwnerLoginResult.SignedIn;
    }

    private async Task<string?> NextCodeAsync() => internet is null ? null : await internet.NextCodeAsync();

    // The session has to be an own one, which opens only without the stored mark.
    private async Task<bool> ProveAsync()
    {
        await StoreMarkAsync(false);
        var session = await OpenOwnAsync();
        await StoreMarkAsync(_row);
        return await StepUpAsync(session, AuditusApiFactory.TestOwnerPassword) == SecondFactorResult.Done;
    }

    // Without an authenticator the local mode signs in with the password alone and never looks at the code; the owner of the internet mode
    // has one already, which has to stay.
    private async Task<bool> SignInWithRecoveryCodeAsync()
    {
        var code = RecoveryCodes.Generate()[0];
        await using (var context = TestDatabase.CreateContext())
        {
            context.OwnerRecoveryCodes.Add(new OwnerRecoveryCode
            {
                Id = Guid.NewGuid(),
                OwnerId = SingleRowIds.OwnerAccount,
                CodeHash = factory.Services.GetRequiredService<IOwnerPasswordHasher>().Hash(RecoveryCodes.Normalize(code)!),
                CreatedUtc = DateTime.UtcNow,
            });
            await context.SaveChangesAsync();
            if (internet is null)
            {
                await context.OwnerAccounts.ExecuteUpdateAsync(setters => setters
                    .SetProperty(owner => owner.ProtectedTotpSecret, StoredSecret)
                    .SetProperty(owner => owner.TotpEnrolledUtc, DateTime.UtcNow));
            }
        }

        var accepted = await SignInAsync(code);
        if (internet is null)
        {
            await TestDatabase.ClearSecondFactorAsync();
            return accepted;
        }

        await using var cleanup = TestDatabase.CreateContext();
        await cleanup.OwnerRecoveryCodes.ExecuteDeleteAsync();
        return accepted;
    }

    // With the stored mark there is an owner row, which carries it; without it the setup has to find none.
    private async Task<bool> SetUpAsync()
    {
        if (_row)
        {
            return await SendSetupAsync();
        }

        await using var context = TestDatabase.CreateContext();
        var owner = await context.OwnerAccounts.AsNoTracking().SingleAsync();
        var sessions = await context.OwnerSessions.AsNoTracking().ToListAsync();
        await TestDatabase.RemoveOwnerAsync();
        var accepted = await SendSetupAsync();
        await TestDatabase.RemoveOwnerAsync();
        context.Add(owner);
        context.AddRange(sessions);
        await context.SaveChangesAsync();
        return accepted;
    }

    private async Task<bool> SendSetupAsync()
    {
        var command = internet is null
            ? new SetupOwnerCommand(AuditusApiFactory.TestOwnerPassword, Device)
            : await NewInternetSetupAsync(internet.SetupCode);
        return (await SendAsync(command)).Result == SetupOwnerResult.Created;
    }

    // While an owner exists the first step starts nothing, and the setup itself has to refuse too.
    private async Task<SetupOwnerCommand> NewInternetSetupAsync(string setupCode)
    {
        var enrolment = (await SendAsync(new StartSetupTotpEnrolmentCommand(setupCode, Device))).Enrolment;
        return new SetupOwnerCommand(
            AuditusApiFactory.TestOwnerPassword,
            Device,
            setupCode,
            enrolment?.EnrolmentId,
            enrolment is null ? null : InternetOwnerProof.CodeOf(enrolment.Base32Secret));
    }

    private async Task<SecondFactorResult> StepUpAsync(Guid sessionId, string password)
    {
        var method = (await ReadAsync(sessionId)).AuthMethod;
        return (await SendAsync(new StepUpOwnerCommand(password, await NextCodeAsync(), sessionId, method, Device))).Result;
    }

    private async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        await using var handling = factory.Services.CreateAsyncScope();
        return await handling.ServiceProvider.GetRequiredService<IMediator>().Send(request, CancellationToken.None);
    }

    private static Task StoreMarkAsync(bool marked) => OwnerMoveMark.SetAsync(marked ? OwnDoorMarks.AtHouse : null);

    private static async Task<OwnerSession> ReadAsync(Guid sessionId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerSessions.AsNoTracking().SingleAsync(session => session.Id == sessionId);
    }
}
