// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Acornima;
using Acornima.Ast;
using Klacks.Distill.Api.Domain.ChannelPlugins;

namespace Klacks.Distill.PluginKit.Cli.Packaging;

/// <summary>
/// Says what is wrong with a plugin.js that the server refused as <c>scriptInvalid</c>: it does not parse as an ES module, it is
/// nested too deeply, or it holds a template literal with an expression. Parsing is the server's own parser.
/// </summary>
public static class ScriptDiagnosis
{
    private const int ShownLines = 3;
    private const string BuildAdvice =
        "Write template literals in plugin.ts as you like, but ship the plugin.js that the kit builds: `npm run build` lowers them with "
        + "esbuild (`supported: { 'template-literal': false }` in scripts/build.mjs), because the sandbox cannot count the memory of a template. "
        + "A plugin.js made by another tool must not hold a template literal with an expression.";

    /// <param name="script">The text of plugin.js</param>
    public static string Of(string script)
    {
        Module module;
        try
        {
            module = new Parser().ParseModule(script);
        }
        catch (ParseErrorException exception)
        {
            return $"plugin.js does not parse as an ES module: {exception.Description} (line {exception.LineNumber}, column {exception.Column}).";
        }
        catch (InsufficientExecutionStackException)
        {
            return "plugin.js is nested too deeply to be read.";
        }

        var lines = new List<int>();
        var pending = new Stack<Node>();
        pending.Push(module);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            if (node is TemplateLiteral { Expressions.Count: > ChannelPluginLimits.MaxTemplateExpressions } template)
            {
                lines.Add(template.Location.Start.Line);
            }

            foreach (var child in node.ChildNodes)
            {
                pending.Push(child);
            }
        }

        if (lines.Count == 0)
        {
            return "plugin.js is refused as a script the host cannot run (parse, nesting or template literal rule).";
        }

        var shown = string.Join(", ", lines.Order().Take(ShownLines));
        var text = new StringBuilder("plugin.js holds ").Append(lines.Count).Append(" template literal(s) with more than ")
            .Append(ChannelPluginLimits.MaxTemplateExpressions).Append(" expression(s), the first at line ").Append(shown).Append(". ")
            .Append(BuildAdvice);
        return text.ToString();
    }
}
