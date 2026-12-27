// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// One write route of a controller, found by reflection.
/// </summary>
/// <param name="Method">The HTTP method</param>
/// <param name="Template">The route template, as <c>api/...</c></param>
/// <param name="Anonymous">True when the action allows anonymous requests</param>
/// <param name="Unrestricted">True when one of its policies needs an unrestricted session</param>
/// <param name="RefusesEmergencyLink">True when the route itself refuses the session of an emergency link</param>
/// <param name="NeedsFreshSignIn">True when one of its policies needs a fresh sign-in, which the session of an emergency link
/// never has</param>
/// <param name="AsksWhenSendingMore">True when the route asks for a fresh sign-in only for a change that sends content somewhere new</param>
public sealed record WriteRoute(
    string Method, string Template, bool Anonymous, bool Unrestricted, bool RefusesEmergencyLink, bool NeedsFreshSignIn,
    bool AsksWhenSendingMore)
{
    public string Key => $"{Method} {Template}";

    public override string ToString() => Key;
}
