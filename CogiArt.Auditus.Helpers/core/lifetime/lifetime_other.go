// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

//go:build !linux

// Non-Linux part of the lifetime binding: nothing to prepare, no parent watch.

package lifetime

// WatchParent is false off Linux: Auditus' Job Object ends the helper with Auditus.
const WatchParent = false

// Prepare does nothing on Windows.
func Prepare() error { return nil }
