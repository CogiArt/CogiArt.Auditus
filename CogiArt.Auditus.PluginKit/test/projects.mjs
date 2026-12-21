// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The three plugin projects of this repository (the template and the two reference plugins) and the helpers to find them.
 * @param KIT - Folder of the kit
 * @param PROJECTS - The project folders in the order template, hacker-news, github
 */
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

export const KIT = join(dirname(fileURLToPath(import.meta.url)), '..');
export const PLUGINS = join(KIT, '..', 'CogiArt.Auditus.Plugins');
export const PROJECTS = [join(KIT, 'template'), join(PLUGINS, 'hacker-news'), join(PLUGINS, 'github')];
