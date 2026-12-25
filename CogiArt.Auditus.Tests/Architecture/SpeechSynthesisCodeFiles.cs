// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The explicit list of the files behind spoken replies, the automatic installation of the speech models and, since slice 2, the
/// clients, the post-processing and the logs of speech recognition, shared by the guards of this delivery: the ones Auditus keeps (relative to the API project) and, since slice 2 of the CogiArt.Common adoption, the ones that
/// moved into the library (relative to its API project in the submodule), so Auditus' rules keep holding for the code it runs.
/// A list and not a name pattern, so a file that is added later has to be added here on purpose.
/// </summary>
internal static class SpeechSynthesisCodeFiles
{
    private static readonly string[] AuditusRelativePaths =
    [
        "Application/Options/SpeechServiceOptions.cs",
        "Application/Services/SpokenTokenFilter.cs",
        "Application/Services/AuditusSpokenTextFilter.cs",
        "Application/Constants/SpokenWithheldWords.cs",
        "Presentation/Hosting/AuditusSpeechAddresses.cs",
    ];

    private static readonly string[] CommonRelativePaths =
    [
        "Speech/Settings/EffectiveSpeechSettings.cs",
        "Speech/Settings/LocalSpeechTarget.cs",
        "Speech/Settings/SpeechModelIds.cs",
        "Speech/Settings/SpeechVoiceIds.cs",
        "Speech/Status/SpeechModelInstallState.cs",
        "Speech/Status/SpeechModelInstallStatus.cs",
        "Speech/Stt/ILocalSpeechModelsClient.cs",
        "Speech/Stt/LocalSpeechModelList.cs",
        "Speech/Synthesis/ILocalTtsClient.cs",
        "Speech/Synthesis/LocalTtsClient.cs",
        "Speech/Synthesis/LocalTtsContract.cs",
        "Speech/Synthesis/SpeechSynthesisInput.cs",
        "Speech/Synthesis/SpeechSynthesisResult.cs",
        "Speech/Synthesis/SpeechSynthesisRules.cs",
        "Speech/Synthesis/SpeechSynthesisService.cs",
        "Speech/Synthesis/SpokenTextPreparer.cs",
        "Speech/Synthesis/TtsTextSanitizer.cs",
        "Speech/Voice/VoiceStatus.cs",
        "Speech/Voice/VoiceStatusService.cs",
        "Speech/Install/SpeechModelInstallRules.cs",
        "Speech/Install/SpeechModelInstallService.cs",
        "Speech/Install/SpeechModelInstaller.cs",
        "Speech/Install/SpeechModelInstallRequestService.cs",
        "Speech/Install/SpeechModelNeeds.cs",
        "Speech/Install/SpeechPinnedModel.cs",
        "Speech/Stt/LocalSttClient.cs",
        "Speech/Stt/LocalSttApiKeyHandler.cs",
        "Speech/Cloud/CloudSttClient.cs",
        "Speech/Cleanup/LocalCleanupClient.cs",
        "Speech/Cleanup/SpeechCleaner.cs",
        "Speech/Correction/SpeechAiCorrector.cs",
        "Speech/Transcription/SpeechTranscriptRefiner.cs",
        "Speech/Transcription/SpeechTranscriptionService.cs",
        "Speech/Transcription/SpeechDurationLog.cs",
    ];

    internal static IReadOnlyList<string> Paths() =>
        AuditusRelativePaths.Select(relative => Under(RepositoryPaths.ApiRoot(), relative))
            .Concat(CommonRelativePaths.Select(relative => Under(RepositoryPaths.CommonApiRoot(), relative)))
            .ToList();

    internal static string LocalTtsClient() => Under(RepositoryPaths.CommonApiRoot(), "Speech/Synthesis/LocalTtsClient.cs");

    private static string Under(string root, string relative) =>
        Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
}
