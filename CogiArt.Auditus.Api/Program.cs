// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Auditus.Api.Application.Assistant;
using CogiArt.Auditus.Api.Application.Assistant.Actions;
using CogiArt.Auditus.Api.Application.Assistant.Greeting;
using CogiArt.Auditus.Api.Application.Assistant.Navigation;
using CogiArt.Auditus.Api.Application.Assistant.Setup;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.ChannelSetup;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Application.SetupPlaybooks;
using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Infrastructure.Background;
using CogiArt.Auditus.Api.Infrastructure.Concurrency;
using CogiArt.Auditus.Api.Infrastructure.Discourse;
using CogiArt.Auditus.Api.Infrastructure.DiscourseAuthorisation;
using CogiArt.Auditus.Api.Infrastructure.Graph;
using CogiArt.Auditus.Api.Infrastructure.Identity;
using CogiArt.Auditus.Api.Infrastructure.LinkedDevices;
using CogiArt.Auditus.Api.Infrastructure.LinkedDevices.Install;
using CogiArt.Auditus.Api.Infrastructure.Llm;
using CogiArt.Auditus.Api.Infrastructure.Mail;
using CogiArt.Auditus.Api.Infrastructure.MailExchangers;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.HackerNews;
using CogiArt.Auditus.Api.Infrastructure.Mastodon;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.Misskey;
using CogiArt.Auditus.Api.Infrastructure.Network;
using CogiArt.Auditus.Api.Infrastructure.OwnerNotifications;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Api.Infrastructure.Slack;
using CogiArt.Auditus.Api.Infrastructure.Telegram;
using CogiArt.Auditus.Api.Infrastructure.Time;
using CogiArt.Auditus.Api.Infrastructure.Vault;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Api.Presentation.Mcp;
using CogiArt.Auditus.Api.Presentation.Middleware;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Api.Presentation.Vault;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

if (OwnerResetCommandLine.IsRequested(args))
{
    return await OwnerResetCommandLine.RunAsync(args);
}

if (KeyRingCheckCommandLine.IsRequested(args))
{
    return await KeyRingCheckCommandLine.RunAsync(args, Console.Out);
}

if (AiKeyCommandLine.IsRequested(args))
{
    return await AiKeyCommandLine.RunAsync(args, Console.In, Console.Out, Console.Error);
}

if (OwnerMoveCommandLine.IsRequested(args))
{
    return await OwnerMoveCommandLine.RunAsync(
        args,
        new OwnerMoveSurroundings(
            Console.Out, Console.Error, StandardOutputPipe.IsPipe, Console.OpenStandardOutput, MoveMarkerReader.PathOfThisPlatform()));
}

if (AfterRestoreCommandLine.IsRequested(args) && !AfterRestoreCommandLine.IsConfirmed(args))
{
    return await AfterRestoreCommandLine.ListAsync(args, Console.Out, Console.Error);
}

// Their arguments are no configuration.
var hostArguments = KcPairingCommandLine.IsRequested(args) || AuditusEmergencyLinkCommandLine.IsRequested(args) || KcAppTokenCommandLine.IsRequested(args)
    ? []
    : AfterRestoreCommandLine.ConfigurationArguments(args);
if (UnknownSwitchCheck.Find(hostArguments) is { } unknownSwitch)
{
    await Console.Error.WriteLineAsync(UnknownSwitchCheck.Message(unknownSwitch));
    return UnknownSwitchCheck.WrongCallExitCode;
}

var builder = WebApplication.CreateBuilder(
    WindowsServiceHosting.CreateOptions(hostArguments, WindowsServiceHosting.IsWindowsService(), AppContext.BaseDirectory));
builder.Services.AddWindowsService();
builder.Configuration.AddAuditusSecretFiles();
WindowsServicePathCheck.ThrowIfRelative(
    builder.Configuration, Environment.GetEnvironmentVariable(SecretFilesConfiguration.DirectoryVariable),
    WindowsServiceHosting.IsWindowsService());
builder.AddAuditusDeployment();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.AllowInputFormatterExceptionMessages = false;
    });
builder.Services.AddProblemDetails();
builder.Services.AddAuditusRequestErrorHandling();
builder.Services.AddMediator(typeof(Program).Assembly);

builder.Services.AddAuditusDatabase(builder.Configuration);
builder.Services.AddAuditusHealth();

builder.Services.AddAuditusDataProtection(builder.Configuration);
if (AfterRestoreCommandLine.IsRequested(args) || KcPairingCommandLine.IsRequested(args)
    || AuditusEmergencyLinkCommandLine.IsRequested(args) || KcAppTokenCommandLine.IsRequested(args))
{
    // A command writes no key of its own, and its standard output carries only its result.
    builder.Services.Configure<KeyManagementOptions>(keys => keys.AutoGenerateKeys = false);
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
    builder.Services.Configure<ConsoleLoggerOptions>(console => console.LogToStandardErrorThreshold = LogLevel.Trace);
}

