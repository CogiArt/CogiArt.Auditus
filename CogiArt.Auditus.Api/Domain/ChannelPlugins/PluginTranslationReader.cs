// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// Reads one <c>i18n/&lt;lang&gt;.json</c>: an object with optional <c>name</c>, <c>description</c> and <c>fields.&lt;key&gt;.label|help</c>
/// for keys of the manifest only, plain text within the manifest caps. Anything else refuses the package as
/// <see cref="PluginPackageRefusal.InvalidTranslation"/>.
/// </summary>
internal static class PluginTranslationReader
{
    private const string NameProperty = "name";
    private const string DescriptionProperty = "description";
    private const string FieldsProperty = "fields";
    private const string LabelProperty = "label";
    private const string HelpProperty = "help";
    private const PluginPackageRefusal Refusal = PluginPackageRefusal.InvalidTranslation;

    /// <param name="json">The text of the file</param>
    /// <param name="manifest">The validated manifest</param>
    internal static PluginTexts Read(string json, PluginManifest manifest)
    {
        using var document = PluginManifestReader.Parse(json, Refusal);
        var root = PluginJson.Object(document.RootElement, Refusal, NameProperty, DescriptionProperty, FieldsProperty);
        var name = Text(root, NameProperty, ChannelPluginLimits.MaxNameChars);
        PluginManifestReader.Require(!PluginManifestRules.IsBuiltInChannelName(name), Refusal);
        var description = Text(root, DescriptionProperty, ChannelPluginLimits.MaxDescriptionChars);
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        var helps = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.TryGetValue(FieldsProperty, out var fields))
        {
            foreach (var (key, value) in PluginJson.AnyKeys(fields, Refusal))
            {
                PluginManifestReader.Require(manifest.Fields.Any(field => field.Key == key), Refusal);
                var texts = PluginJson.Object(value, Refusal, LabelProperty, HelpProperty);
                if (Text(texts, LabelProperty, ChannelPluginLimits.MaxLabelChars) is { } label)
                {
                    labels[key] = label;
                }

                if (Text(texts, HelpProperty, ChannelPluginLimits.MaxHelpChars) is { } help)
                {
                    helps[key] = help;
                }
            }
        }

        return new PluginTexts(name, description, labels, helps);
    }

    private static string? Text(IReadOnlyDictionary<string, System.Text.Json.JsonElement> properties, string name, int maxChars)
    {
        var text = PluginJson.OptionalString(properties, name, Refusal);
        PluginManifestReader.Require(PluginManifestRules.IsPlainText(text, maxChars, required: false), Refusal);
        return string.IsNullOrEmpty(text) ? null : text;
    }
}
