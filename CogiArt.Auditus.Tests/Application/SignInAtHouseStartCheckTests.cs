// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

[TestFixture]
public class SignInAtHouseStartCheckTests
{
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
    public void The_path_of_the_marker_file_is_fixed() =>
        SignInAtHouseMarker.FilePath.ShouldBe("/etc/auditus/sign-in-at-house");

    [Test]
    public void The_check_is_off_on_windows_only() =>
        SignInAtHouseStartCheck.MarkerPathOfThisPlatform()
            .ShouldBe(OperatingSystem.IsWindows() ? null : SignInAtHouseMarker.FilePath);

    [Test]
    public Task Without_the_file_the_start_goes_on() => RunAsync(_marker, new OwnerAccount());

    [Test]
    public Task With_a_missing_folder_the_start_goes_on() => RunAsync(Path.Combine(_folder, "none", "file"), new OwnerAccount());

    [Test]
    public Task Where_the_platform_has_no_file_the_start_goes_on() => RunAsync(null, null);

    [Test]
    public async Task With_the_file_and_a_marked_owner_row_the_start_goes_on()
    {
        await File.WriteAllTextAsync(_marker, string.Empty);

        await RunAsync(_marker, new OwnerAccount { OwnDoorMark = "a value of a later version" });
    }

    [Test]
    public async Task With_the_file_and_an_unmarked_owner_row_the_start_stops()
    {
        await File.WriteAllTextAsync(_marker, string.Empty);

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => RunAsync(_marker, new OwnerAccount()));

        failure.Message.ShouldBe(SignInAtHouseStartCheck.NotMarkedProblem);
    }

    [Test]
    public async Task With_the_file_and_no_owner_row_the_start_stops()
    {
        await File.WriteAllTextAsync(_marker, string.Empty);

        await Should.ThrowAsync<InvalidOperationException>(() => RunAsync(_marker, null));
    }

    [Test]
    public async Task A_file_that_cannot_be_read_stops_the_start_even_with_a_marked_row()
    {
        Directory.CreateDirectory(_marker);

        var failure = await Should.ThrowAsync<InvalidOperationException>(
            () => RunAsync(_marker, new OwnerAccount { OwnDoorMark = "closed" }));

        failure.Message.ShouldBe(SignInAtHouseStartCheck.UnreadableProblem);
    }

    private static Task RunAsync(string? path, OwnerAccount? owner)
    {
        var owners = Substitute.For<IOwnerAccountRepository>();
        owners.FindAsync(Arg.Any<CancellationToken>()).Returns(owner);
        return new SignInAtHouseStartCheck(owners, path).RunAsync(CancellationToken.None);
    }
}
