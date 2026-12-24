// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The owner part of the start: the local mode without a setup code leaves everything alone; the local mode of the Windows installation
/// issues the setup code while no owner exists and retires a left-over code when one exists, but never stops the start for an owner
/// without a second factor; the internet mode issues and retires the same way and still stops for such an owner.
/// </summary>
[TestFixture]
public class OwnerStartupTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private string _folder = null!;
    private string _file = null!;
    private InMemoryOwnerAccountRepository _owners = null!;
    private IOwnerPasskeyRepository _passkeys = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-owner-startup-{Guid.NewGuid():N}");
        _file = Path.Combine(_folder, SetupCodeRules.FileName);
        _owners = new InMemoryOwnerAccountRepository(new InMemoryOwnerSessionRepository());
        _passkeys = Substitute.For<IOwnerPasskeyRepository>();
        _passkeys.ListAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<OwnerPasskey>>([]));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task The_local_mode_without_a_setup_code_issues_nothing()
    {
        var options = new DeploymentOptions { Mode = DeploymentMode.Local };

        await NewStartup(options).RunAsync(CancellationToken.None);

        File.Exists(_file).ShouldBeFalse();
    }

    [Test]
    public async Task The_local_mode_with_a_setup_code_issues_it_while_no_owner_exists()
    {
        var options = new DeploymentOptions { Mode = DeploymentMode.Local, RequireSetupCode = true };

        await NewStartup(options).RunAsync(CancellationToken.None);

        File.Exists(_file).ShouldBeTrue();
    }

    [Test]
    public async Task The_local_mode_with_a_setup_code_retires_a_left_over_code_and_starts_with_an_owner_without_a_second_factor()
    {
        var options = new DeploymentOptions { Mode = DeploymentMode.Local, RequireSetupCode = true };
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(_file, "ABCD-EFGH-JKMN-PQRS");
        _owners.Owner = PasswordOnlyOwner();

        await NewStartup(options).RunAsync(CancellationToken.None);

        File.Exists(_file).ShouldBeFalse();
    }

    [Test]
    public async Task The_internet_mode_issues_the_code_and_stops_for_an_owner_without_a_second_factor()
    {
        var options = new DeploymentOptions { Mode = DeploymentMode.Internet };

        await NewStartup(options).RunAsync(CancellationToken.None);
        File.Exists(_file).ShouldBeTrue();

        _owners.Owner = PasswordOnlyOwner();
        var problem = await Should.ThrowAsync<InvalidOperationException>(() => NewStartup(options).RunAsync(CancellationToken.None));

        problem.Message.ShouldBe(OwnerStartup.OwnerWithoutSecondFactorProblem);
        File.Exists(_file).ShouldBeFalse();
    }

    private OwnerStartup NewStartup(DeploymentOptions options)
    {
        var gate = new SetupCodeGate(
            options.SetupCodeOrigin, _file, new AdjustableTimeProvider(Start), new CapturingLogger<SetupCodeGate>(new LogCapture()));
        return new OwnerStartup(_owners, _passkeys, gate, Options.Create(options));
    }

    private static OwnerAccount PasswordOnlyOwner() =>
        new() { Id = SingleRowIds.OwnerAccount, PasswordHash = "hash", CreatedUtc = Start.UtcDateTime, PasswordChangedUtc = Start.UtcDateTime };

    [Test]
    public async Task The_internet_mode_starts_for_an_owner_with_a_closed_own_door_and_no_second_factor()
    {
        _owners.Owner = PasswordOnlyOwner();
        _owners.Owner.OwnDoorMark = "closed";

        await NewStartup(new DeploymentOptions { Mode = DeploymentMode.Internet }).RunAsync(CancellationToken.None);

        File.Exists(_file).ShouldBeFalse();
    }
}
