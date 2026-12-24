// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Exceptions;

/// <summary>
/// A change of the access data was not written because the access data moved after the request read it, while the asking session
/// still counts. Answered as 409 with the code <see cref="Constants.ProblemCodes.AccessDataMoved"/>
/// (<c>RequestErrorHandlingSetup</c>); an ended session is not this case, it is answered as without a session.
/// </summary>
public sealed class AccessDataMovedException : Exception;
