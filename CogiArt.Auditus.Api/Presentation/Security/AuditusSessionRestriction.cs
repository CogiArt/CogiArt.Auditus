// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Common.Api.Auth;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Tells the library how far the session of a request is restricted, as Auditus' own session rows say it
/// (<see cref="OwnerSessionFeature"/>): the session of an emergency link, a session of the recovery way, or none.
/// </summary>
public sealed class AuditusSessionRestriction : IAppSessionRestriction
{
    /// <summary>Registers the answer; the library asks for it before it takes Auditus' own sessions.</summary>
    /// <param name="services">The application's services, before <c>AddCogiArtCommon</c></param>
    public static void Register(IServiceCollection services) =>
        services.AddScoped<IAppSessionRestriction, AuditusSessionRestriction>();

    public ValueTask<KcSessionRestriction> OfAsync(HttpContext http) =>
        ValueTask.FromResult(OwnerSessionFeature.Of(http) switch
        {
            { AuthMethod: OwnerAuthMethod.EmergencyLink } => KcSessionRestriction.EmergencyLink,
            { RecoveryRestricted: true } => KcSessionRestriction.Recovery,
            _ => KcSessionRestriction.None,
        });
}
