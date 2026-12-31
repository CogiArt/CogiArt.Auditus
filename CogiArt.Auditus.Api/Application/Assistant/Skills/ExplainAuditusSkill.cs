// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Resources;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Assistant.Skills;

/// <summary>
/// Explains Auditus itself: returns the knowledge nugget of one topic from a fixed list. The topic is an enum, never free text, and
/// the nugget is Auditus' own text, so it does not pass the masking dictionary. Read-only.
/// </summary>
/// <param name="knowledge">The embedded knowledge nuggets</param>
public sealed class ExplainAuditusSkill(AuditusKnowledgeCatalogue knowledge) : IAssistantSkill
{
    private const string Text =
        "Explain Auditus itself (what the assistant can do, what goes to the model, pseudonymisation, history, notes and their states, the keyboard on the notes page, retention, AI exclusion, token budget (\"KI-Tagesbudget\"), sources, Microsoft mailboxes and their built-in sign-in, the channel setup guide, the setup playbooks and what happens when a setup step fails (the safety net), automatic reading and its interval, passes, the first read of a new account and the stored and given-up messages, own application ids and access keys (Microsoft \"Erweitert\", Telegram api_id and api_hash, the own Slack or Mastodon app), the explain icon, what each command icon means, the notifications to the owner, the sign-in locks and lifting them, external AI tools that connect to Auditus, the liability and warranty notice, channel plugins and what protects the owner when one is installed, Auditus on a Windows PC: starting it from the Start menu, the setup code of the first start, the data folder, uninstalling and the reset script). Use it for every question about how Auditus works.";

    private const string TopicText = "The topic to explain.";

    public string Name => AssistantSkillNames.ExplainAuditus;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters { get; } =
    [
        new(
            AssistantSkillParameterNames.Topic, TopicText, SkillParameterType.Enum, true,
            Enum.GetValues<AuditusKnowledgeTopic>().Select(knowledge.NameOf).ToList()),
    ];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Read;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var name = SkillParameterReader.Read<string>(parameters, AssistantSkillParameterNames.Topic)?.Trim().ToLowerInvariant();
        return Task.FromResult(
            knowledge.TryParse(name, out var topic)
                ? SkillResult.Ok(new AssistantKnowledgeResult(name!, knowledge.Read(topic)), isAuditusAuthored: true)
                : SkillResult.Failure(AssistantSkillErrors.InvalidParameter));
    }
}
