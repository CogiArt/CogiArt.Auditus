// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Infrastructure;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// One pass of the automatic installation of the speech models: missing models are installed in order (recognition first) at the
/// configured address; installed ones are left alone; a service that does not list its models or refuses an installation ends the pass
/// as failed, to be tried again (a refused model does not stop the next one, a silent service does); only the chosen recognition model
/// is installed; with speech switched off nothing is asked. The state follows each outcome, and the log names the
/// model id but never the address.
/// </summary>
[TestFixture]
public class SpeechModelInstallerTests
{
    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalSpeechModelsClient _client = null!;
    private SpeechModelInstallStatus _status = null!;
    private LogCapture _logs = null!;
    private SpeechModelInstaller _installer = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalSpeechModelsClient>();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs((SpeechFailureKind?)null);
        _status = new SpeechModelInstallStatus();
        _logs = new LogCapture();
        _installer = new SpeechModelInstaller(
            _repository, TestSpeechTarget.Create(), _client, _status, new CapturingLogger<SpeechModelInstaller>(_logs));
    }

    [Test]
    public async Task Missing_models_are_installed_in_order_and_the_state_is_ready()
    {
        Listed();

        var state = await _installer.RunOnceAsync(CancellationToken.None);

        state.ShouldBe(SpeechModelInstallState.Ready);
        _status.Current.ShouldBe(SpeechModelInstallState.Ready);
        Received.InOrder(() =>
        {
            _client.InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Recognition, Arg.Any<CancellationToken>());
            _client.InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Voice, Arg.Any<CancellationToken>());
        });
        _logs.Messages.ShouldContain(message => message.Contains(SpeechModelIds.Voice));
        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(TestSpeechTarget.LocalAddress);
    }

    [Test]
    public async Task Only_the_missing_model_is_installed()
    {
        Listed(SpeechModelIds.Recognition);

        (await _installer.RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.Received(1).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Voice, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Installed_models_are_left_alone()
    {
        Listed(SpeechModelIds.Recognition, SpeechModelIds.Voice);

        (await _installer.RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);
    }

    [Test]
    public async Task A_service_that_does_not_list_its_models_fails_the_pass_without_installing()
    {
        _client.ListInstalledAsync(default!, default).ReturnsForAnyArgs((IReadOnlySet<string>?)null);

        (await _installer.RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.FailedWillRetry);

        _status.Current.ShouldBe(SpeechModelInstallState.FailedWillRetry);
        await _client.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);
    }

    [TestCase(SpeechFailureKind.Refused)]
    [TestCase(SpeechFailureKind.Unreachable)]
    public async Task A_refused_installation_ends_the_pass_as_failed(SpeechFailureKind kind)
    {
        Listed();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(kind);

        (await _installer.RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.FailedWillRetry);

        _status.Current.ShouldBe(SpeechModelInstallState.FailedWillRetry);
        await _client.Received(kind == SpeechFailureKind.Unreachable ? 1 : 2)
            .InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _logs.Messages.ShouldContain(message => message.Contains(SpeechModelIds.Recognition) && message.Contains(kind.ToString()));
    }

    [Test]
    public async Task A_refused_recognition_model_still_lets_the_voice_be_installed()
    {
        Listed();
        _client.InstallAsync(Arg.Any<string>(), SpeechModelIds.Recognition, Arg.Any<CancellationToken>()).Returns(SpeechFailureKind.Refused);

        (await _installer.RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.FailedWillRetry);

        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Voice, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task With_a_cloud_model_only_the_voice_is_installed()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.CloudGroq };
        Listed();

        (await _installer.RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.Received(1).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Voice, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task When_the_chosen_model_is_refused_parakeet_is_installed_in_its_place_and_only_the_missing_model_is_explained()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon };
        Listed();
        _client.InstallAsync(Arg.Any<string>(), SpeechModelIds.Ribbon, Arg.Any<CancellationToken>()).Returns(SpeechFailureKind.Refused);

        (await _installer.RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.FailedWillRetry);

        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Recognition, Arg.Any<CancellationToken>());
        _status.RecognitionModelFor(SpeechModelIds.Ribbon).ShouldBe(SpeechModelIds.Recognition);
        _status.StateOf(SpeechModelIds.Ribbon).ShouldBe(SpeechModelInstallState.FailedWillRetry);
        _status.Explain(SpeechFailureKind.Refused, SpeechModelIds.Recognition).ShouldBe(SpeechFailureKind.Refused);
        _status.Explain(SpeechFailureKind.Refused, SpeechModelIds.Voice).ShouldBe(SpeechFailureKind.Refused);
        _status.Explain(SpeechFailureKind.Refused, SpeechModelIds.Ribbon).ShouldBe(SpeechFailureKind.ModelsInstallRetrying);
    }

    [Test]
    public async Task The_chosen_recognition_model_is_installed_and_parakeet_answers_until_it_is_there()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon };
        Listed(SpeechModelIds.Recognition, SpeechModelIds.Voice);
        var during = new List<(string Model, SpeechModelInstallState State)>();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(_ =>
        {
            during.Add((_status.RecognitionModelFor(SpeechModelIds.Ribbon), _status.StateOf(SpeechModelIds.Ribbon)));
            return (SpeechFailureKind?)null;
        });

        (await _installer.RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Ribbon, Arg.Any<CancellationToken>());
        during.ShouldBe([(SpeechModelIds.Recognition, SpeechModelInstallState.Installing)]);
        _status.RecognitionModelFor(SpeechModelIds.Ribbon).ShouldBe(SpeechModelIds.Ribbon);
        _status.StateOf(SpeechModelIds.Ribbon).ShouldBe(SpeechModelInstallState.Ready);
    }

    [Test]
    public async Task While_a_model_is_installed_the_state_is_installing()
    {
        Listed();
        var seen = new List<SpeechModelInstallState>();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(_ =>
        {
            seen.Add(_status.Current);
            return (SpeechFailureKind?)null;
        });
        _status.Set(SpeechModelInstallState.FailedWillRetry);

        await _installer.RunOnceAsync(CancellationToken.None);

        seen.ShouldBe([SpeechModelInstallState.Installing, SpeechModelInstallState.Installing]);
    }

    [Test]
    public async Task With_speech_off_nothing_is_asked_and_it_is_not_needed()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None };

        (await _installer.RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.NotNeeded);

        _status.Current.ShouldBe(SpeechModelInstallState.NotNeeded);
        await _client.DidNotReceiveWithAnyArgs().ListInstalledAsync(default!, default);
        await _client.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);
    }

    private void Listed(params string[] ids) =>
        _client.ListInstalledAsync(default!, default).ReturnsForAnyArgs((IReadOnlySet<string>?)ids.ToHashSet(StringComparer.Ordinal));
}
