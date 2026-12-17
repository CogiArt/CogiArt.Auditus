// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Outbound HTTP of the Klacks.Common API library (submodule <c>common/Klacks.Common</c>), which is compiled into the Distill API.
/// Only the files the library README lists (section "Outbound HTTP", checked at the pin) may name an HTTP client or a socket, and only
/// the four speech clients make a call: <c>LocalSttClient</c> (the configured Klacks.Stt: health, model list, transcription),
/// <c>CloudSttClient</c> (only through the client the app's <c>ICloudSpeechProviderSource</c> hands over), <c>LocalCleanupClient</c>
/// (the configured local cleanup service) and <c>LocalTtsClient</c> (synthesis and the voice check on the same Klacks.Stt).
/// <c>LocalSttApiKeyHandler</c> passes the Klacks.Stt calls on with the bearer key (<c>base.SendAsync</c>) and is allowed in the call
/// check only. The other allow-listed files only name the type: the two named client registrations, their name constants, the port
/// interface and its empty default, and the registration that calls the two setups. Distill's own outbound code is covered by its
/// own guards; this one scans only the library. A new library file that names an HTTP type, or a call outside the four clients,
/// fails here and needs a decision before the next pin.
/// </summary>
[TestFixture]
public class CommonOutboundHttpGuardTests
{
    private const string Speech = "Speech/";
    private const string LocalSttClientFile = Speech + "Stt/LocalSttClient.cs";
    private const string CloudSttClientFile = Speech + "Cloud/CloudSttClient.cs";
    private const string LocalCleanupClientFile = Speech + "Cleanup/LocalCleanupClient.cs";
    private const string LocalTtsClientFile = Speech + "Synthesis/LocalTtsClient.cs";
    private const string LocalSttKeyHandlerFile = Speech + "Stt/LocalSttApiKeyHandler.cs";

    private static readonly string[] ForbiddenTokens =
        ["HttpClient", "HttpMessageHandler", "WebRequest", "WebClient", "TcpClient", "UdpClient", "System.Net.Sockets", "ClientWebSocket"];

    private static readonly string[] CallTokens = ["SendAsync(", "CreateClient("];

    private static readonly string[] Callers = [LocalSttClientFile, CloudSttClientFile, LocalCleanupClientFile, LocalTtsClientFile];

    private static readonly string[] Wiring =
    [
        Speech + "Stt/LocalSttHttpClientSetup.cs",
        Speech + "Stt/LocalSttContract.cs",
        Speech + "Cleanup/LocalCleanupHttpClientSetup.cs",
        Speech + "Cleanup/LocalCleanupContract.cs",
        Speech + "Cloud/ICloudSpeechProviderSource.cs",
        Speech + "Cloud/NoCloudSpeechProviders.cs",
        Speech + "SpeechServiceCollectionExtensions.cs",
    ];

    [Test]
    public void Only_the_listed_library_files_name_an_http_client_or_a_socket()
    {
        Scan(ForbiddenTokens, [.. Callers, .. Wiring]).ShouldBeEmpty();
    }

    [Test]
    public void Only_the_four_speech_clients_of_the_library_make_a_call()
    {
        Scan(CallTokens, [.. Callers, LocalSttKeyHandlerFile]).ShouldBeEmpty();
    }

    [Test]
    public void The_library_is_present_and_the_allow_listed_files_exist()
    {
        RepositoryPaths.CommonApiSourceFiles().ShouldNotBeEmpty("common/Klacks.Common is not initialised (git submodule update --init)");
        foreach (var file in Callers.Concat(Wiring).Append(LocalSttKeyHandlerFile))
        {
            File.Exists(Path.Combine(RepositoryPaths.CommonApiRoot(), file)).ShouldBeTrue(file);
        }
    }

    [TestCase("Speech/Stt/OtherClient.cs", "using var client = new HttpClient();", "HttpClient")]
    [TestCase("Core/Other.cs", "var socket = new TcpClient();", "TcpClient")]
    public void The_guard_detects_a_new_library_file_with_an_outbound_type(string path, string source, string expected)
    {
        Find(source, path, ForbiddenTokens, [.. Callers, .. Wiring]).ShouldContain(expected);
    }

    [Test]
    public void The_guard_detects_a_call_in_a_wiring_file()
    {
        Find("await client.SendAsync(request, ct);", Wiring[0], CallTokens, [.. Callers, LocalSttKeyHandlerFile]).ShouldContain("SendAsync(");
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
