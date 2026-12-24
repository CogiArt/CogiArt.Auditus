// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// Values of the <c>code</c> member of a problem response, for refusals whose status alone does not say what happened.
/// </summary>
public static class ProblemCodes
{
    public const string Member = "code";
    public const string AccessDataMoved = "access-data-moved";
}
