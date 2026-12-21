// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Jint;
using Jint.Native;
using Jint.Native.Object;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// Copies a value the script hands to the host (a call's arguments, a run's result) into plain JSON, once, so the host never works on a
/// live script object afterwards. Only null, booleans, finite numbers, strings, arrays and the own enumerable string-keyed properties
/// of objects are copied (undefined and functions are left out of objects and become null in arrays); getters run under the run's
/// limits. Deeper than <see cref="MaxDepth"/>, longer than <see cref="MaxItems"/> items or over <see cref="MaxBytes"/> ends the run as
/// failed. The walk recurses at most <see cref="MaxDepth"/> levels, so a deeply nested script value cannot exhaust the stack.
/// </summary>
internal static class PluginJsSnapshot
{
    internal const int MaxDepth = 16;
    internal const int MaxItems = 10_000;
    internal const int MaxBytes = 4 * 1024 * 1024;

    private const string LengthProperty = "length";

    internal static JsonDocument Of(JsValue value)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { MaxDepth = MaxDepth + 1 }))
        {
            Write(writer, value, 0);
        }

        return JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = MaxDepth + 1 });
    }

    private static void Write(Utf8JsonWriter writer, JsValue value, int depth)
    {
        if (depth > MaxDepth)
        {
            throw Failed();
        }

        EnsureSize(writer);

        switch (value)
        {
            case JsString text:
                var characters = text.ToString();
                if (characters.Length > MaxBytes)
                {
                    throw Failed();
                }

                writer.WriteStringValue(characters);
                return;
            case JsNumber number:
                var real = JsValueExtensions.AsNumber(number);
                if (double.IsFinite(real))
                {
                    writer.WriteNumberValue(real);
                }
                else
                {
                    writer.WriteNullValue();
                }

                return;
            case JsBoolean flag:
                writer.WriteBooleanValue(JsValueExtensions.AsBoolean(flag));
                return;
            case JsArray array:
                WriteArray(writer, array, depth);
                return;
            case ObjectInstance obj when !JsValueExtensions.IsCallable(obj):
                WriteObject(writer, obj, depth);
                return;
            default:
                writer.WriteNullValue();
                return;
        }
    }

    private static void WriteArray(Utf8JsonWriter writer, JsArray array, int depth)
    {
        var length = JsValueExtensions.AsNumber(array.Get(LengthProperty));
        if (length > MaxItems)
        {
            throw Failed();
        }

        writer.WriteStartArray();
        for (var index = 0; index < (int)length; index++)
        {
            Write(writer, array.Get(index), depth + 1);
        }

        writer.WriteEndArray();
        EnsureSize(writer);
    }

    private static void WriteObject(Utf8JsonWriter writer, ObjectInstance obj, int depth)
    {
        var keys = obj.GetOwnPropertyKeys(Jint.Runtime.Types.String);
        if (keys.Count > MaxItems)
        {
            throw Failed();
        }

        writer.WriteStartObject();
        foreach (var key in keys)
        {
            var descriptor = obj.GetOwnProperty(key);
            if (!descriptor.Enumerable)
            {
                continue;
            }

            var item = obj.Get(key);
            if (item.IsUndefined() || JsValueExtensions.IsCallable(item))
            {
                continue;
            }

            writer.WritePropertyName(key.ToString());
            Write(writer, item, depth + 1);
        }

        writer.WriteEndObject();
        EnsureSize(writer);
    }

    private static void EnsureSize(Utf8JsonWriter writer)
    {
        if (writer.BytesPending + writer.BytesCommitted > MaxBytes)
        {
            throw Failed();
        }
    }

    private static PluginRunEndedException Failed() => new(PluginRunOutcome.Failed);
}
