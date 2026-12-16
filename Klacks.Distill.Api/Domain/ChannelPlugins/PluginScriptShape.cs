// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Acornima;
using Acornima.Ast;

namespace Klacks.Distill.Api.Domain.ChannelPlugins;

/// <summary>
/// Checks the shape of a plugin script when the package is read: it must parse as a module (with the parser the engine uses), and no
/// template literal may carry more than <see cref="ChannelPluginLimits.MaxTemplateExpressions"/> expressions, counting those of the
/// templates nested in it (tagged templates included), because the engine joins all parts of one template in a single step before
/// its memory limit can act. A script nested too deeply to parse on the reading thread is refused as well.
/// </summary>
public static class PluginScriptShape
{
    /// <summary>
    /// True when the script parses as a module and every template literal stays within the expression limit.
    /// </summary>
    /// <param name="script">The text of <c>plugin.js</c></param>
    public static bool IsAccepted(string script)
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

        return Descendants(module).OfType<TemplateLiteral>().All(template => ExpressionsIn(template) <= ChannelPluginLimits.MaxTemplateExpressions);
    }

    private static int ExpressionsIn(TemplateLiteral template)
    {
        var count = 0;
        foreach (var nested in Descendants(template).OfType<TemplateLiteral>())
        {
            count += nested.Expressions.Count;
            if (count > ChannelPluginLimits.MaxTemplateExpressions)
            {
                break;
            }
        }

        return count;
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
