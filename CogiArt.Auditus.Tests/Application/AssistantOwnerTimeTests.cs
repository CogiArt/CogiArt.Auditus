// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Auditus.Api.Application.Assistant;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Infrastructure.Time;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The times of a skill result as the chat model gets them: in the owner's zone, with the offset of that instant, under names that
/// no longer say UTC.
/// </summary>
[TestFixture]
public class AssistantOwnerTimeTests
{
    private const string Zone = "Europe/Zurich";

    private static readonly AuditusClock Clock = new(TimeProvider.System, Options.Create(new AuditusOptions { TimeZoneId = Zone }));

    [Test]
    public void Every_UTC_instant_becomes_local_time_with_the_offset_of_its_day()
    {
        var result = new JsonObject
        {
            ["items"] = new JsonArray(
                new JsonObject { ["lastSyncUtc"] = JsonValue.Create(new DateTime(2026, 12, 25, 16, 37, 9, DateTimeKind.Utc)) },
                new JsonObject { ["lastSyncUtc"] = "2026-07-01T23:30:00Z" },
                new JsonObject { ["lastSyncUtc"] = null }),
            ["deadline"] = "2026-12-31",
            ["count"] = 3,
        };

        var local = AssistantOwnerTime.Localise(result, Clock)!.ToJsonString();

        local.ShouldBe(
            "{\"items\":[{\"lastSync\":\"2026-12-25T17:37:09\\u002B01:00\"},{\"lastSync\":\"2026-07-02T01:30:00\\u002B02:00\"},"
            + "{\"lastSync\":null}],\"deadline\":\"2026-12-31\",\"count\":3}");
    }

    [Test]
    public void The_local_moment_carries_the_offset_that_applies_then()
    {
        var winter = AssistantOwnerTime.At(Clock, new DateTime(2026, 12, 25, 16, 37, 0, DateTimeKind.Utc));

        winter.Hour.ShouldBe(17);
        winter.Offset.ShouldBe(TimeSpan.FromHours(1));
    }
}