builder.Services.AddAuditusSession();
builder.Services.AddAuditusSessionRateLimiter();
builder.Services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();
builder.Services.AddSingleton<IOwnerPasswordHasher, AspNetOwnerPasswordHasher>();
builder.Services.AddScoped<IAuthThrottleRepository, AuthThrottleRepository>();
builder.Services.AddScoped<ISignInEventRepository, SignInEventRepository>();
builder.Services.AddScoped<SignInEventRecorder>();
builder.Services.AddHostedService<SignInSecuritySweeper>();
builder.Services.AddScoped<IOwnerAccountRepository, OwnerAccountRepository>();
builder.Services.AddScoped<IOwnerSessionRepository, OwnerSessionRepository>();
builder.Services.AddScoped<IOwnerSecondFactorRepository, OwnerSecondFactorRepository>();
builder.Services.AddScoped<IOwnerMove, OwnerMove>();
builder.Services.AddScoped(provider => new SignInAtHouseStartCheck(
    provider.GetRequiredService<IOwnerMove>(),
    provider.GetRequiredService<SignInHandOverCheck>(),
    provider.GetRequiredService<TimeProvider>(),
    provider.GetRequiredService<ILogger<SignInAtHouseStartCheck>>(),
    MoveMarkerReader.PathOfThisPlatform()));
builder.Services.AddScoped<OwnerSecondFactor>();
builder.Services.AddScoped<StepUpCodeCheck>();
builder.Services.AddSingleton<IPendingTotpEnrolmentStore, InMemoryPendingTotpEnrolmentStore>();
builder.Services.AddScoped<IOwnerPasskeyRepository, OwnerPasskeyRepository>();
builder.Services.AddScoped<IPendingSecurityChangeRepository, PendingSecurityChangeRepository>();
builder.Services.AddScoped<ISignInCancelNoticeRepository, SignInCancelNoticeRepository>();
builder.Services.AddScoped<RecoveryRestrictionGate>();
builder.Services.AddScoped<RecoveryRestrictionCancel>();
builder.Services.AddSingleton<IPasskeyCeremonyStore, PasskeyCeremonyStore>();
builder.Services.AddSingleton<IPasskeyRelyingParty, Fido2PasskeyRelyingParty>();
builder.Services.AddScoped<PasskeyCeremonyStarter>();
builder.Services.AddScoped<SetupPasskeyRegistrar>();
builder.Services.AddScoped<PasskeyAssertionCheck>();
builder.Services.AddHostedService<OwnerSessionSweeper>();
builder.Services.AddSingleton<ISetupCodeGate>(provider =>
{
    var deployment = provider.GetRequiredService<IOptions<DeploymentOptions>>().Value;
    return new SetupCodeGate(
        deployment.SetupCodeOrigin,
        deployment.ResolveSetupCodePath(DataProtectionSetup.ResolveKeyRingPath(builder.Configuration[DataProtectionSetup.KeyRingPathKey])),
        provider.GetRequiredService<TimeProvider>(),
        provider.GetRequiredService<ILogger<SetupCodeGate>>());
});
builder.Services.AddScoped<OwnerStartup>();

builder.Services.AddSingleton<ILocalAddressSource, NetworkInterfaceLocalAddressSource>();
builder.Services.AddSingleton<ApprovedPrivateDestinations>();
builder.Services.AddSingleton<IPrivateDestinationApprovals>(provider => provider.GetRequiredService<ApprovedPrivateDestinations>());
builder.Services.AddLlmHttpClient();
builder.Services.AddLlmDiscoveryHttpClient();
builder.Services.AddLlmSyncHttpClient();
builder.Services.AddLlmWebSearchHttpClient();
builder.Services.AddCloudSttHttpClient();
builder.Services.AddSingleton<IProviderConnectivityProbe, ProviderConnectivityProbe>();
builder.Services.Configure<MicrosoftSignInOptions>(builder.Configuration.GetSection(MicrosoftSignInOptions.SectionName));
builder.Services.AddSingleton<MicrosoftSignInOverride>();
builder.Services.AddSingleton<EffectiveMicrosoftSignInOptions>();
builder.Services.AddSingleton<IOptions<MicrosoftSignInOptions>>(provider => provider.GetRequiredService<EffectiveMicrosoftSignInOptions>());
builder.Services.Configure<McpOptions>(builder.Configuration.GetSection(McpOptions.SectionName));
builder.Services.Configure<AdministrationOptions>(builder.Configuration.GetSection(AdministrationOptions.SectionName));
builder.Services.AddMicrosoftLoginHttpClient();
builder.Services.AddSlackHttpClient();
builder.Services.AddMicrosoftGraphHttpClient();
builder.Services.AddSingleton<IGraphLookupGate, GraphLookupGate>();
builder.Services.AddSingleton<INoteRecheckGate, NoteRecheckGate>();
builder.Services.AddSingleton<ISlackRequestPacer, SlackRequestPacer>();
builder.Services.AddSingleton<SlackApiClient>();
builder.Services.AddSingleton<ISlackTokenVerifier, SlackTokenVerifier>();
builder.Services.AddSingleton<SlackUserNameCache>();
builder.Services.AddSingleton<IChatNameCache>(provider => provider.GetRequiredService<SlackUserNameCache>());
builder.Services.AddNetworkHttpClient(
    MastodonApiConstants.HttpClientName, MastodonApiConstants.ClientOptions, MastodonApiPaths.AllowList, MastodonApiPaths.QueryKeys);
