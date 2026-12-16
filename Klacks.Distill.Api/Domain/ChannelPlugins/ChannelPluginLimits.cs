// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.ChannelPlugins;

/// <summary>
/// The fixed limits of a channel plugin package (design section 2) and of its script runs (section 3).
/// </summary>
public static class ChannelPluginLimits
{
    public const int CurrentApi = 1;
    public const int SupportedFormat = 1;
    public const long MaxPackageBytes = 512L * 1024;
    public const int MaxEntries = 20;
    public const long MaxUnpackedBytes = 1024L * 1024;
    public const long MaxScriptBytes = 256L * 1024;
    public const int MaxTemplateExpressions = 16;
    public const long MaxSourceBytes = 256L * 1024;
    public const long MaxManifestBytes = 64L * 1024;
    public const long MaxTranslationBytes = 64L * 1024;
    public const long MaxSignatureBytes = 1024;
    public const int MaxJsonDepth = 8;
    public const int MaxNameChars = 60;
    public const int MaxDescriptionChars = 300;
    public const int MaxAuthorChars = 80;
    public const int MaxLicenceChars = 60;
    public const int MaxUrlChars = 300;
    public const int MaxLabelChars = 80;
    public const int MaxHelpChars = 400;
    public const int MaxReasonChars = 300;
    public const int MaxFields = 8;
    public const int MaxFieldValueChars = 2000;
    public const int MaxRoutes = 20;
    public const int MaxAuthEntries = 8;
    public const int MaxRouteKeys = 16;
    public const int MaxPathChars = 200;
    public const int MaxPathSegments = 16;
    public const int MaxHeaderPrefixChars = 40;
    public const int MaxPlaceholderValueChars = 200;
    public const int MaxCalls = 20;
    public const long MaxAnswerBytes = 1024L * 1024;
    public const int MaxMessages = 100;
    public const int MaxStateChars = 2000;
    public const int MaxMessageKeyChars = 98;
    public const int ScriptTimeMilliseconds = 5000;
    public const int MaxConcurrentRuns = 2;
    public const int MaxAbandonedRuns = 2;
    public const long MaxRunAnswerBytes = 4L * 1024 * 1024;
    public const int MaxRunAnswerValues = 250_000;
    public const long ScriptMemoryBytes = 64L * 1024 * 1024;
    public const int MaxRecursion = 100;
    public const int RegexTimeoutMilliseconds = 1000;
    public const int MaxSenderNameChars = 80;
    public const int MaxSenderAddressChars = 255;
    public const int MaxTextChars = 3000;
    public const int MaxUserIdChars = 200;
    public const int MaxUserNameChars = 100;
    public const int FutureToleranceMinutes = 5;
    public const int MaxOutputMessages = 1000;
}
