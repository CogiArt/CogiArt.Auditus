// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

public enum PluginAuthType
{
    Bearer = 0,
    Header = 1,
    Basic = 2,
    Body = 3,
}
