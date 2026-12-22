// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reserved same-origin paths through which the input bar /bar talks to the client shell (Ianus) without any IPC: the bar page
 * navigates there, the shell cancels the navigation and acts. They are the signal contract BAR_CONTRACT_VALUE the shell already
 * speaks with its other roles and must stay equal to the shell's. They are sent only inside a shell window.
 * - BAR_CLOSE_URL: fold the bar away (the chevron).
 * - BAR_ESCAPE_URL: Escape in the bar; the shell hides the panel when it is visible, else folds.
 * - BAR_SENT_URL with BAR_ORDER_PARAMETER: a question was sent; show the panel docked to the bar. The contract names an order id;
 *   Auditus has none and sends a fresh random id per question.
 * - BAR_LOGIN_URL: open the text window on the sign-in page.
 * - BAR_TOGGLE_ANSWER_URL: show or hide the panel.
 * - BAR_SETTINGS_URL: open the settings page in the text window.
 * - BAR_READY_URL: the bar page has started; the shell keeps the bar hidden until then.
 * - BAR_DRAG_URL: the primary button went down on the grip; the shell moves the window while the button is held.
 */
export const BAR_CLOSE_URL = '/bar/__close';
export const BAR_ESCAPE_URL = '/bar/__escape';
export const BAR_SENT_URL = '/bar/__sent';
export const BAR_ORDER_PARAMETER = 'orderId';
export const BAR_LOGIN_URL = '/bar/__login';
export const BAR_TOGGLE_ANSWER_URL = '/bar/__toggle-answer';
export const BAR_SETTINGS_URL = '/bar/__settings';
export const BAR_READY_URL = '/bar/__ready';
export const BAR_CONTRACT_PARAMETER = 'contract';
export const BAR_CONTRACT_VALUE = '1';
export const BAR_DRAG_URL = '/bar/__drag';
