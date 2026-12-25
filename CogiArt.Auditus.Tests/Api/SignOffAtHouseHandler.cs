// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.AppLink.SignIn;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The other app for a sign-out: it notes that the sign-out arrived and holds its answer until the test lets it go.
/// </summary>
/// <param name="answer">The status of every answer</param>
internal sealed class SignOffAtHouseHandler(HttpStatusCode answer = HttpStatusCode.ServiceUnavailable) : HttpMessageHandler
{
    private readonly TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when the sign-out reached the other app.</summary>
    public Task Arrived => _arrived.Task;

    public void Release() => _released.TrySetResult();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri!.AbsolutePath.EndsWith(SignInRoutes.SignOff, StringComparison.Ordinal))
        {
            _arrived.TrySetResult();
            await _released.Task.WaitAsync(cancellationToken);
        }

        return new HttpResponseMessage(answer);
    }
}
