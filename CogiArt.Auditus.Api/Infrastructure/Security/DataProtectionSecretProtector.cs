// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using Microsoft.AspNetCore.DataProtection;

namespace CogiArt.Auditus.Api.Infrastructure.Security;

/// <summary>
/// Encrypts stored credentials with ASP.NET Core Data Protection. The key ring lives outside the
/// database, so a leaked database dump does not reveal the credentials.
/// </summary>
/// <param name="provider">Data protection provider whose key ring is configured at startup</param>
public sealed class DataProtectionSecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    private const string Purpose = "CogiArt.Auditus.Secrets.v1";

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    public string Protect(string plainText) => _protector.Protect(plainText);

    public string Unprotect(string protectedText) => _protector.Unprotect(protectedText);
}