builder.Services.AddSingleton<MastodonApiClient>();
builder.Services.AddSingleton<IMastodonTokenVerifier, MastodonTokenVerifier>();
builder.Services.AddNetworkHttpClient(
    HackerNewsApiConstants.HttpClientName, HackerNewsApiConstants.ClientOptions, HackerNewsApiPaths.AllowList, HackerNewsApiPaths.QueryKeys);
builder.Services.AddSingleton<HackerNewsApiClient>();
builder.Services.AddSingleton<IHackerNewsUserLookup, HackerNewsUserLookup>();
builder.Services.AddNetworkHttpClient(
    DiscourseApiConstants.HttpClientName, DiscourseApiConstants.ClientOptions, DiscourseApiPaths.AllowList, DiscourseApiPaths.NoQueryKeys);
builder.Services.AddSingleton<DiscourseApiClient>();
builder.Services.AddSingleton<IDiscourseIdentityLookup, DiscourseIdentityLookup>();
builder.Services.AddGuardedNetworkHttpClient(
    DiscourseAuthorisationConstants.HttpClientName, DiscourseAuthorisationConstants.ClientOptions, () => new DiscourseAuthorisationGuardHandler());
builder.Services.AddSingleton<DiscourseAuthorisationClient>();
builder.Services.AddSingleton<DiscourseAuthorisationStore>();
builder.Services.AddSingleton<IDiscourseAuthorisation, DiscourseAuthorisationService>();
builder.Services.AddNetworkHttpClient(
    MisskeyApiConstants.HttpClientName, MisskeyApiConstants.ClientOptions, MisskeyApiPaths.AllowList, MisskeyApiPaths.NoQueryKeys);
builder.Services.AddSingleton<MisskeyApiClient>();
builder.Services.AddSingleton<MisskeyAuthorisationStore>();
builder.Services.AddSingleton<IMisskeyTokenProbe, MisskeyTokenProbe>();
builder.Services.AddSingleton<IMisskeyAuthorisation, MisskeyAuthorisationService>();
builder.Services.AddGuardedNetworkHttpClient(
    ChannelPluginHttpConstants.HttpClientName, ChannelPluginHttpConstants.ClientOptions, ReadOnlyRequestGuardHandler.PerRequest);
builder.Services.AddSingleton<IChannelPluginRunner, ChannelPluginRunner>();
builder.Services.AddSingleton<IPluginScriptCheck, PluginScriptShape>();
builder.Services.AddSingleton<SlackChatReader>();
builder.Services.AddSingleton<IChatSourceKindReader>(provider => provider.GetRequiredService<SlackChatReader>());
builder.Services.AddScoped<TelegramChatReader>();
builder.Services.AddScoped<IChatSourceKindReader>(provider => provider.GetRequiredService<TelegramChatReader>());
builder.Services.AddSingleton<MastodonChatReader>();
builder.Services.AddSingleton<IChatSourceKindReader>(provider => provider.GetRequiredService<MastodonChatReader>());
builder.Services.AddSingleton<HackerNewsChatReader>();
builder.Services.AddSingleton<IChatSourceKindReader>(provider => provider.GetRequiredService<HackerNewsChatReader>());
builder.Services.AddSingleton<DiscourseChatReader>();
builder.Services.AddSingleton<IChatSourceKindReader>(provider => provider.GetRequiredService<DiscourseChatReader>());
builder.Services.AddSingleton<MisskeyChatReader>();
builder.Services.AddSingleton<IChatSourceKindReader>(provider => provider.GetRequiredService<MisskeyChatReader>());
builder.Services.AddScoped<PluginChatReader>();
builder.Services.AddScoped<IChatSourceKindReader>(provider => provider.GetRequiredService<PluginChatReader>());
builder.Services.AddScoped(provider => new ChatSourceReaderRouter(provider.GetServices<IChatSourceKindReader>()));
builder.Services.AddScoped<IChatSourceReader>(provider => provider.GetRequiredService<ChatSourceReaderRouter>());
builder.Services.AddScoped<IChatReadStateReader>(provider => provider.GetRequiredService<ChatSourceReaderRouter>());
builder.Services.AddSingleton<INoteLinkBuilder, SlackNoteLinkBuilder>();
builder.Services.AddSingleton<INoteLinkBuilder, MastodonNoteLinkBuilder>();
builder.Services.AddSingleton<INoteLinkBuilder, HackerNewsNoteLinkBuilder>();
builder.Services.AddSingleton<INoteLinkBuilder, DiscourseNoteLinkBuilder>();
builder.Services.AddSingleton<INoteLinkBuilder, MisskeyNoteLinkBuilder>();
builder.Services.AddSingleton<INoteLinkBuilder, TelegramNoteLinkBuilder>();
builder.Services.AddSingleton<INoteLinkBuilder, MailNoteLinkBuilder>();
builder.Services.AddSingleton<INoteLinkBuilder, PluginNoteLinkBuilder>();
builder.Services.AddSingleton<INoteLinkBlocker, ForgedServiceMailLinkBlocker>();
builder.Services.AddSingleton(provider => new TelegramCallPacer(
    provider.GetRequiredService<TimeProvider>(), TimeSpan.FromMilliseconds(TelegramDefaults.MinCallSpacingMilliseconds)));
