// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Acornima;
using Acornima.Ast;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// Checks the shape of a plugin script when the package is read: it must parse as a module (with the parser the engine uses), and it
/// may hold template literals only without expressions and without a tag, because the engine joins all parts of one template in a
/// single native step before its memory limit can act. The kit lowers templates when it builds (<c>"a".concat(b, "c")</c> and
/// <c>String.raw</c> or a tag function called with a frozen strings array), and those built-ins are bounded by the prelude. A script
/// nested too deeply to parse on the reading thread is refused as well.
/// </summary>
public sealed class PluginScriptShape : IPluginScriptCheck
{
    /// <summary>
    /// True when the script parses as a module and holds no template literal with an expression and no tagged template.
    /// </summary>
    /// <param name="script">The text of <c>plugin.js</c></param>
    public bool IsAccepted(string script)
    {
        Module module;
        try
        {
            module = new Parser().ParseModule(script);
        }
        catch (Exception exception) when (exception is ParseErrorException or InsufficientExecutionStackException)
        {
            return false;
        }

        return !Descendants(module).Any(node => node is TaggedTemplateExpression || (node is TemplateLiteral template && template.Expressions.Count > 0));
    }

    private static IEnumerable<Node> Descendants(Node root)
    {
        var pending = new Stack<Node>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            yield return node;
            foreach (var child in node.ChildNodes)
            {
                pending.Push(child);
            }
        }
    }
}
