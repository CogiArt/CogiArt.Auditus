// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const SIGN_IN_EVENT_KIND_KEYS: Readonly<Record<string, string>> = {
  SignIn: 'profile.sign-ins.kind.sign-in',
  Setup: 'profile.sign-ins.kind.setup',
  PasswordChange: 'profile.sign-ins.kind.password-change',
  SignOut: 'profile.sign-ins.kind.sign-out',
  DeviceSignOut: 'profile.sign-ins.kind.device-sign-out',
  SignOutEverywhere: 'profile.sign-ins.kind.sign-out-everywhere',
  AddressLocked: 'profile.sign-ins.kind.address-locked',
  PasswordPathLocked: 'profile.sign-ins.kind.password-path-locked',
  RecoveryPathLocked: 'profile.sign-ins.kind.recovery-path-locked',
  PasswordChangeLocked: 'profile.sign-ins.kind.password-change-locked',
  SignInReset: 'profile.sign-ins.kind.sign-in-reset',
  TotpEnabled: 'profile.sign-ins.kind.totp-enabled',
  TotpDisabled: 'profile.sign-ins.kind.totp-disabled',
  RecoveryCodesRenewed: 'profile.sign-ins.kind.recovery-codes-renewed',
  StepUp: 'profile.sign-ins.kind.step-up',
  StepUpLocked: 'profile.sign-ins.kind.step-up-locked',
  SecondFactorRefused: 'profile.sign-ins.kind.second-factor-refused',
  PasskeyAdded: 'profile.sign-ins.kind.passkey-added',
  PasskeyRemoved: 'profile.sign-ins.kind.passkey-removed',
  LocksLifted: 'profile.sign-ins.kind.locks-lifted',
  NotificationRecipientChanged: 'profile.sign-ins.kind.notification-recipient-changed',
  NotificationRecipientRemoved: 'profile.sign-ins.kind.notification-recipient-removed',
  LlmProviderEndpointChanged: 'profile.sign-ins.kind.llm-provider-endpoint-changed',
  PrivateDestinationsChanged: 'profile.sign-ins.kind.private-destinations-changed',
  ChannelPluginsChanged: 'profile.sign-ins.kind.channel-plugins-changed',
  AppConnected: 'profile.sign-ins.kind.app-connected',
  OwnSessionsKept: 'profile.sign-ins.kind.own-sessions-kept',
  EmergencyLinkCreated: 'profile.sign-ins.kind.emergency-link-created',
  SignInMoveBegun: 'profile.sign-ins.kind.sign-in-move-begun',
  SignInMoveAborted: 'profile.sign-ins.kind.sign-in-move-aborted',
  SignInHandedOver: 'profile.sign-ins.kind.sign-in-handed-over',
  SignInHandedOverAtStart: 'profile.sign-ins.kind.sign-in-handed-over-at-start',
  SignInTakenBack: 'profile.sign-ins.kind.sign-in-taken-back',
  PendingChangesCancelled: 'profile.sign-ins.kind.pending-changes-cancelled',
  ConnectedToHouse: 'profile.sign-ins.kind.connected-to-house',
  HouseAiAddressChanged: 'profile.sign-ins.kind.house-ai-address-changed',
  HouseCredentialsChanged: 'profile.sign-ins.kind.house-credentials-changed',
  HouseUnreachable: 'profile.sign-ins.kind.house-unreachable',
  HouseReachableAgain: 'profile.sign-ins.kind.house-reachable-again',
  HouseLinkEnded: 'profile.sign-ins.kind.house-link-ended',
  HouseCredentialsNotNamed: 'profile.sign-ins.kind.house-credentials-not-named',
};

export const SIGN_IN_EVENT_METHOD_KEYS: Readonly<Record<string, string>> = {
  PasswordTotp: 'profile.sign-ins.method.totp',
  PasswordRecoveryCode: 'profile.sign-ins.method.recovery-code',
  Passkey: 'profile.sign-ins.method.passkey',
  House: 'profile.sign-ins.method.house',
  EmergencyLink: 'profile.sign-ins.method.emergency-link',
};

export const SIGN_IN_EVENT_KIND_FALLBACK_KEY = 'profile.sign-ins.kind.unknown';

export const SIGN_IN_EVENT_NOTICE_KINDS: readonly string[] = [
  'ConnectedToHouse',
  'HouseAiAddressChanged',
  'HouseCredentialsChanged',
  'HouseUnreachable',
  'HouseReachableAgain',
  'HouseLinkEnded',
  'HouseCredentialsNotNamed',
];

export const SIGN_IN_EVENT_LOCK_KINDS: readonly string[] = [
  'AddressLocked',
  'PasswordPathLocked',
  'RecoveryPathLocked',
  'PasswordChangeLocked',
  'StepUpLocked',
];

export const SIGN_IN_EVENT_OUTCOME_KINDS: readonly string[] = [
  'SignIn',
  'Setup',
  'PasswordChange',
  'StepUp',
  'TotpEnabled',
  'TotpDisabled',
  'PasskeyAdded',
  'PendingChangesCancelled',
];

export const SIGN_IN_EVENT_FAILED = 'Failed';

export const SIGN_IN_EVENT_ANNOUNCED = 'Announced';

export const SIGN_IN_EVENT_REMINDER = 'Reminder';

export const SIGN_IN_EVENT_OUTCOME_KEYS: Readonly<Record<string, string>> = {
  Succeeded: 'profile.sign-ins.outcome.succeeded',
  Failed: 'profile.sign-ins.outcome.failed',
  Announced: 'profile.sign-ins.outcome.announced',
  Reminder: 'profile.sign-ins.outcome.reminder',
};
