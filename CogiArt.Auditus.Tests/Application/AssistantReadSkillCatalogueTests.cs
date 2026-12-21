// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using CogiArt.Auditus.Api.Application.Assistant;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The ten read skills together form a valid catalogue: exactly these names, all read-only, one function each for the model.
/// </summary>
[TestFixture]
public class AssistantReadSkillCatalogueTests
{
    private static readonly string[] Names =
    [
        "list_notes", "count_notes", "search_notes", "get_note", "get_pipeline_status", "list_accounts", "list_failed_messages", "list_bulk_messages",
        "get_token_budget", "explain_auditus",
    ];

    [Test]
    public void The_ten_skills_form_a_catalogue_with_exactly_the_planned_names_and_all_read_only()
    {
        var repository = Substitute.For<IAssistantReadRepository>();
        IAssistantSkill[] skills =
        [
            new ListNotesSkill(repository, Substitute.For<IAuditusClock>()),
            new CountNotesSkill(repository, Substitute.For<IAuditusClock>()),
            new SearchNotesSkill(repository, Substitute.For<IAuditusClock>()),
            new GetNoteSkill(repository),
            new GetPipelineStatusSkill(Substitute.For<IRequestHandler<GetPipelineStatusQuery, PipelineStatus>>(), repository),
            new ListAccountsSkill(Substitute.For<IRequestHandler<ListSourceAccountsQuery, List<SourceAccountSummary>>>()),
            new ListFailedMessagesSkill(repository),
            new ListBulkMessagesSkill(repository),
            new GetTokenBudgetSkill(Substitute.For<ILlmUsageReader>(), Substitute.For<IAuditusSettingsProvider>(), Substitute.For<IAuditusClock>()),
            new ExplainAuditusSkill(new AuditusKnowledgeCatalogue()),
        ];

        var catalogue = new AssistantSkillCatalogue(skills);

        catalogue.Functions.Select(function => function.Name).ShouldBe(Names);
        catalogue.Skills.ShouldAllBe(skill => skill.IsReadOnly);
        catalogue.Functions.ShouldAllBe(function => !string.IsNullOrWhiteSpace(function.Description));
    }
}
