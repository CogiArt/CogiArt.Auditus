// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the server-side owner sessions. A session is found by the hash of the id in its cookie; ending a session
/// writes its revocation time, and only the sweep deletes rows.
/// </summary>
public interface IOwnerSessionRepository
{
    /// <summary>
    /// Adds the session in one transaction that locks the owner row: only while the stored credential version is still
    /// <paramref name="verifiedCredentialVersion"/> (a password change, an authenticator switched on or off, new recovery codes, a removed passkey or a sign
    /// out everywhere that committed meanwhile wins and nothing is added), and when
    /// <paramref name="maxActive"/> sessions would be exceeded, the longest unused ones are revoked first (a restricted session only
    /// ever revokes restricted ones). The session the sign-in replaces
    /// (the still valid cookie of the same browser) is revoked in the same transaction before the count, so a sign-in again from the same
    /// browser never takes a second slot. A derived session is not taken here (<see cref="AddDerivedAsync"/>).
    /// </summary>
    /// <param name="session">The new session; its creation time is the moment the active sessions are counted at</param>
    /// <param name="verifiedCredentialVersion">The credential version of the owner row this sign-in was checked against</param>
    /// <param name="maxActive">How many sessions may be active together, the new one included</param>
    /// <param name="replacedSessionId">The session of the cookie this sign-in came with; null when it came without a valid one</param>
    /// <returns>False when no owner exists, the credential version changed meanwhile, or a session restricted to the recovery way finds no
    /// restricted session to push out of a full list, or the own door is closed and the session is not one of a passkey, or the sign-in is being moved to another app; then nothing is revoked
    /// either</returns>
    Task<bool> AddAsync(
        OwnerSession session, long verifiedCredentialVersion, int maxActive, Guid? replacedSessionId, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a derived session (<see cref="Domain.Enums.OwnerAuthMethod.House"/>) in one transaction that locks the owner row, only while the
    /// stored credential version is still <paramref name="verifiedCredentialVersion"/>. The own door is not asked: the owner did not come
    /// through it. When <paramref name="maxActive"/> sessions would be exceeded, the longest unused derived ones are revoked first (by a
    /// restricted session only restricted derived ones), never an own one.
    /// </summary>
    /// <param name="session">The new session; its creation time is the moment the active sessions are counted at</param>
    /// <param name="verifiedCredentialVersion">The credential version of the owner row this sign-in was checked against</param>
    /// <param name="maxActive">How many sessions may be active together, own ones and the new one included</param>
    /// <returns>False when no owner exists, the credential version changed meanwhile, or too few sessions may be pushed out of a full
    /// list; then nothing is revoked either</returns>
    Task<bool> AddDerivedAsync(OwnerSession session, long verifiedCredentialVersion, int maxActive, CancellationToken cancellationToken);

    /// <summary>The session with this hash that is active at <paramref name="nowUtc"/> (<see cref="OwnerSession.ActiveAt"/>), or
    /// null.</summary>
    /// <param name="tokenHash">Lower-case hex SHA-256 of the session id in the cookie</param>
    /// <param name="nowUtc">The moment the expiry is checked against</param>
    Task<OwnerSession?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the last use and the new idle end of an unrevoked session, but only when it was last seen before
    /// <paramref name="seenBeforeUtc"/>, so a burst of requests writes the row at most once per interval.
    /// </summary>
    /// <param name="id">The session</param>
    /// <param name="seenUtc">The moment of the request</param>
    /// <param name="idleExpiresUtc">The new end of the idle time</param>
    /// <param name="seenBeforeUtc">Only an older last use is overwritten</param>
    Task TouchAsync(Guid id, DateTime seenUtc, DateTime idleExpiresUtc, DateTime seenBeforeUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Renews the freshness of one session that is active at <paramref name="authenticatedUtc"/> after a step-up: only
    /// <c>authenticated_utc</c> changes (and, for a passkey step-up, <c>passkey_verified_utc</c>), never the id, the token hash or any end
    /// (login design §4.3).
    /// </summary>
    /// <param name="id">The session</param>
    /// <param name="authenticatedUtc">The moment of the step-up</param>
    /// <param name="byPasskey">True when a passkey proved the step-up</param>
    /// <returns>False when no such active session exists, or the own door is closed and no passkey proved the step-up</returns>
    Task<bool> RenewAuthenticationAsync(Guid id, DateTime authenticatedUtc, bool byPasskey, CancellationToken cancellationToken);

    /// <summary>
    /// The owner proved password and code at the other app for this one session: one conditional update of <c>authenticated_utc</c> of an
    /// active session that is not restricted to the recovery way; never its id, its end or its passkey proof. The own door is not asked.
    /// </summary>
    /// <param name="id">The session</param>
    /// <param name="authenticatedUtc">The moment of the proof</param>
    /// <returns>False when no such active, unrestricted session exists</returns>
    Task<bool> ConfirmByHouseAsync(Guid id, DateTime authenticatedUtc, CancellationToken cancellationToken);

    /// <summary>The sessions active at <paramref name="nowUtc"/>, the most recently used first.</summary>
    /// <param name="nowUtc">The moment the expiry is checked against</param>
    Task<IReadOnlyList<OwnerSession>> ListActiveAsync(DateTime nowUtc, CancellationToken cancellationToken);

    /// <param name="id">The session</param>
    /// <param name="nowUtc">The moment the expiry is checked against</param>
    Task<bool> IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Stores the session of an emergency link in one transaction that locks the owner row at the verified version. It takes no
    /// place of the limit and revokes nothing.</summary>
    /// <returns>False when the credential version changed meanwhile; then nothing is written</returns>
    Task<bool> AddEmergencyAsync(OwnerSession session, long verifiedCredentialVersion, CancellationToken cancellationToken);

    /// <summary>Ends the session of an emergency link, also one whose time has passed; never another kind.</summary>
    Task RevokeEmergencyAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken);

    /// <returns>True for a stored session of an emergency link, ended or not</returns>
    Task<bool> IsEmergencyAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Like <see cref="RevokeAsync"/>, for a derived session only (<see cref="Domain.Enums.OwnerAuthMethod.House"/>).</summary>
    /// <returns>False when no such active derived session exists</returns>
    Task<bool> RevokeDerivedAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>Revokes one session that is active at <paramref name="revokedUtc"/> and, in the same transaction under the owner row lock,
    /// deletes the waiting link codes. The credential version stays.</summary>
    /// <returns>False when no such active session exists</returns>
    Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Ends the derived sessions (<see cref="Domain.Enums.OwnerAuthMethod.House"/>) opened up to <paramref name="untilUtc"/>, that moment
    /// included, and, when there were any, deletes the waiting link codes in the same transaction under the owner row lock. Never an own
    /// session, never the session of an emergency link and never one opened later. The credential version stays: it belongs to the
    /// credentials of this app.
    /// </summary>
    /// <param name="untilUtc">The last moment of opening that is ended</param>
    /// <param name="endedUtc">The moment written as the end; sessions that ran out before it are left as they are</param>
    /// <returns>The number of sessions ended</returns>
    Task<int> EndDerivedOpenedUntilAsync(DateTime untilUtc, DateTime endedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// The counterpart of <see cref="EndDerivedOpenedUntilAsync"/>: ends the own sessions opened up to <paramref name="untilUtc"/>, by the
    /// same rules, and never a derived one.
    /// </summary>
    /// <param name="untilUtc">The last moment of opening that is ended</param>
    /// <param name="endedUtc">The moment written as the end</param>
    /// <returns>The number of sessions ended</returns>
    Task<int> EndOwnOpenedUntilAsync(DateTime untilUtc, DateTime endedUtc, CancellationToken cancellationToken);

    /// <summary>Revokes every session that is not revoked yet and, in the same transaction, raises the credential version of the owner,
    /// so a sign-in that read the owner row before opens nothing. The emergency links end too. As in the library, the app a derived
    /// session came from is not told.</summary>
    /// <returns>The number of sessions revoked</returns>
    Task<int> RevokeAllAsync(DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>Deletes every session that was revoked, or ran out of idle or absolute time, before <paramref name="cutoffUtc"/>.</summary>
    /// <returns>The number of rows deleted</returns>
    Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