builder.Services.AddSingleton<ITelegramSessionLock, TelegramSessionLock>();
builder.Services.AddSingleton<ITelegramFloodGate, TelegramFloodGate>();
builder.Services.AddSingleton<ITelegramSignInFloodGate, TelegramSignInFloodGate>();
builder.Services.AddSingleton<ITelegramConnectionFactory, WTelegramConnectionFactory>();
builder.Services.AddSingleton<IPendingTelegramSignInStore, InMemoryPendingTelegramSignInStore>();
builder.Services.AddHostedService<TelegramSignInSweeper>();
builder.Services.AddScoped<TelegramSignInCompletion>();
builder.Services.AddScoped<TelegramSessionKeeper>();
builder.Services.AddScoped<TelegramAccountSession>();
builder.Services.Configure<LinkedDeviceHelperOptions>(builder.Configuration.GetSection(LinkedDeviceHelperOptions.SectionName));
builder.Services.AddSingleton<ILinkedDeviceLock, LinkedDeviceLock>();
builder.Services.AddScoped<ILinkedDeviceKeyRepository, LinkedDeviceKeyRepository>();
builder.Services.AddScoped<ILinkedDeviceIdKeyStore, LinkedDeviceIdKeyStore>();
builder.Services.AddScoped<LinkedDeviceIntake>();
builder.Services.AddSingleton<IFileWriteAccessInspector>(_ => OperatingSystem.IsWindows()
    ? new WindowsFileWriteAccessInspector()
    : new UnixFileWriteAccessInspector());
builder.Services.AddSingleton<HelperBinaryVerifier>();
builder.Services.AddSingleton<IHelperProcessLauncher, HelperProcessLauncher>();
builder.Services.AddSingleton(provider => new HelperStoreFolders(LinkedDeviceHelperOptions.ResolveDataPath(
    provider.GetRequiredService<IOptions<LinkedDeviceHelperOptions>>().Value.DataPath,
    DataProtectionSetup.ResolveKeyRingPath(builder.Configuration[DataProtectionSetup.KeyRingPathKey]))));
builder.Services.AddSingleton<Func<IReadOnlyDictionary<string, string>>>(provider =>
    () => HelperProcessLauncher.AllowedEnvironment(provider.GetRequiredService<IOptions<LinkedDeviceHelperOptions>>().Value.HttpsProxy));
builder.Services.AddSingleton(provider => new ManagedSignalHelper(
    provider.GetRequiredService<HelperStoreFolders>(), SignalHelperPin.Embedded(),
    new SignalHelperManifestReader(SignalHelperManifestReader.EmbeddedKey()), SignalHelperAssets.ForCurrentMachine()));
builder.Services.AddSingleton<SignalHelperReleaseDiscovery>();
builder.Services.AddSingleton<HelperBinaryLocator>();
builder.Services.AddSingleton<SignalHelperDownloader>();
builder.Services.AddSingleton<ISignalHelperInstaller, SignalHelperInstaller>();
builder.Services.AddHttpClient(
        SignalHelperInstallDefaults.HttpClientName,
        client =>
        {
            client.Timeout = TimeSpan.FromSeconds(SignalHelperInstallDefaults.TimeoutSeconds);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(SignalHelperInstallDefaults.UserAgent);
        })
    .ConfigurePrimaryHttpMessageHandler(provider => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false,
        ConnectCallback = new PrivateNetworkBlockingConnectCallback(provider.GetRequiredService<IHostAddressResolver>()).ConnectAsync,
    })
    .RemoveAllLoggers();
