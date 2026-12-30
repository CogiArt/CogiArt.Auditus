// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;

namespace CogiArt.Auditus.Api.Infrastructure.Security;

/// <summary>
/// The voice of the shared settings, read from the speech section over the link root made. It applies while that link counts. An
/// other app that cannot be reached or an answer without a known voice leaves the last received value; a link that ended and a
/// section that is not granted or not offered drop it. Nothing is stored, and the call never leaves this machine.
/// </summary>
/// <param name="memory">The voice last received</param>
/// <param name="links">The link that counts</param>
/// <param name="protector">Opens token and link key</param>
/// <param name="client">Talks to the other app</param>
public sealed class HouseVoice(
    HouseVoiceMemory memory, HouseLinkReader links, AppLinkSecretProtector protector, AppLinkSourceClient client) : IHouseVoice
{
    public async Task<string?> CurrentAsync(CancellationToken cancellationToken) =>
        memory.Held is { } held && (await links.ReadAsync(cancellationToken))?.LinkId == held.LinkId ? held.Voice : null;

    public async Task<bool> RefreshAsync(CancellationToken cancellationToken)
    {
        if (await links.ReadAsync(cancellationToken) is not { } link)
        {
            memory.Clear();
            return false;
        }

        var token = protector.Unprotect(link.ProtectedToken);
        var linkKey = protector.Unprotect(link.ProtectedLinkKey);
        if (token is null || linkKey is null)
        {
            return false;
        }

        var result = await client.FetchSectionAsync(
            link.SourceAddress, Encoding.UTF8.GetString(token), link.LinkId, linkKey, AppLinkProtocol.SpeechSection,
            contentTag: null, thisMachineOnly: true, cancellationToken);
        if (result.NotKnown || result.Answer?.State is
                AppLinkAnswerStates.Revoked or AppLinkAnswerStates.NotGranted or AppLinkAnswerStates.NotOffered)
        {
            memory.Clear();
        }
        else if (result.Answer is { State: AppLinkAnswerStates.Content, Content: { } content } && VoiceOf(content) is { } voice)
        {
            memory.Keep(link.LinkId, voice);
        }

        return result.Unreachable && memory.Held?.LinkId != link.LinkId;
    }

    private static string? VoiceOf(byte[] content)
    {
        try
        {
            var voice = JsonSerializer.Deserialize<HouseSpeechContent>(content, AppLinkJson.Options)?.ReplyVoice;
            return voice is not null && SpeechVoiceIds.All.Contains(voice, StringComparer.Ordinal) ? voice : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
