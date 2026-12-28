// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads what arrived over the bridge between the windows. Anything that does not have exactly the expected shape is ignored (null),
 * so a malformed message never changes a window.
 * @param data - The data of the message event
 */
import { AssistantBridgeCommandName, AssistantBridgeMessageType } from '../constants/assistant-bridge.constants';
import { AssistantBridgeMessage } from '../models/assistant-bridge/assistant-bridge-message.type';

type Fields = Readonly<Record<string, unknown>>;

const isFields = (value: unknown): value is Fields => typeof value === 'object' && value !== null && !Array.isArray(value);
const isText = (value: unknown): value is string => typeof value === 'string';
const isId = (value: unknown): value is string => isText(value) && value !== '';
const isTextOrNull = (value: unknown): boolean => value === null || isText(value);
const isFlag = (value: unknown): value is boolean => typeof value === 'boolean';

const isNote = (value: unknown): boolean => isFields(value) && isText(value['id']) && isText(value['topic']);

const isCard = (value: unknown): boolean =>
  isFields(value) &&
  isTextOrNull(value['pendingId']) &&
  isTextOrNull(value['logId']) &&
  isId(value['kind']) &&
  isId(value['state']) &&
  typeof value['count'] === 'number' &&
  Array.isArray(value['notes']) &&
  value['notes'].every(isNote) &&
  isTextOrNull(value['value']) &&
  isTextOrNull(value['before']) &&
  isFlag(value['canUndo']);

const isLine = (value: unknown): boolean =>
  isFields(value) &&
  isId(value['key']) &&
  (value['role'] === 'User' || value['role'] === 'Assistant') &&
  isText(value['content']) &&
  isText(value['createdUtc']) &&
  (value['withoutLookup'] === undefined || isFlag(value['withoutLookup'])) &&
  (value['action'] === undefined || isCard(value['action']));

const isState = (value: unknown): boolean =>
  isFields(value) &&
  isFlag(value['running']) &&
  isTextOrNull(value['currentSkill']) &&
  isTextOrNull(value['errorCode']) &&
  isFlag(value['clearing']) &&
  isFlag(value['actionBusy']) &&
  isFlag(value['barVisible']) &&
  isTextOrNull(value['speechFailureKey']);

const isAbsentOr = (value: unknown, is: (given: unknown) => boolean): boolean => value === undefined || is(value);

const isSettings = (value: Fields): boolean =>
  isAbsentOr(value['theme'], isId) &&
  isAbsentOr(value['language'], isId) &&
  isAbsentOr(value['talkMode'], isFlag) &&
  isAbsentOr(value['bargeIn'], isFlag) &&
  isAbsentOr(value['pauseMs'], Number.isFinite);

const isCommand = (value: Fields): boolean => {
  switch (value['command']) {
    case AssistantBridgeCommandName.STOP:
    case AssistantBridgeCommandName.CLEAR:
    case AssistantBridgeCommandName.SETUP_HELP:
    case AssistantBridgeCommandName.NOTIFICATION_HELP:
      return true;
    case AssistantBridgeCommandName.CONFIRM:
    case AssistantBridgeCommandName.CANCEL:
      return isId(value['key']) && isId(value['pendingId']);
    case AssistantBridgeCommandName.UNDO:
      return isId(value['key']) && isId(value['logId']);
    default:
      return false;
  }
};

const isMessage = (value: Fields): boolean => {
  switch (value['type']) {
    case AssistantBridgeMessageType.HELLO:
    case AssistantBridgeMessageType.SIGNED_IN:
    case AssistantBridgeMessageType.SIGNED_OUT:
    case AssistantBridgeMessageType.PANEL_SHOWN:
    case AssistantBridgeMessageType.PANEL_CLOSED:
    case AssistantBridgeMessageType.CLOSE_PANEL:
      return true;
    case AssistantBridgeMessageType.SETTINGS_CHANGED:
      return isSettings(value);
    case AssistantBridgeMessageType.STATE:
      return isState(value['state']);
    case AssistantBridgeMessageType.LINES:
      return isFlag(value['replace']) && Array.isArray(value['lines']) && value['lines'].every(isLine);
    case AssistantBridgeMessageType.COMMAND:
      return isCommand(value);
    default:
      return false;
  }
};

export function assistantBridgeMessageOf(data: unknown): AssistantBridgeMessage | null {
  return isFields(data) && isMessage(data) ? (data as unknown as AssistantBridgeMessage) : null;
}