builder.Services.AddSingleton<HelperProbe>();
builder.Services.AddSingleton<UnlinkOnlyHelper>();
builder.Services.AddSingleton<HelperSupervisor>();
builder.Services.AddSingleton<ILinkedDeviceHelpers>(provider => provider.GetRequiredService<HelperSupervisor>());
builder.Services.AddHostedService(provider => provider.GetRequiredService<HelperSupervisor>());
builder.Services.AddSingleton<IPendingLinkStore, InMemoryPendingLinkStore>();
builder.Services.AddSingleton<LinkedDeviceLinking>();
builder.Services.AddSingleton<ILinkedDeviceLinkRemoval>(provider => provider.GetRequiredService<LinkedDeviceLinking>());
builder.Services.AddScoped<LinkedDeviceAccountSession>();
builder.Services.AddHostedService<LinkedDeviceLinkSweeper>();
builder.Services.AddSingleton<NoteLinkResolver>();
builder.Services.AddSingleton<ISlackAppManifestSource, EmbeddedSlackAppManifestSource>();
builder.Services.AddSingleton<IMicrosoftTokenClient, MicrosoftTokenClient>();
builder.Services.AddSingleton<IMicrosoftGraphMailClient, MicrosoftGraphMailClient>();
builder.Services.AddSingleton<IPendingSignInStore, InMemoryPendingSignInStore>();
builder.Services.AddSingleton<IMicrosoftAccessTokenCache, InMemoryMicrosoftAccessTokenCache>();
builder.Services.AddSingleton<IMicrosoftGraphTokenCache, InMemoryMicrosoftGraphTokenCache>();
builder.Services.AddSingleton<IMailboxCreationLock, MailboxCreationLock>();
builder.Services.AddScoped<ILlmSettingsRepository, LlmSettingsRepository>();
builder.Services.AddScoped<LlmProviderPresetSeeder>();
builder.Services.AddScoped<LlmProviderFactory>();
builder.Services.AddScoped<ISharedAiSelectionRepository, SharedAiSelectionRepository>();
builder.Services.AddScoped<IHouseAiReader, HouseAiReader>();
builder.Services.AddScoped<IConnectedAppsReader, ConnectedAppsReader>();
builder.Services.AddScoped<SharedAiCheck>();
builder.Services.AddScoped<SharedAiState>();
builder.Services.AddSingleton<SharedAiRetryHold>();
builder.Services.AddHostedService<HouseVoiceRefreshService>();
builder.Services.AddScoped<ILlmProviderFactory, ChosenAiProviderFactory>();
builder.Services.AddScoped<ILlmModelSyncLogRepository, LlmModelSyncLogRepository>();
builder.Services.AddScoped<ILlmModelEndpointClient, LlmModelEndpointClient>();
builder.Services.AddSingleton<ILlmModelSyncGate, LlmModelSyncGate>();
builder.Services.AddScoped<IProviderWebSearchClient, ProviderWebSearchClient>();
builder.Services.AddScoped<ProviderWebSearch>();
builder.Services.AddScoped(provider => new Lazy<ProviderWebSearch>(provider.GetRequiredService<ProviderWebSearch>));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ImapFolderConnector>();
builder.Services.AddSingleton<ISourceReader, ImapSourceReader>();
builder.Services.AddSingleton<ISourceConnectionTester, ImapConnectionTester>();
builder.Services.AddSingleton<IMailExchangerLookup, DnsMailExchangerLookup>();
builder.Services.AddScoped<PromptMaskSource>();
builder.Services.AddScoped<IMessageDistiller, MessageDistiller>();
builder.Services.AddScoped<IBulkRelevanceChecker, BulkRelevanceChecker>();

