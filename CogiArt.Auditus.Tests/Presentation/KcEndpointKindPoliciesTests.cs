// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Auditus.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Shouldly;

namespace CogiArt.Auditus.Tests.Presentation;

/// <summary>
/// The session rules Auditus attaches to an endpoint of the CogiArt.Common library by its kind: reads and plain writes need the owner
/// session on the endpoint itself (the default policy, no named one, so a missing fallback policy would not open them), a deletion needs an unrestricted session, a secret write an unrestricted session
/// with a fresh sign-in, and a kind this version does not know gets the strictest rule (fail-closed).
/// </summary>
[TestFixture]
public class KcEndpointKindPoliciesTests
{
    private const string Path = "/probe";
    private const KcEndpointKind UnknownKind = (KcEndpointKind)int.MaxValue;

    [TestCase(KcEndpointKind.Read)]
    [TestCase(KcEndpointKind.Write)]
    public void A_read_or_a_plain_write_needs_the_owner_session_on_the_endpoint_itself(KcEndpointKind kind)
    {
        var authorize = AuthorizeDataOf(kind);

        authorize.ShouldNotBeEmpty();
        authorize.Select(data => data.Policy).OfType<string>().ShouldBeEmpty();
    }

    [Test]
    public void A_deletion_needs_an_unrestricted_session()
    {
        PoliciesOf(KcEndpointKind.Destructive).ShouldBe([UnrestrictedSessionRequirement.SessionPolicyName]);
    }

    [Test]
    public void A_secret_write_needs_an_unrestricted_session_with_a_fresh_sign_in()
    {
        PoliciesOf(KcEndpointKind.SecretWrite).ShouldBe([UnrestrictedSessionRequirement.PolicyName]);
    }

    [Test]
    public void A_kind_this_version_does_not_know_gets_the_strictest_rule()
    {
        PoliciesOf(UnknownKind).ShouldBe([UnrestrictedSessionRequirement.PolicyName]);
    }

    private static string[] PoliciesOf(KcEndpointKind kind) =>
        AuthorizeDataOf(kind).Select(data => data.Policy).OfType<string>().ToArray();

    private static IReadOnlyList<IAuthorizeData> AuthorizeDataOf(KcEndpointKind kind)
    {
        var builder = WebApplication.CreateSlimBuilder();
        using var app = builder.Build();
        KcEndpointKindPolicies.Apply(app.MapGet(Path, () => string.Empty), kind);
        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).Single();
        return endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
    }
}
