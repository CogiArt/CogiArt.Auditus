// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The optional body of replacing the authenticator and of new recovery codes: a current code of the authenticator in use, needed by
/// <see cref="Services.CurrentCodeRule"/>.
/// </summary>
public sealed class CurrentTotpCodeInput
{
    [MaxLength(TotpDefaults.InputLength)]
    public string? CurrentCode { get; set; }
}