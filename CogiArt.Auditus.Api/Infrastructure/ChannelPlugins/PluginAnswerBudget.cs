// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// What the answers of one run may hand to the script in all: at most <see cref="ChannelPluginLimits.MaxRunAnswerBytes"/> answer bytes
/// and <see cref="ChannelPluginLimits.MaxRunAnswerValues"/> JSON values. The host parses answers outside the script's memory count, so
/// this budget is what keeps their memory near the script limit. Over it, the run ends as unavailable.
/// </summary>
internal sealed class PluginAnswerBudget
{
    private long _bytes;
    private long _values;

    /// <summary>
    /// Counts one answer body and, when it is JSON, its values.
    /// </summary>
    /// <param name="bytes">The length of the answer body</param>
    /// <param name="document">The parsed answer, or null when it is no JSON</param>
    internal void Charge(long bytes, JsonDocument? document)
    {
        _bytes += bytes;
        if (_bytes > ChannelPluginLimits.MaxRunAnswerBytes)
        {
            throw new PluginRunEndedException(PluginRunOutcome.Unavailable);
        }

        if (document is not null)
        {
            Count(document.RootElement);
        }
    }

    private void Count(JsonElement element)
    {
        if (++_values > ChannelPluginLimits.MaxRunAnswerValues)
        {
            throw new PluginRunEndedException(PluginRunOutcome.Unavailable);
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    Count(item);
                }

                break;
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    Count(property.Value);
                }

                break;
        }
    }
}
