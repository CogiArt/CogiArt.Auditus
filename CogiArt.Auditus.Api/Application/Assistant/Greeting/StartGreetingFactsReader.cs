// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Resources;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Assistant.Greeting;

/// <summary>
/// Counts the facts of a full greeting. The notes come only through the model-facing repositories, so a note excluded from AI and a
/// note of a notify-only account are not counted; a day is the installation's day. The new notes are exactly the ones the briefing
/// ("since your last visit") counts: the open notes written after the briefing's window start (<see cref="BriefingWindowRule.SinceUtc"/>
/// of the server's mark of the owner's last look), so the greeting and the briefing panel never disagree. The other numbers are about all
/// open notes, not only the new ones; "urgent" is an importance of 4 or more (the briefing's urgent group of new notes also takes a
/// deadline today or earlier). The two hints about accounts come from the open,
/// due situations of the owner notifications overview (a fetch failure is due only after it lasted for hours, a lost sign-in at once),
/// which holds counts and dates only. Numbers and one yes/no only: no name, account, sender or note text is read here.
/// </summary>
/// <param name="notes">Counts the notes the assistant may see</param>
/// <param name="briefing">Keeps the mark of the owner's last look and counts the new notes of the briefing</param>
/// <param name="overview">Reads the owner notifications that are open and due, grouped by kind</param>
/// <param name="clock">Names the installation's day and the current instant</param>
public sealed class StartGreetingFactsReader(
    IAssistantReadRepository notes,
    IBriefingRepository briefing,
    IRequestHandler<ListOpenOwnerNotificationsQuery, OwnerNotificationOverview> overview,
    IAuditusClock clock)
{
    public async Task<StartGreetingFacts> ReadAsync(CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var tomorrow = today.AddDays(1);
        var open = new AssistantNoteQuery { State = NoteStateFilter.Open };
        var sinceUtc = BriefingWindowRule.SinceUtc(await briefing.FindSeenUtcAsync(cancellationToken), clock.UtcNow);
        var newNotes = await briefing.CountNewNotesAsync(sinceUtc, cancellationToken);
        var openNotes = await notes.CountNotesAsync(open, cancellationToken);
        var dueToday = await notes.CountNotesAsync(open with { DeadlineFrom = today, DeadlineBefore = tomorrow }, cancellationToken);
        var dueTomorrow = await notes.CountNotesAsync(
            open with { DeadlineFrom = tomorrow, DeadlineBefore = tomorrow.AddDays(1) }, cancellationToken);
        var overdue = await notes.CountNotesAsync(open with { DeadlineBefore = today }, cancellationToken);
        var urgent = await notes.CountNotesAsync(open with { MinImportance = StartGreetingDefaults.UrgentFromImportance }, cancellationToken);

        var groups = (await overview.Handle(new ListOpenOwnerNotificationsQuery(), cancellationToken)).Groups;
        return new StartGreetingFacts(
            newNotes,
            openNotes,
            dueToday,
            dueTomorrow,
            overdue,
            urgent,
            groups.Where(group => group.Kind == OwnerNotificationKind.FetchFailing).Sum(group => group.Count),
            groups.Any(group => group.Kind == OwnerNotificationKind.SignInLost && group.Count > 0));
    }
}
