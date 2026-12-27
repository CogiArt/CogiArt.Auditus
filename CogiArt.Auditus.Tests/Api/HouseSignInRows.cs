// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>The rows the library keeps for a session that came from a sign-in at another app, as a finished sign-in leaves them.</summary>
internal static class HouseSignInRows
{
    private const string UnreachableAddress = "http://127.0.0.1:59999/";
    private const string SourceName = "house of the tests";
    private const int SecretCharacters = 32;

    /// <summary>Connects this installation and ties the session to the connection.</summary>
    /// <param name="sessionId">The owner session that counts as derived</param>
    /// <param name="nowUtc">The moment the other app last confirmed the session</param>
    /// <param name="protector">Protects the secrets of the connection; without it they cannot be opened, so the other app is never called</param>
    /// <param name="state">The state of the connection</param>
    /// <param name="secretText">The token and link key of the connection, as ASCII; null for a random one</param>
    /// <returns>The id of the connection</returns>
    internal static async Task<Guid> SeedAsync(
        Guid sessionId, DateTime nowUtc, AppLinkSecretProtector? protector = null, AppLinkLinkState state = AppLinkLinkState.Active,
        string? secretText = null)
    {
        var linkId = Guid.NewGuid();
        var secret = protector?.Protect(Encoding.ASCII.GetBytes(secretText ?? RandomNumberGenerator.GetHexString(SecretCharacters)));
        await using var context = TestDatabase.CreateContext();
        context.Add(new AppLinkSource
        {
            Id = AppLinkSource.SingleId, LinkId = linkId, SourceAddress = UnreachableAddress, SourceName = SourceName, State = state,
            ProtectedToken = secret, ProtectedLinkKey = secret,
        });
        context.Add(new SignInDerivedSession
        {
            SessionId = sessionId, LinkId = linkId, AttemptId = Guid.NewGuid(), Kind = SignInKind.Open, VerifierHash = "verifier-hash",
            ProtectedReference = protector?.Protect(Encoding.ASCII.GetBytes(SignInSessionReference.Create())) ?? "reference", ConfirmedUtc = nowUtc, SourceEndsUtc = nowUtc.AddDays(1), AskedUtc = nowUtc,
        });
        await context.SaveChangesAsync();
        return linkId;
    }
}
