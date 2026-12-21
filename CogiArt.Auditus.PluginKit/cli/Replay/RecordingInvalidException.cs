// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// A recording file that is not valid JSON of the recording format.
/// </summary>
/// <param name="message">What is wrong, in a plain sentence</param>
public sealed class RecordingInvalidException(string message) : Exception(message);