builder.Services.Configure<AuditusOptions>(builder.Configuration.GetSection(AuditusOptions.SectionName));
builder.Services.AddSingleton<IAuditusClock, AuditusClock>();
builder.Services.AddScoped<ISourceAccountRepository, SourceAccountRepository>();
builder.Services.AddScoped<IMailboxCredentialResolver, MailboxCredentialResolver>();
builder.Services.AddScoped<IMicrosoftGraphTokenResolver, MicrosoftGraphTokenResolver>();
builder.Services.AddScoped<IOpenLinkConsentCompleter, OpenLinkConsentCompleter>();
builder.Services.AddScoped<IMessageRepository, MessageRepository>();
builder.Services.AddScoped<INoteStateRepository, NoteStateRepository>();
builder.Services.AddScoped<IMailReadStateRepository, MailReadStateRepository>();
builder.Services.AddScoped<IAssistantReadRepository, AssistantReadRepository>();
builder.Services.AddScoped<IBriefingRepository, BriefingRepository>();
builder.Services.AddScoped<IAssistantDictionarySource, AssistantDictionarySource>();
builder.Services.AddScoped<IPseudonymDictionarySource, PseudonymDictionarySource>();
builder.Services.AddScoped<IAssistantLlmResolver, AssistantLlmResolver>();
builder.Services.AddScoped<IAssistantHistoryRepository, AssistantHistoryRepository>();
builder.Services.AddScoped<ILlmUsageReader>(provider => provider.GetRequiredService<ILlmUsageRepository>());
builder.Services.AddSingleton<AuditusKnowledgeCatalogue>();
builder.Services.AddSingleton<SetupPlaybookCatalogue>();
builder.Services.AddSingleton<SetupPlaybookChooser>();
builder.Services.AddSingleton<SetupPlaybookRunStore>();
builder.Services.AddSingleton<SignInHaltLedger>();
builder.Services.AddSingleton<ISetupPlaybookRecorder, SetupPlaybookRecorder>();
builder.Services.AddSingleton<SetupPlaybookRunReader>();
builder.Services.AddScoped<IAssistantSkill, ListNotesSkill>();
builder.Services.AddScoped<IAssistantSkill, CountNotesSkill>();
builder.Services.AddScoped<IAssistantSkill, SearchNotesSkill>();
builder.Services.AddScoped<IAssistantSkill, GetNoteSkill>();
builder.Services.AddScoped<IAssistantSkill, GetPipelineStatusSkill>();
builder.Services.AddScoped<IAssistantSkill, ListAccountsSkill>();
builder.Services.AddScoped<IAssistantSkill, ListFailedMessagesSkill>();
builder.Services.AddScoped<IAssistantSkill, ListBulkMessagesSkill>();
builder.Services.AddScoped<IAssistantSkill, GetTokenBudgetSkill>();
builder.Services.AddScoped<IAssistantSkill, ExplainAuditusSkill>();
builder.Services.AddScoped<IAssistantSkill, GetAssistantStateSkill>();
builder.Services.AddScoped<IAssistantSkill, ListOwnerNotificationsSkill>();
builder.Services.AddScoped<IAssistantSkill, GetChannelSetupSkill>();
builder.Services.AddScoped<IAssistantSkill, OpenAddAccountSkill>();
builder.Services.AddScoped<IAssistantSkill, OpenChannelSetupSkill>();
builder.Services.AddScoped<IAssistantSkill, GetSetupPlaybookSkill>();
builder.Services.AddScoped<IAssistantSkill, StartFetchNowSkill>();
builder.Services.AddScoped<IAssistantSkill, SetNotesDoneSkill>();
builder.Services.AddScoped<IAssistantSkill, SetNotesKeptOpenSkill>();
builder.Services.AddScoped<IAssistantSkill, SetDailyTokenLimitSkill>();
builder.Services.AddScoped<IAssistantSkill, SetNoteLanguageSkill>();
builder.Services.AddScoped<IAssistantSkill, SetSpokenRepliesSkill>();
builder.Services.AddScoped<IAssistantSkill, SetReplyVoiceSkill>();
builder.Services.AddScoped<IAssistantSkill, SetAutomaticReadingSkill>();
builder.Services.AddScoped<IAssistantSkill, SetReadingIntervalSkill>();
builder.Services.AddSingleton<IPendingAssistantActionStore, PendingAssistantActionStore>();
builder.Services.AddScoped<IAssistantActionLogRepository, AssistantActionLogRepository>();
builder.Services.AddScoped<SettingsChangeLog>();
builder.Services.AddScoped<IAssistantActionTransactions, AssistantActionTransactions>();
builder.Services.AddScoped<AssistantActionCurrentValues>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IOwnerSessionState, HttpOwnerSessionState>();
builder.Services.AddScoped<AssistantActionExecutor>();
builder.Services.AddScoped<AssistantActionTurnState>();
builder.Services.AddScoped<AssistantNavigationTurnState>();
builder.Services.AddScoped<IAssistantActionProposer, AssistantActionProposer>();
builder.Services.AddScoped<IAssistantActionService, AssistantActionService>();
builder.Services.AddScoped<AssistantTurnActionSteps>();
builder.Services.AddScoped<AssistantSkillCatalogue>();
builder.Services.AddSingleton<AssistantTurnGate>();
builder.Services.AddScoped<SetupHelpTurns>();
builder.Services.AddScoped<IAssistantTurnService, AssistantTurnService>();
builder.Services.AddSingleton<StartGreetingDayLedger>();
builder.Services.AddScoped<IStartGreetingDayClaim, StartGreetingDayClaimRepository>();
builder.Services.AddScoped<StartGreetingFactsReader>();
builder.Services.AddScoped<IStartGreetingFirstStepReader, StartGreetingFirstStepReader>();
builder.Services.AddScoped<IAssistantSetupStateReader, AssistantSetupStateReader>();
builder.Services.AddScoped<IStartGreetingService, StartGreetingService>();
builder.Services.AddHostedService<AssistantHistorySweeper>();
builder.Services.AddHostedService<McpCallLogSweeper>();
builder.Services.AddScoped<IChatCursorRepository, ChatCursorRepository>();
builder.Services.AddScoped<ILlmUsageRepository, LlmUsageRepository>();
builder.Services.AddScoped<IAuditusSettingsRepository, AuditusSettingsRepository>();
builder.Services.AddAuditusCogiArtCommon(builder.Configuration, builder.Environment.IsDevelopment());
builder.Services.AddScoped<IAuditusSettingsProvider, AuditusSettingsProvider>();
builder.Services.AddScoped<IPollingScheduleProvider, PollingScheduleProvider>();
builder.Services.AddScoped<IProfilePictureRepository, ProfilePictureRepository>();
builder.Services.AddScoped<IApprovedPrivateDestinationRepository, ApprovedPrivateDestinationRepository>();
builder.Services.AddSingleton<IDestinationNameLookup, ResolverDestinationNameLookup>();
builder.Services.AddScoped<ISenderBlockRuleRepository, SenderBlockRuleRepository>();
builder.Services.AddScoped<SenderBlockRuleAdder>();
builder.Services.AddScoped<SenderBlockRuleCleanup>();
builder.Services.AddScoped<IMcpSettingsRepository, McpSettingsRepository>();
builder.Services.AddScoped<IMcpSettingsReader, McpSettingsRepository>();
builder.Services.AddScoped<IMicrosoftSignInSettingRepository, MicrosoftSignInSettingRepository>();
builder.Services.AddScoped<IChannelSetupRepository, ChannelSetupRepository>();
builder.Services.AddScoped<IChannelVaultRepository, ChannelVaultRepository>();
builder.Services.AddScoped<IChannelPluginRepository, ChannelPluginRepository>();
builder.Services.AddSingleton(services => new PluginPackageReader(PluginSigningKey.Embedded(), services.GetRequiredService<IPluginScriptCheck>()));
builder.Services.AddScoped<PluginAccountRuntime>();
builder.Services.Configure<VaultExtensionOptions>(builder.Configuration.GetSection(VaultExtensionOptions.SectionName));
builder.Services.AddSingleton<IVaultExtensionPackage, VaultExtensionPackage>();
builder.Services.AddScoped<IVaultDeviceRepository, VaultDeviceRepository>();
builder.Services.AddScoped<ISetupFallbackUseRepository, SetupFallbackUseRepository>();
builder.Services.AddScoped<IChannelAvailabilityReader, ChannelAvailabilityReader>();
builder.Services.AddScoped<IChannelSetupOverviewReader, ChannelSetupOverviewReader>();
builder.Services.AddScoped<IMcpCallLogRepository, McpCallLogRepository>();
builder.Services.AddAuditusMcpServer();
builder.Services.AddAuditusVaultDeviceAuth();
builder.Services.AddScoped<IOwnerNotificationSettingsRepository, OwnerNotificationSettingsRepository>();
builder.Services.AddScoped<IOwnerNotificationEventRepository, OwnerNotificationEventRepository>();
builder.Services.AddScoped<IOwnerNotificationConditionSource, OwnerNotificationConditionSource>();
builder.Services.AddScoped<OwnerNotificationDetector>();
builder.Services.AddScoped<OwnerNotificationLedger>();
builder.Services.AddScoped<OwnerNotificationDispatcher>();
builder.Services.AddScoped<ISecurityAlertRepository, SecurityAlertRepository>();
builder.Services.AddScoped<RecoveryReminderWriter>();
builder.Services.AddScoped<SecurityAlertDetector>();
builder.Services.AddScoped<IRecipientChangeWarning, RecipientChangeWarning>();
builder.Services.AddSingleton<OwnerNotificationTestGate>();
builder.Services.AddSingleton<IPendingBotPairingStore, InMemoryPendingBotPairingStore>();
builder.Services.AddHostedService<OwnerNotificationService>();
builder.Services.AddTelegramBotHttpClient();
builder.Services.AddScoped<TelegramBotNotificationChannel>();
builder.Services.AddScoped<IOwnerNotificationChannel>(provider => provider.GetRequiredService<TelegramBotNotificationChannel>());
builder.Services.AddScoped<IBotPairingReader>(provider => provider.GetRequiredService<TelegramBotNotificationChannel>());
builder.Services.AddSingleton<IPipelineStatusStore, InMemoryPipelineStatusStore>();
builder.Services.AddSingleton<UsageRecordingBreaker>();
builder.Services.AddScoped<DistillPipeline>();
builder.Services.AddScoped<IMessagePurgeRepository, MessagePurgeRepository>();
builder.Services.AddScoped<NotePurgeService>();
builder.Services.AddScoped<IDistillPipeline>(provider => new StatusRecordingPipeline(
    new SharedAiCheckingPipeline(
        new PurgingPipeline(
            provider.GetRequiredService<DistillPipeline>(),
            provider.GetRequiredService<NotePurgeService>(),
            provider.GetRequiredService<ILogger<PurgingPipeline>>()),
        provider.GetRequiredService<SharedAiCheck>(),
        provider.GetRequiredService<ILogger<SharedAiCheckingPipeline>>()),
    provider.GetRequiredService<IPipelineStatusStore>(),
    provider.GetRequiredService<IAuditusClock>()));
