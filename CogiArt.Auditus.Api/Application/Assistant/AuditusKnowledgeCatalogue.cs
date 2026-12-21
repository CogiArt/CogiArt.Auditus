// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Assistant;

/// <summary>
/// The knowledge nuggets of the assistant, read once from the texts embedded in the assembly (one per
/// <see cref="AuditusKnowledgeTopic"/>). A topic is addressed by its name in lower snake case; only exactly such a name is a topic,
/// so no free text reaches a lookup. A missing text is a build mistake and stops the start.
/// </summary>
public sealed class AuditusKnowledgeCatalogue
{
    private const string ResourcePrefix = "CogiArt.Auditus.Api.Knowledge.";
    private const string ResourceSuffix = ".md";
    private const char WordSeparator = '_';
    private const string MissingNuggetMessage = "A knowledge nugget of the assistant is not embedded in the API assembly.";

    private readonly Dictionary<AuditusKnowledgeTopic, string> _texts = [];
    private readonly Dictionary<string, AuditusKnowledgeTopic> _byName = new(StringComparer.Ordinal);

    public AuditusKnowledgeCatalogue()
    {
        var assembly = typeof(AuditusKnowledgeCatalogue).Assembly;
        foreach (var topic in Enum.GetValues<AuditusKnowledgeTopic>())
        {
            using var stream = assembly.GetManifestResourceStream(ResourcePrefix + topic + ResourceSuffix)
                ?? throw new InvalidOperationException(MissingNuggetMessage);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            _texts[topic] = reader.ReadToEnd();
            _byName[NameOf(topic)] = topic;
        }
    }

    public string NameOf(AuditusKnowledgeTopic topic)
    {
        var name = new StringBuilder();
        foreach (var character in topic.ToString())
        {
            if (char.IsAsciiLetterUpper(character) && name.Length > 0)
            {
                name.Append(WordSeparator);
            }

            name.Append(char.ToLowerInvariant(character));
        }

        return name.ToString();
    }

    public bool TryParse(string? name, out AuditusKnowledgeTopic topic)
    {
        topic = default;
        return name is not null && _byName.TryGetValue(name, out topic);
    }

    public string Read(AuditusKnowledgeTopic topic) => _texts[topic];
}
