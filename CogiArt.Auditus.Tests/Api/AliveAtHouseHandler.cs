// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The other app that answers every question about a session with "it holds", sealed as the library seals it.
/// </summary>
internal sealed class AliveAtHouseHandler : HttpMessageHandler
{
    public const string LinkKey = "0123456789abcdef0123456789abcdef";

    private static readonly TimeSpan Remaining = TimeSpan.FromHours(1);
    private int _questions;

    public Guid LinkId { get; set; }

    /// <summary>How often the other app was asked.</summary>
    public int Questions => _questions;

    public void ResetQuestions() => Interlocked.Exchange(ref _questions, 0);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!request.RequestUri!.AbsolutePath.EndsWith(SignInRoutes.Status, StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        Interlocked.Increment(ref _questions);
        var body = (await request.Content!.ReadFromJsonAsync<SignInStatusRequest>(cancellationToken))!;
        var number = Base64Url.DecodeFromChars(request.Headers.GetValues(AppLinkRoutes.RequestNumberHeader).Single());
        var context = new SignInAnswerContext(LinkId, SignInKind.Open, body.AttemptId, body.SessionReference, number);
        var answer = SignInAnswers.Seal(
            SignInAnswerPurpose.Status, Encoding.ASCII.GetBytes(LinkKey), context, SignInResult.Alive(null, Remaining, null, false));
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(answer) };
    }
}
