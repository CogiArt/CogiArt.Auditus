// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>The prompts and the answer of the mail processing without masking, as a local model gets and gives them.</summary>
internal static class PlainPrompt
{
    internal const string LocalBaseUrl = "http://localhost:11434/v1/";

    internal static string Mail(SourceMessage message) => DistillerPrompt.UserText(message, PromptMask.None);

    internal static string Chat(SourceMessage message) => ChatDistillerPrompt.UserText(message, PromptMask.None);

    internal static string Bulk(SourceMessage message) => BulkRelevancePrompt.UserText(message, PromptMask.None);

    internal static bool TryParse(string content, out DistilledNote? note) => DistilledNoteParser.TryParse(content, text => text, out note);
}
