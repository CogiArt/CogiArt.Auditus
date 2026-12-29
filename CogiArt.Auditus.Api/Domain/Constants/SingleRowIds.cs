// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// Fixed primary keys of the tables that hold at most one row. The key and a check constraint keep a second row out, also when
/// two inserts race.
/// </summary>
public static class SingleRowIds
{
    public const int OwnerAccount = 1;
    public const int AuditusSetting = 1;
    public const int LinkedDeviceKey = 1;
    public const int ProfilePicture = 1;
    public const int OwnerNotificationSetting = 1;
    public const int McpSetting = 1;
    public const int ChannelSetupGuide = 1;
    public const int MicrosoftSignInSetting = 1;
    public const int ChannelVault = 1;
    public const int BriefingMark = 1;
    public const int StartGreetingDayMark = 1;
    public const int SharedAiSelection = 1;
    public const int KeptConversationRetention = 1;
}
