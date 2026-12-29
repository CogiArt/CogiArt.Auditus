// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// Outbound HTTP of the CogiArt.Common API library (submodule <c>common/CogiArt.Common</c>), which is compiled into the Auditus API.
/// The two lists are the exact file lists of the library README (section 7, "Outbound HTTP: exact files", checked at the pin with the
/// README's two patterns), never name suffixes: <see cref="Senders"/> build or send a request (the speech clients, the LLM provider
/// clients, their delegating handlers and the factory that creates the named clients), <see cref="TypeOnly"/> only name an HTTP type
/// (client names, limits, setups, port interfaces and their empty defaults, the answer readers). Only a sender may call
/// <c>SendAsync(</c> or <c>CreateClient(</c>. Since slice 2 Auditus runs the library's speech area (its speech clients, with
/// Auditus' guarded <c>cloud-stt</c> client handed in through its cloud provider source); the LLM area stays off, so its files are
/// compiled in but not registered, and the list holds for both. Auditus' own outbound code is covered by its own guards; this
/// one scans only the library. A new library file that names an HTTP type, or a call outside the senders, fails here and needs a
/// decision before the next pin. Pin 7e96bb5 added two groups. The McpClient area (calls to remote MCP servers: two delegating
/// handlers and the remote client send, the rest names, setup and a content wrapper) is compiled in but off in Auditus:
/// <c>KcMcpClientOptions.Enabled</c> defaults to false, Auditus never sets it, and the library registers the area only when it is on
/// (<c>AddCogiArtCommonMcpClient</c> in <c>CogiArtCommonServiceCollectionExtensions</c>). The outbound address guard (<c>Core/Outbound</c>,
/// opt-in and off by default) sends no request: its connector and connect rule only open the TCP connection to an already checked
/// address inside a guarded handler's <c>ConnectCallback</c> (listed as senders because they dial), its options and handler wiring only
/// name the handler types, and its address ranges only compare the address family; the three new LLM files (stream idle limit, guard
/// handler filter and start check) only name the client type, and the LLM area stays off. Auditus' token list is wider than the README's pattern (it also stops <c>System.Net.Sockets</c>);
/// the files in <see cref="AddressFamilyOnly"/> import that namespace only to compare the address family of an IP address (the hosting
/// area's proxy-network rule, the shared client address key in <c>Core/Tokens</c> and the sign-in throttle's counters, the outbound
/// guard's address ranges; the MCP area's own client address file no longer imports it) and may use no socket type of it (<see cref="SocketTypeTokens"/>).
/// Pin 4f18a42 added the AppLink area. Its linked side is the only part that calls out (the link exchange and the pull from the source
/// app; one named client without redirects, proxy, cookies or client logs). Auditus switches on <c>AppLink.SourceEnabled</c> only, which
/// calls nothing out, and never <c>AppLink.LinkedEnabled</c>; switching the linked side on needs a new decision here.
/// Pin 0674c97 added the shared sign-in, whose linked side calls the source app, and pin a104c33 the side for an app that takes only the
/// sign-in. Auditus switches that one on (<c>AppLink.SignInOnlyEnabled</c>, decided 2026-12-25): it registers the two clients of the
/// linked side (without redirects, proxy, cookies or client logs), and without a connection to such an app neither calls anything.
/// The pin of 2026-12-25 added two senders to the linked side of the AppLink area: a handler that lets a call to the source leave only by
/// https in the server mode, and the connect rule of the calls that must stay on this machine (it dials, so it is no
/// <see cref="AddressFamilyOnly"/> file). In Auditus the sign-in-only side registers them.
/// Since 2026-12-26 Auditus itself asks the paired app for its AI providers, through the library's client over those senders and only
/// for the link root made (the owner's choice, a check before a pass); <c>AppLink.LinkedEnabled</c> stays off.
/// Since pin 61666d26 the library also asks that app, over the same client, for the one section <c>conversation-retention</c>: at
/// start, every check interval and before each deletion run, and only while such a connection exists.
/// </summary>
[TestFixture]
public class CommonOutboundHttpGuardTests
{
    private static readonly string[] ForbiddenTokens =
    [
        "HttpClient", "HttpMessageHandler", "DelegatingHandler", "SocketsHttpHandler", "HttpRequestMessage", "HttpResponseMessage",
        "HttpContent", "AddHttpClient", "WebRequest", "WebClient", "TcpClient", "UdpClient", "System.Net.Sockets", "ClientWebSocket",
    ];

