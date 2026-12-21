// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Application.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The body that starts the passkey step of the first setup in the internet mode: the one-time setup code.
/// </summary>
public sealed class SetupPasskeyOptionsInput
{
    [MaxLength(SetupCodeRules.MaxInputLength)]
    public string? SetupCode { get; set; }

    public override string ToString() => nameof(SetupPasskeyOptionsInput);
}
