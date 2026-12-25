// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The owner of the internet mode with an authenticator, and the codes that prove it. The owner is stored without the setup, so the setup
/// code of the running application stays usable for a test of the setup itself.
/// </summary>
/// <param name="factory">The running application, in the internet mode</param>
/// <param name="setupCodeFile">The file the application wrote its setup code to</param>
internal sealed class InternetOwnerProof(AuditusApiFactory factory, string setupCodeFile)
{
    private readonly byte[] _secret = Totp.NewSecret();

    /// <summary>The code, read before the first setup uses it up and deletes the file.</summary>
    internal string SetupCode { get; private set; } = string.Empty;

    /// <summary>Starts the application, which writes its setup code while there is no owner, and then stores the owner.</summary>
    internal async Task StoreOwnerAsync()
    {
        var now = DateTime.UtcNow;
        await using var scope = factory.Services.CreateAsyncScope();
        SetupCode = (await File.ReadAllTextAsync(setupCodeFile)).Trim();
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = scope.ServiceProvider.GetRequiredService<IOwnerPasswordHasher>().Hash(AuditusApiFactory.TestOwnerPassword),
            ProtectedTotpSecret = scope.ServiceProvider.GetRequiredService<ISecretProtector>().Protect(Base32.Encode(_secret)),
            TotpEnrolledUtc = now,
            CreatedUtc = now,
            PasswordChangedUtc = now,
        });
        await context.SaveChangesAsync();
    }

    /// <returns>A code the application still accepts: it takes one time step only once, and a test does not wait for the next</returns>
    internal async Task<string> NextCodeAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await context.OwnerAccounts.ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.TotpLastStep, (long?)null));
        return CodeOf(_secret);
    }

    /// <param name="base32Secret">The secret of an authenticator that is being set up</param>
    internal static string CodeOf(string base32Secret) =>
        Base32.TryDecode(base32Secret, out var secret) ? CodeOf(secret) : throw new ArgumentException("Not Base32.", nameof(base32Secret));

    private static string CodeOf(byte[] secret) => Totp.Code(secret, Totp.StepAt(DateTime.UtcNow));
}