    private static readonly string[] CallTokens = ["SendAsync(", "CreateClient("];

    private const string SocketsNamespace = "System.Net.Sockets";

    private static readonly string[] SocketTypeTokens =
    [
        "new Socket(", "Socket socket", "SocketType", "ProtocolType", "UnixDomainSocketEndPoint", "NetworkStream", "TcpListener",
        "TcpClient", "UdpClient", "ConnectAsync(", "SendAsync(", "CreateClient(",
    ];

    private static readonly string[] AddressFamilyOnly =
    [
        "Auth/Throttle/AuthThrottleCounters.cs",
        "Core/Outbound/KcAddressRanges.cs",
        "Core/Tokens/KcClientAddress.cs",
        "Hosting/KcHostingConfigurationCheck.cs",
    ];

    private static readonly string[] Senders =
    [
        "AppLink/Linked/AppLinkServerHttpsHandler.cs",
        "AppLink/Linked/AppLinkSourceClient.cs",
        "AppLink/Linked/AppLinkThisMachineDialer.cs",
        "AppLink/SignIn/Linked/SignInSourceClient.cs",
        "Core/Outbound/KcCheckedConnector.cs",
        "Core/Outbound/KcOutboundAddressRule.cs",
        "Llm/Clients/Anthropic/AnthropicLlmProviderClient.cs",
        "Llm/Clients/BaseHttpLlmProviderClient.cs",
        "Llm/Clients/DeepSeekLlmProviderClient.cs",
        "Llm/Clients/Gemini/GeminiLlmProviderClient.cs",
        "Llm/Clients/GenericOpenAiCompatibleLlmProviderClient.cs",
        "Llm/Clients/MistralLlmProviderClient.cs",
        "Llm/Clients/OpenAiCompatibleLlmProviderClient.cs",
        "Llm/Clients/OpenAiLlmProviderClient.cs",
        "Llm/Clients/ResponseObservingHandler.cs",
        "Llm/Clients/ResponseSizeCapHandler.cs",
        "Llm/Discovery/ConnectivityProbeLlmProviderClient.cs",
        "Llm/Providers/LlmProviderFactory.cs",
        "Llm/Sync/ModelEndpointLlmProviderClient.cs",
        "LlmSpeech/StoredKeyCloudSpeechProviderClient.cs",
        "McpClient/Remote/McpClientCallSendHandler.cs",
        "McpClient/Remote/McpClientSessionEndHandler.cs",
        "McpClient/Remote/RemoteMcpServerClient.cs",
        "Speech/Cleanup/LocalCleanupClient.cs",
        "Speech/Cloud/CloudSttClient.cs",
        "Speech/Stt/LocalSttApiKeyHandler.cs",
        "Speech/Stt/LocalSttClient.cs",
        "Speech/Synthesis/LocalTtsClient.cs",
    ];

    private static readonly string[] TypeOnly =
    [
        "AppLink/Linked/AppLinkHttpClientNames.cs",
        "AppLink/Linked/AppLinkHttpClientSetup.cs",
        "AppLink/Linked/AppLinkLinkedServiceCollectionExtensions.cs",
        "AppLink/SignIn/Linked/SignInLinkedServiceCollectionExtensions.cs",
        "Core/Http/CappedContentReader.cs",
        "Core/Outbound/KcOutboundAddressGuard.cs",
        "Core/Outbound/KcOutboundAddressGuardOptions.cs",
        "Llm/Clients/ILlmHttpClientCustomizer.cs",
        "Llm/Clients/LlmHttpClientLimits.cs",
        "Llm/Clients/LlmHttpClientNames.cs",
        "Llm/Clients/LlmHttpClientSetup.cs",
        "Llm/Clients/LlmStreamDeadline.cs",
        "Llm/Clients/NoLlmHttpClientCustomizer.cs",
        "Llm/Clients/OutboundAddressGuardHandlerFilter.cs",
        "Llm/Clients/OutboundAddressGuardStartCheck.cs",
        "Llm/Clients/SizeCappedContent.cs",
        "Llm/LlmServiceCollectionExtensions.cs",
        "McpClient/McpClientServiceCollectionExtensions.cs",
        "McpClient/Remote/McpClientHttpClientNames.cs",
        "McpClient/Remote/McpClientHttpClientSetup.cs",
        "McpClient/Remote/McpClientSendMarkingContent.cs",
        "Speech/Cleanup/LocalCleanupContract.cs",
        "Speech/Cleanup/LocalCleanupHttpClientSetup.cs",
        "Speech/Cloud/ICloudSpeechProviderSource.cs",
        "Speech/Cloud/NoCloudSpeechProviders.cs",
        "Speech/SpeechServiceCollectionExtensions.cs",
        "Speech/Stt/LocalSttContract.cs",
        "Speech/Stt/LocalSttHttpClientSetup.cs",
        "Speech/Stt/SpeechAnswerReader.cs",
    ];

