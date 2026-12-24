// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
// Reads the JSON report of the UI tests (argument: its path), writes the counts and the name of every test that neither passed
// nor failed to the job summary, and fails when there is no report or not a single test was executed.
import { appendFileSync, readFileSync } from 'node:fs';

const report = JSON.parse(readFileSync(process.argv[2], 'utf8'));
const tests = report.testResults.flatMap((file) => file.assertionResults);
const passed = tests.filter((test) => test.status === 'passed').length;
const failed = tests.filter((test) => test.status === 'failed').length;
const skipped = tests.filter((test) => test.status !== 'passed' && test.status !== 'failed');

const lines = ['### UI tests', '', `Passed: ${passed}, failed: ${failed}, skipped or not run: ${skipped.length}`];
if (skipped.length > 0) {
  lines.push('', '````', ...skipped.map((test) => `${test.status}: ${test.fullName}`).sort(), '````');
}

console.log(lines.join('\n'));
if (process.env.GITHUB_STEP_SUMMARY) {
  appendFileSync(process.env.GITHUB_STEP_SUMMARY, `${lines.join('\n')}\n`);
}

if (passed + failed === 0) {
  console.error('No test was executed.');
  process.exit(1);
}
