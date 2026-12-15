// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.ChannelPlugins;
using Klacks.Distill.Api.Domain.Services;
using MimeKit.Text;

namespace Klacks.Distill.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// <c>distill.htmlToText(html)</c> of the script API: the input is cut at <see cref="MaxHtmlChars"/>, tokenised and never rendered;
/// a <c>br</c> becomes a line break and the end of a block (<c>p</c>, <c>div</c>, <c>li</c>, a heading) a blank line, script and style
/// are skipped with what they hold, character references are decoded, every other tag is dropped and its text kept. The result is
/// cleaned and cut at <see cref="ChannelPluginLimits.MaxTextChars"/>.
/// </summary>
internal static class PluginHtmlText
{
    internal const int MaxHtmlChars = 100_000;

    private const string LineBreak = "\n";
    private const string ParagraphBreak = "\n\n";

    private static readonly HtmlTagId[] Blocks =
        [HtmlTagId.P, HtmlTagId.Div, HtmlTagId.LI, HtmlTagId.H1, HtmlTagId.H2, HtmlTagId.H3, HtmlTagId.H4, HtmlTagId.H5, HtmlTagId.H6, HtmlTagId.BlockQuote];

    internal static string ToPlainText(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return string.Empty;
        }

        var limited = html.Length > MaxHtmlChars ? html[..MaxHtmlChars] : html;
        var builder = new StringBuilder();
        var skippedBlocks = 0;
        var tokenizer = new HtmlTokenizer(new StringReader(limited)) { DecodeCharacterReferences = true };
        while (tokenizer.ReadNextToken(out var token))
        {
            switch (token)
            {
                case HtmlTagToken { Id: HtmlTagId.Script or HtmlTagId.Style } block when !block.IsEmptyElement:
                    skippedBlocks = block.IsEndTag ? Math.Max(0, skippedBlocks - 1) : skippedBlocks + 1;
                    break;
                case HtmlTagToken { Id: HtmlTagId.Br, IsEndTag: false } when skippedBlocks == 0:
                    builder.Append(LineBreak);
                    break;
                case HtmlTagToken { IsEndTag: true } tag when skippedBlocks == 0 && Blocks.Contains(tag.Id):
                    builder.Append(ParagraphBreak);
                    break;
                case HtmlDataToken data when skippedBlocks == 0:
                    builder.Append(data.Data);
                    break;
            }
        }

        return TextSanitizer.Clean(builder.ToString(), ChannelPluginLimits.MaxTextChars, allowLineBreaks: true).Trim();
    }
}
