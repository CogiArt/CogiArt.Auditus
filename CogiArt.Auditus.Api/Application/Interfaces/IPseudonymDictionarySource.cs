// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Builds the masking dictionary of one turn from the current data: sender names, handles, hosts and account user names, without the
/// names of verified known services. A failure is not swallowed: a turn without a dictionary must not reach a model.
/// </summary>
public interface IPseudonymDictionarySource
{
    Task<PseudonymDictionary> BuildAsync(CancellationToken cancellationToken);

    /// <param name="senderNames">Names that are masked as well, such as those of a message that is just being read</param>
    /// <param name="senderAddresses">Addresses that are masked as well</param>
    /// <param name="cancellationToken">Cancels the read</param>
    Task<PseudonymDictionary> BuildAsync(
        IReadOnlyCollection<string> senderNames, IReadOnlyCollection<string> senderAddresses, CancellationToken cancellationToken);
}
