// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Tests.Architecture;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The message of a move is written exactly like the recorded sample (made-up values only), and not at all when the receiving app would
/// refuse it.
/// </summary>
[TestFixture]
public class OwnerHandoverMessageTests
{
    private const string SampleFile = "owner-handover-sample.txt";
    private const string OtherHash = "made-up-hash-with-+-and-/";

    private static readonly DateTime Now = new(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);
    private static readonly string Secret = Base32.Encode(Encoding.ASCII.GetBytes("made-up-secret-20-by"));

    [Test]
    public void The_recorded_sample_is_written_byte_for_byte()
    {
        var sample = File.ReadAllBytes(Path.Combine(RepositoryPaths.RepositoryRoot(), "CogiArt.Auditus.Tests", "Samples", SampleFile));
        using var json = JsonDocument.Parse(Encoding.UTF8.GetString(sample).Split('\n')[1]);
        var root = json.RootElement;
        var totp = root.GetProperty("totp");
        var owner = new OwnerAccount
        {
            CreatedUtc = Time(root, "createdUtc"),
            PasswordChangedUtc = Time(root, "passwordChangedUtc"),
            PasswordHash = root.GetProperty("passwordHash").GetString()!,
            TotpLastStep = totp.GetProperty("lastStep").GetInt64(),
            TotpEnrolledUtc = Time(totp, "enrolledUtc"),
        };
        var codes = root.GetProperty("recoveryCodes").EnumerateArray().Select(code => new OwnerRecoveryCode
        {
            CodeHash = code.GetProperty("hash").GetString()!,
            CreatedUtc = Time(code, "createdUtc"),
            UsedUtc = code.GetProperty("usedUtc").ValueKind == JsonValueKind.Null ? null : Time(code, "usedUtc"),
        }).ToList();
        var move = new RunningOwnerMove(root.GetProperty("handover").GetGuid(), owner, codes);

        var message = OwnerHandoverMessage.Write(move, totp.GetProperty("secret").GetString(), Now);

        message.ShouldBe(sample);
    }

    [Test]
    public void Without_an_authenticator_the_message_says_null()
    {
        var message = Encoding.UTF8.GetString(OwnerHandoverMessage.Write(Move(), null, Now)!);

        message.ShouldContain("\"totp\":null");
        message.Split('\n').Length.ShouldBe(4);
    }

    [TestCase("not base32 !")]
    [TestCase("MFRGG")]
    public void A_secret_of_another_form_writes_nothing(string secret) => OwnerHandoverMessage.Write(Move(), secret, Now).ShouldBeNull();

    [Test]
    public void Too_many_recovery_codes_write_nothing()
    {
        OwnerHandoverMessage.Write(Move(codes: OwnerHandoverLimits.RecoveryCodes), Secret, Now).ShouldNotBeNull();
        OwnerHandoverMessage.Write(Move(codes: OwnerHandoverLimits.RecoveryCodes + 1), Secret, Now).ShouldBeNull();
    }

    [Test]
    public void A_message_that_is_too_large_is_not_written()
    {
        var move = Move();
        move.Owner.PasswordHash = new string('a', OwnerHandoverLimits.MessageBytes);

        OwnerHandoverMessage.Write(move, Secret, Now).ShouldBeNull();
    }

    [TestCase(OwnerHandoverLimits.ClockAheadSeconds, true)]
    [TestCase(OwnerHandoverLimits.ClockAheadSeconds + 1, false)]
    public void A_time_too_far_ahead_writes_nothing(int secondsAhead, bool written)
    {
        var ahead = Now.AddSeconds(secondsAhead);
        Action<RunningOwnerMove>[] changes =
        [
            move => move.Owner.CreatedUtc = ahead,
            move => move.Owner.PasswordChangedUtc = ahead,
            move => move.Owner.TotpEnrolledUtc = ahead,
            move => move.RecoveryCodes[0].CreatedUtc = ahead,
            move => move.RecoveryCodes[0].UsedUtc = ahead,
        ];

        foreach (var change in changes)
        {
            var move = Move();
            change(move);
            (OwnerHandoverMessage.Write(move, Secret, Now) is not null).ShouldBe(written);
        }
    }

    [TestCase(OwnerHandoverLimits.StepsAhead, true)]
    [TestCase(OwnerHandoverLimits.StepsAhead + 1, false)]
    public void A_last_step_too_far_ahead_writes_nothing(int stepsAhead, bool written)
    {
        var move = Move();
        move.Owner.TotpLastStep = new DateTimeOffset(Now).ToUnixTimeSeconds() / TotpDefaults.StepSeconds + stepsAhead;

        (OwnerHandoverMessage.Write(move, Secret, Now) is not null).ShouldBe(written);
    }

    private static DateTime Time(JsonElement element, string name) => element.GetProperty(name).GetDateTime();

    private static RunningOwnerMove Move(int codes = 1) => new(
        Guid.NewGuid(),
        new OwnerAccount { PasswordHash = OtherHash, CreatedUtc = Now, PasswordChangedUtc = Now, TotpEnrolledUtc = Now },
        [.. Enumerable.Range(0, codes).Select(_ => new OwnerRecoveryCode { CodeHash = OtherHash, CreatedUtc = Now })]);
}