builder.Services.AddScoped<Func<IDistillPipeline>>(provider => provider.GetRequiredService<IDistillPipeline>);
builder.Services.AddSingleton<IPipelineRunGate, PipelineRunGate>();
builder.Services.AddSingleton<IPipelineStartFailureRecorder, PipelineStartFailureRecorder>();
builder.Services.AddSingleton<PipelineBackgroundStarter>();
builder.Services.AddSingleton<IPipelineBackgroundStarter>(provider => provider.GetRequiredService<PipelineBackgroundStarter>());
builder.Services.AddHostedService(provider => provider.GetRequiredService<PipelineBackgroundStarter>());
builder.Services.AddHostedService<AuditusPollingService>();

var app = builder.Build();

app.LogAuditusDeploymentWarnings();
if (AfterRestoreCommandLine.IsConfirmed(args))
{
    await using (app)
    {
        return await AfterRestoreCommandLine.ConfirmAsync(app.Services, Console.Out, Console.Error);
    }
}

// Before the migration and the start: the command answers for an older database itself.
if (KcPairingCommandLine.IsRequested(args))
{
    await using (app)
    {
        return await AuditusPairingCommandLine.RunAsync(app.Services, args, Console.In, Console.Out, Console.Error);
    }
}

if (AuditusEmergencyLinkCommandLine.IsRequested(args))
{
    await using (app)
    {
        return await AuditusEmergencyLinkCommandLine.RunAsync(app.Services, args, Console.Out, Console.Error);
    }
}

