// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using System.Text;

namespace CogiArt.Auditus.Tests.ChannelPlugins;

/// <summary>
/// Builds channel plugin packages for tests: a valid manifest and script, and ZIPs of any entries.
/// </summary>
internal static class PluginZip
{
    internal const string Script = "export function check(ctx) { return { userId: 'u1', userName: 'Owner' }; }\n"
        + "export function read(ctx) { return { messages: [], state: null, complete: true }; }\n"
        + "export function readOne(ctx, id) { return null; }\n";

    internal const string Manifest = """
        {
          "format": 1,
          "type": "channel",
          "id": "hacker-news",
          "version": "1.0.0",
          "name": "Hacker News (example)",
          "description": "Replies to your posts",
          "author": "Klacks",
          "homepage": "https://example.org",
          "licence": "AGPL-3.0-only",
          "minAuditusApi": 1,
          "fields": [
            { "key": "server", "type": "host", "label": "Server", "required": true },
            { "key": "user", "type": "text", "label": "User name", "required": true, "maxLength": 100 },
            { "key": "token", "type": "secret", "label": "Access token", "help": "Where to get it", "required": true }
          ],
          "routes": [
            { "name": "item", "method": "GET", "host": "hacker-news.firebaseio.com", "path": "/v0/item/{id}.json", "query": [], "auth": "none" },
            { "name": "list", "method": "POST", "host": "{server}", "path": "/api/list", "body": ["limit"], "auth": "token", "reason": "The API reads by POST" }
          ],
          "auth": { "token": { "type": "bearer", "secret": "token" } },
          "openLink": "https://news.ycombinator.com/item?id={id}"
        }
        """;

    // A ZIP stores the time of every entry; with the current time two builds of the same package differ now and then.
    private static readonly DateTimeOffset EntryTime = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    internal static Dictionary<string, byte[]> ValidEntries() => new(StringComparer.Ordinal)
    {
        ["manifest.json"] = Encoding.UTF8.GetBytes(Manifest),
        ["plugin.js"] = Encoding.UTF8.GetBytes(Script),
    };

    internal static byte[] Valid() => Build(ValidEntries());

    internal static byte[] WithManifest(string manifest)
    {
        var entries = ValidEntries();
        entries["manifest.json"] = Encoding.UTF8.GetBytes(manifest);
        return Build(entries);
    }

    internal static byte[] Build(IEnumerable<KeyValuePair<string, byte[]>> entries)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
                entry.LastWriteTime = EntryTime;
                using var stream = entry.Open();
                stream.Write(content);
            }
        }

        return buffer.ToArray();
    }
}
