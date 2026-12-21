// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using System.Security.Cryptography;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Infrastructure.LinkedDevices;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// The Windows inspector on real files: a system file the current user can only read is not writable; a file the current user owns
/// is writable (its owner can always change its ACL, so a file the service account owns protects nothing). The system folder test has
/// an elevated and a non-elevated variant; each run executes the one that matches its token.
/// </summary>
[TestFixture]
[Platform(Include = "Win")]
[SupportedOSPlatform("windows")]
public class WindowsFileWriteAccessInspectorTests
{
    [Test]
    public void A_system_file_the_user_can_only_read_is_not_writable()
    {
        var notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        File.Exists(notepad).ShouldBeTrue();

        new WindowsFileWriteAccessInspector().IsWritable(notepad).ShouldBeFalse();
    }

    [Test]
    public void No_folder_above_a_system_binary_is_replaceable_and_the_real_verifier_accepts_the_binary()
    {
        Assume.That(Environment.IsPrivilegedProcess, Is.False, "the elevated case is the next test");
        var inspector = new WindowsFileWriteAccessInspector();
        var notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");

        for (var folder = Path.GetDirectoryName(notepad); folder is not null; folder = Path.GetDirectoryName(folder))
        {
            inspector.IsReplaceable(folder).ShouldBeFalse(folder);
        }

        new HelperBinaryVerifier(inspector).Verify(PinnedOptions(notepad)).IsUsable.ShouldBeTrue();
    }

    /// <summary>
    /// An elevated process (hosted CI runners) holds the Administrators group, which Windows grants Modify on the system folder itself
    /// (<c>icacls C:\Windows\System32</c>: <c>BUILTIN\Administrators:(M)</c>, not inherit-only). So the system folder is replaceable
    /// and the verifier refuses a binary in it, while the binary itself, owned by TrustedInstaller, stays not writable.
    /// </summary>
    [Test]
    public void For_an_elevated_process_the_system_folder_is_replaceable_and_the_verifier_refuses_its_binary()
    {
        Assume.That(Environment.IsPrivilegedProcess, Is.True, "the non-elevated case is the previous test");
        var inspector = new WindowsFileWriteAccessInspector();
        var notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");

        inspector.IsWritable(notepad).ShouldBeFalse();
        inspector.IsReplaceable(Environment.SystemDirectory).ShouldBeTrue();
        new HelperBinaryVerifier(inspector).Verify(PinnedOptions(notepad)).IsUsable.ShouldBeFalse();
    }

    private static HelperBinaryOptions PinnedOptions(string path) =>
        new() { Path = path, Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) };

    [Test]
    public void A_folder_the_user_owns_is_replaceable()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"auditus-acl-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            new WindowsFileWriteAccessInspector().IsReplaceable(folder).ShouldBeTrue();
        }
        finally
        {
            Directory.Delete(folder);
        }
    }

    [Test]
    public void A_file_the_user_owns_is_writable()
    {
        var path = Path.Combine(Path.GetTempPath(), $"auditus-acl-{Guid.NewGuid():N}");
        File.WriteAllBytes(path, [1]);
        try
        {
            new WindowsFileWriteAccessInspector().IsWritable(path).ShouldBeTrue();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