if (KcAppTokenCommandLine.IsRequested(args))
{
    await using (app)
    {
        return await AuditusAppTokenCommandLine.RunAsync(app.Services, args, Console.Out, Console.Error);
    }
}

app.UseAuditusUnixSocketFileMode();
TelegramLogSink.Install(app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(TelegramLogSink.CategoryName));

if (!EF.IsDesignTime)
{
    await app.Services.RunAuditusHostingStartCheckAsync(CancellationToken.None);
    await using var startupScope = app.Services.CreateAsyncScope();
    await startupScope.ServiceProvider.GetRequiredService<AuditusDbContext>().Database.MigrateAsync();
    await startupScope.ServiceProvider.GetRequiredService<SignInAtHouseStartCheck>().RunAsync(CancellationToken.None);
    app.Services.GetRequiredService<MicrosoftSignInOverride>().Set(
        await startupScope.ServiceProvider.GetRequiredService<IMicrosoftSignInSettingRepository>().FindClientIdAsync(CancellationToken.None));
    app.Services.GetRequiredService<ApprovedPrivateDestinations>().Replace(
        await startupScope.ServiceProvider.GetRequiredService<IApprovedPrivateDestinationRepository>().ListAsync(CancellationToken.None));
    await startupScope.ServiceProvider.GetRequiredService<LlmProviderPresetSeeder>().SeedAsync(CancellationToken.None);
    await startupScope.ServiceProvider.GetRequiredService<SenderBlockRuleCleanup>().RunAsync(CancellationToken.None);
    await startupScope.ServiceProvider.GetRequiredService<OwnerStartup>().RunAsync(CancellationToken.None);
}

var uiFiles = app.FindUiFiles();

app.UseAuditusHsts();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseExceptionHandler();
app.UseMiddleware<CanonicalLocalHostMiddleware>();
app.UseMiddleware<RequestGuardMiddleware>();
app.UseMiddleware<McpGateMiddleware>();
app.UseAuditusUiFiles(uiFiles);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapAuditusHealth();
app.MapControllers();
app.MapAuditusCogiArtCommon();
app.MapAuditusFallbacks(uiFiles);
app.Run();
return OwnerResetCommandLine.SucceededExitCode;
