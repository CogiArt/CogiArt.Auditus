// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Sockets;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The way a reverse proxy on the same server reaches the API in the internet mode: the binding URL of a unix domain socket and an
/// HTTP client whose every connection goes to that socket file (the request URL only names the host the server sees).
/// </summary>
internal static class UnixSocketHttp
{
    private const UnixFileMode SocketFolderMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute;

    private const string UrlPrefix = "http://unix:/";
    private const string SocketFileName = "api.sock";

    /// <summary>The folder at the root of the current drive that holds sockets of test folders on another drive.</summary>
    internal const string ForeignDriveFolder = "auditus-test-sockets";

    /// <summary>
    /// A socket path for the given test folder (a unix socket path is limited to about 100 characters). On Windows the drive is left out
    /// (the path stays rooted on the current drive, written with forward slashes): the test host reads every listening address as a URI,
    /// and <c>unix:C:/...</c> or <c>unix:\...</c> is none. A drive-less path points to the drive of the current folder, so when the test
    /// folder lies on another drive (a CI runner with the checkout on D: and the temporary folder on C:) the socket goes into a folder of
    /// the same name under <see cref="ForeignDriveFolder"/> on the current drive; a socket in a folder that does not exist fails with
    /// "network down".
    /// </summary>
    /// <param name="folder">The test folder; the socket folder is created, on other systems than Windows closed to others as the server
    /// mode demands (the service unit's <c>RuntimeDirectoryMode=0750</c>)</param>
    internal static string SocketPathIn(string folder)
    {
        var socketFolder = Path.GetFullPath(folder);
        if (OperatingSystem.IsWindows())
        {
            var currentRoot = Path.GetPathRoot(Directory.GetCurrentDirectory())!;
            if (!string.Equals(Path.GetPathRoot(socketFolder), currentRoot, StringComparison.OrdinalIgnoreCase))
            {
                socketFolder = Path.Combine(currentRoot, ForeignDriveFolder, Path.GetFileName(socketFolder.TrimEnd(Path.DirectorySeparatorChar)));
            }
        }

        var created = Directory.CreateDirectory(socketFolder);
        var path = Path.Combine(socketFolder, SocketFileName);
        if (!OperatingSystem.IsWindows())
        {
            created.UnixFileMode = SocketFolderMode;
            return path;
        }

        return path[Path.GetPathRoot(path)!.TrimEnd(Path.DirectorySeparatorChar).Length..].Replace(Path.DirectorySeparatorChar, '/');
    }

    /// <summary>The binding URL Kestrel reads for the socket file.</summary>
    /// <param name="socketPath">The socket file</param>
    internal static string UrlOf(string socketPath) => UrlPrefix + socketPath.TrimStart('/');

    /// <summary>An HTTP client that connects to the socket file for every request; no cookies, no redirects.</summary>
    /// <param name="socketPath">The socket file</param>
    /// <param name="host">The host the requests name; the hop itself is plain HTTP, as from the proxy</param>
    internal static HttpClient Client(string socketPath, string host) =>
        new(new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
            ConnectCallback = async (_, cancellationToken) =>
            {
                var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                try
                {
                    await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cancellationToken);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        })
        {
            BaseAddress = new Uri(Uri.UriSchemeHttp + Uri.SchemeDelimiter + host),
        };
}
