// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// One page of the sign-in log and, apart, the newest events that matter, each the newest first.
/// </summary>
/// <param name="Items">The rows of the page</param>
/// <param name="TotalCount">All rows of the log</param>
/// <param name="Page">The page, from 1</param>
/// <param name="PageSize">Rows per page</param>
/// <param name="Important">The events that matter, not paged: the same with every page</param>
public sealed record SignInEventListResource(
    List<SignInEventResource> Items,
    int TotalCount,
    int Page,
    int PageSize,
    List<SignInEventResource> Important);
