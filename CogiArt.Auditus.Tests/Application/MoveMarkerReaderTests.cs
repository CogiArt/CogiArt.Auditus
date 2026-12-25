// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Tests.Api;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

[TestFixture]
public class MoveMarkerReaderTests
{
    private const string Written = "0b6f4c1e-5d2a-4f37-9a8b-c3d4e5f60718";

    private string _folder = null!;
    private string _marker = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("auditus-marker-").FullName;
        _marker = Path.Combine(_folder, "sign-in-at-house");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void The_path_of_the_marker_file_is_fixed_and_unused_on_windows()
    {
        SignInAtHouseMarker.FilePath.ShouldBe("/etc/auditus/sign-in-at-house");
        MoveMarkerReader.PathOfThisPlatform().ShouldBe(OperatingSystem.IsWindows() ? null : SignInAtHouseMarker.FilePath);
    }

    [Test]
    public void Nothing_at_the_path_is_absent()
    {
        MoveMarkerReader.Read(null).ShouldBe(MoveMarker.Absent);
        MoveMarkerReader.Read(_marker).ShouldBe(MoveMarker.Absent);
        MoveMarkerReader.Read(Path.Combine(_folder, "none", "file")).ShouldBe(MoveMarker.Absent);
    }

    [TestCase("")]
    [TestCase("\n")]
    [TestCase("\r\n")]
    public void A_number_with_or_without_one_line_end_is_valid(string lineEnd)
    {
        File.WriteAllText(_marker, Written + lineEnd);

        MoveMarkerReader.Read(_marker).ShouldBe(MoveMarker.Of(Guid.Parse(Written)));
    }

    [TestCase("")]
    [TestCase("\n")]
    [TestCase("at-house")]
    [TestCase("0B6F4C1E-5D2A-4F37-9A8B-C3D4E5F60718\n")]
    [TestCase(Written + "\n\n")]
    [TestCase(Written + "\r")]
    [TestCase(Written + "\n" + Written + "\n")]
    [TestCase("\uFEFF" + Written)]
    public void A_file_without_exactly_one_number_is_invalid(string text)
    {
        File.WriteAllText(_marker, text);

        MoveMarkerReader.Read(_marker).ShouldBe(MoveMarker.Invalid);
    }

    [Test]
    public void A_folder_at_the_path_is_invalid()
    {
        Directory.CreateDirectory(_marker);

        MoveMarkerReader.Read(_marker).ShouldBe(MoveMarker.Invalid);
    }

    [Test]
    [Category(LinuxServerCategory.Name)]
    public void A_link_whose_target_is_gone_is_invalid()
    {
        try
        {
            File.CreateSymbolicLink(_marker, Path.Combine(_folder, "gone"));
        }
        catch (IOException) when (OperatingSystem.IsWindows())
        {
            Assert.Ignore("This Windows account has no right to create a symbolic link; the test runs on Linux.");
        }

        MoveMarkerReader.Read(_marker).ShouldBe(MoveMarker.Invalid);
    }
}
