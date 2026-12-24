// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The message that hands the owner's sign-in to another app: a first line with name and version, one JSON object, and an end line with
/// the number of the move, each ended by a line feed. It carries the authenticator secret in clear, so it goes only into a pipe, never
/// into a file, a log or an error text.
/// </summary>
public static class OwnerHandoverMessage
{
    private const string FirstLine = "cogiart-owner-handover 1\n";
    private const string LastLineFormat = "\nend {0}\n";

    private static readonly JsonWriterOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <param name="move">What was read while the move runs</param>
    /// <param name="base32Secret">The opened authenticator secret; null without an authenticator</param>
    /// <param name="nowUtc">The moment the limits are checked against</param>
    /// <returns>Null when the message breaks a limit of <see cref="OwnerHandoverLimits"/>, so the other app would refuse it</returns>
    public static byte[]? Write(RunningOwnerMove move, string? base32Secret, DateTime nowUtc)
    {
        if (!IsSecretWhole(base32Secret) || !IsWithinLimits(move, nowUtc))
        {
            return null;
        }

        var number = MoveNumber.Text(move.Number);
        byte[] message =
        [
            .. Encoding.UTF8.GetBytes(FirstLine),
            .. Json(move, number, base32Secret),
            .. Encoding.UTF8.GetBytes(string.Format(null, LastLineFormat, number)),
        ];
        return message.Length <= OwnerHandoverLimits.MessageBytes ? message : null;
    }

    private static bool IsSecretWhole(string? base32Secret) =>
        base32Secret is null || (Base32.TryDecode(base32Secret, out var bytes) && bytes.Length == TotpDefaults.SecretBytes);

    private static bool IsWithinLimits(RunningOwnerMove move, DateTime nowUtc)
    {
        var latest = nowUtc.AddSeconds(OwnerHandoverLimits.ClockAheadSeconds);
        var latestStep = new DateTimeOffset(nowUtc).ToUnixTimeSeconds() / TotpDefaults.StepSeconds + OwnerHandoverLimits.StepsAhead;
        var owner = move.Owner;
        return move.RecoveryCodes.Count <= OwnerHandoverLimits.RecoveryCodes
            && owner.CreatedUtc <= latest
            && owner.PasswordChangedUtc <= latest
            && !(owner.TotpEnrolledUtc > latest)
            && !(owner.TotpLastStep > latestStep)
            && move.RecoveryCodes.All(code => code.CreatedUtc <= latest && !(code.UsedUtc > latest));
    }

    private static byte[] Json(RunningOwnerMove move, string number, string? base32Secret)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer, Options))
        {
            json.WriteStartObject();
            json.WriteString("handover", number);
            json.WriteString("createdUtc", move.Owner.CreatedUtc);
            json.WriteString("passwordChangedUtc", move.Owner.PasswordChangedUtc);
            json.WriteString("passwordHash", move.Owner.PasswordHash);
            WriteTotp(json, move.Owner, base32Secret);
            json.WriteStartArray("recoveryCodes");
            foreach (var code in move.RecoveryCodes)
            {
                json.WriteStartObject();
                json.WriteString("hash", code.CodeHash);
                json.WriteString("createdUtc", code.CreatedUtc);
                WriteTime(json, "usedUtc", code.UsedUtc);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    private static void WriteTotp(Utf8JsonWriter json, OwnerAccount owner, string? base32Secret)
    {
        if (base32Secret is null)
        {
            json.WriteNull("totp");
            return;
        }

        json.WriteStartObject("totp");
        json.WriteString("secret", base32Secret);
        if (owner.TotpLastStep is { } step)
        {
            json.WriteNumber("lastStep", step);
        }
        else
        {
            json.WriteNull("lastStep");
        }

        WriteTime(json, "enrolledUtc", owner.TotpEnrolledUtc);
        json.WriteEndObject();
    }

    private static void WriteTime(Utf8JsonWriter json, string name, DateTime? time)
    {
        if (time is { } value)
        {
            json.WriteString(name, value);
        }
        else
        {
            json.WriteNull(name);
        }
    }
}
