// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.ChannelPlugins;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// Sends one <see cref="PluginRequestPlan"/> through the shared named client (<see cref="ChannelPluginHttpConstants.HttpClientName"/>)
/// with the plan's allow-list bound to the request, so <see cref="ReadOnlyRequestGuardHandler"/> checks method, host, path, query and
/// body again before a connection opens. It ends the run itself (design section 3): 401 as sign-in required, 429 as rate limited
/// (with the numeric <c>Retry-After</c>), a redirect, a 5xx, a transport failure, a timeout or an answer over
/// <see cref="ChannelPluginLimits.MaxAnswerBytes"/> as unavailable, a refused request or an answer that repeats a secret as failed. Every other status reaches
/// the script with the JSON text of a JSON body (null for any other or invalid body). Only a cancellation by the caller propagates.
/// Nothing here logs.
/// </summary>
/// <param name="clients">Creates the guarded client (the web host's factory, or a standalone one around a replay transport)</param>
public sealed class PluginHttpGateway(IHttpClientFactory clients)
{
    private const string HttpsPrefix = "https://";
    private const int MinServerError = 500;

    internal async Task<PluginHttpReply> SendAsync(PluginRequestPlan plan, PluginSecretValues secrets, CancellationToken cancellationToken)
    {
        using var client = clients.CreateClient(ChannelPluginHttpConstants.HttpClientName);
        using var request = new HttpRequestMessage(plan.Method == PluginRouteMethod.Post ? HttpMethod.Post : HttpMethod.Get, BuildUri(plan));
        request.Options.Set(ReadOnlyRequestGuardHandler.AllowListOption, plan.AllowList);
        request.Headers.Authorization = plan.Authorization;
        if (plan.Header is { } header && !request.Headers.TryAddWithoutValidation(header.Key, header.Value))
        {
            throw new PluginRunEndedException(PluginRunOutcome.Failed);
        }

        if (plan.Body is { } body)
        {
            request.Content = new ByteArrayContent(body);
            request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(MediaTypeNames.Application.Json);
        }

        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            using var bodyLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            bodyLimit.CancelAfter(client.Timeout);
            return await ReadAsync(response, secrets, bodyLimit.Token);
        }
        catch (ReadOnlyRequestRefusedException)
        {
            throw new PluginRunEndedException(PluginRunOutcome.Failed);
        }
        catch (Exception exception) when (exception is not PluginRunEndedException
            && !(exception is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            throw new PluginRunEndedException(PluginRunOutcome.Unavailable);
        }
    }

    private static Uri BuildUri(PluginRequestPlan plan) => new(HttpsPrefix + plan.Host + plan.PathAndQuery, UriKind.Absolute);

    private static async Task<PluginHttpReply> ReadAsync(HttpResponseMessage response, PluginSecretValues secrets, CancellationToken cancellationToken)
    {
        var status = (int)response.StatusCode;
        switch (response.StatusCode)
        {
            case HttpStatusCode.Unauthorized:
                throw new PluginRunEndedException(PluginRunOutcome.SignInRequired);
            case HttpStatusCode.TooManyRequests:
                throw new PluginRunEndedException(PluginRunOutcome.RateLimited, BoundedJsonResponse.RetryAfterOf(response));
            case >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest:
                throw new PluginRunEndedException(PluginRunOutcome.Unavailable);
        }

        if (status >= MinServerError)
        {
            throw new PluginRunEndedException(PluginRunOutcome.Unavailable);
        }

        if (response.Content.Headers.ContentLength > ChannelPluginLimits.MaxAnswerBytes)
        {
            throw new PluginRunEndedException(PluginRunOutcome.Unavailable);
        }

        await using var buffer = await BoundedJsonResponse.ReadBoundedAsync(response, ChannelPluginLimits.MaxAnswerBytes, cancellationToken)
            ?? throw new PluginRunEndedException(PluginRunOutcome.Unavailable);
        if (!string.Equals(response.Content.Headers.ContentType?.MediaType, MediaTypeNames.Application.Json, StringComparison.OrdinalIgnoreCase)
            || buffer.Length == 0)
        {
            return new PluginHttpReply(status, null);
        }

        var text = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        if (secrets.Values.Any(secret => secret.Length >= ChannelPluginHttpConstants.MinEchoCheckChars
            && text.Contains(secret, StringComparison.Ordinal)))
        {
            throw new PluginRunEndedException(PluginRunOutcome.Failed);
        }

        return new PluginHttpReply(status, IsJson(buffer) ? text : null);
    }

    private static bool IsJson(MemoryStream buffer)
    {
        try
        {
            using var document = JsonDocument.Parse(
                buffer.GetBuffer().AsMemory(0, (int)buffer.Length), new JsonDocumentOptions { MaxDepth = ChannelPluginHttpConstants.MaxJsonDepth });
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
