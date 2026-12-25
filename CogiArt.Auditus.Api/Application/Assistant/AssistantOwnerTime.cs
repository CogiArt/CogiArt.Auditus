// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Turns the UTC instants of a skill result into the owner's local time before the chat model sees it, so the model never has to
/// convert a time and never takes UTC for local time. Every property whose name ends in "Utc" loses that ending and carries the time
/// with the offset that applied at that instant. Times cross this one point only; connected tools keep the UTC values and names.
/// @param node - The masked result tree
/// @param clock - The clock of the installation, which knows the owner's time zone
/// </summary>

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Api.Application.Assistant;

internal static class AssistantOwnerTime
{
    private const string UtcSuffix = "Utc";

    internal static DateTimeOffset At(IAuditusClock clock, DateTime utc)
    {
        var local = DateTime.SpecifyKind(clock.GetLocalTime(utc), DateTimeKind.Unspecified);
        return new DateTimeOffset(local, local - DateTime.SpecifyKind(utc, DateTimeKind.Unspecified));
    }

    internal static JsonNode? Localise(JsonNode? node, IAuditusClock clock)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                var copy = new JsonObject();
                foreach (var (name, value) in jsonObject)
                {
                    if (name.EndsWith(UtcSuffix, StringComparison.Ordinal))
                    {
                        copy[name[..^UtcSuffix.Length]] = LocaliseInstant(value, clock);
                    }
                    else
                    {
                        copy[name] = Localise(value, clock);
                    }
                }

                return copy;
            case JsonArray jsonArray:
                return new JsonArray([.. jsonArray.Select(item => Localise(item, clock))]);
            default:
                return node?.DeepClone();
        }
    }

    private static JsonNode? LocaliseInstant(JsonNode? value, IAuditusClock clock) =>
        value is JsonValue instant && instant.GetValueKind() == JsonValueKind.String
            && DateTime.TryParse(
                instant.Deserialize<JsonElement>().GetString(), CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc)
                ? JsonValue.Create(At(clock, utc).ToString(AssistantSkillConstants.LocalTimestampFormat, CultureInfo.InvariantCulture))
                : value?.DeepClone();
}