    [Test]
    public void Only_the_listed_library_files_name_an_http_type_or_a_socket()
    {
        Scan(ForbiddenTokens.Where(token => token != SocketsNamespace).ToArray(), [.. Senders, .. TypeOnly]).ShouldBeEmpty();
        Scan([SocketsNamespace], [.. Senders, .. TypeOnly, .. AddressFamilyOnly]).ShouldBeEmpty();
    }

    [Test]
    public void The_files_that_compare_an_address_family_use_no_socket_type()
    {
        foreach (var file in AddressFamilyOnly)
        {
            var source = File.ReadAllText(Path.Combine(RepositoryPaths.CommonApiRoot(), file));
            source.ShouldContain(nameof(System.Net.Sockets.AddressFamily), customMessage: file);
            SocketTypeTokens.Where(token => source.Contains(token, StringComparison.Ordinal)).ShouldBeEmpty(file);
        }
    }

    [Test]
    public void Only_the_listed_senders_of_the_library_make_a_call()
    {
        Scan(CallTokens, Senders).ShouldBeEmpty();
    }

    [Test]
    public void The_library_is_present_and_the_listed_files_exist()
    {
        RepositoryPaths.CommonApiSourceFiles().ShouldNotBeEmpty("common/CogiArt.Common is not initialised (git submodule update --init)");
        foreach (var file in Senders.Concat(TypeOnly).Concat(AddressFamilyOnly))
        {
            File.Exists(Path.Combine(RepositoryPaths.CommonApiRoot(), file)).ShouldBeTrue(file);
        }
    }

    [Test]
    public void The_two_lists_do_not_overlap()
    {
        Senders.Intersect(TypeOnly, StringComparer.Ordinal).ShouldBeEmpty();
    }

    [TestCase("Speech/Stt/OtherClient.cs", "using var client = new HttpClient();", "HttpClient")]
    [TestCase("Core/Other.cs", "var socket = new TcpClient();", "TcpClient")]
    [TestCase("Core/Other.cs", "public sealed class Other : DelegatingHandler", "DelegatingHandler")]
    [TestCase("Core/Other.cs", "Task<HttpResponseMessage> Read()", "HttpResponseMessage")]
    public void The_guard_detects_a_new_library_file_with_an_outbound_type(string path, string source, string expected)
    {
        Find(source, path, ForbiddenTokens, [.. Senders, .. TypeOnly]).ShouldContain(expected);
    }

    [Test]
    public void The_guard_detects_a_call_in_a_type_only_file()
    {
        Find("await client.SendAsync(request, ct);", TypeOnly[0], CallTokens, Senders).ShouldContain("SendAsync(");
    }

    private static List<string> Scan(string[] tokens, string[] allowed) =>
        RepositoryPaths.CommonApiSourceFiles()
            .Select(path => (Path: RepositoryPaths.RelativeToCommonApi(path), Source: File.ReadAllText(path)))
            .SelectMany(file => Find(file.Source, file.Path, tokens, allowed).Select(token => $"{file.Path}: {token}"))
            .ToList();

    private static IReadOnlyList<string> Find(string source, string relativePath, string[] tokens, string[] allowed) =>
        allowed.Contains(relativePath, StringComparer.Ordinal)
            ? []
            : tokens.Where(token => source.Contains(token, StringComparison.Ordinal)).ToList();
}
