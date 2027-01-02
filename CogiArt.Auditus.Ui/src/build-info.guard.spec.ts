// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { join } from 'path';

const script = (path: string): string => readFileSync(join(process.cwd(), '..', 'deploy', path), 'utf8');

describe('the build identity of a release', () => {
  it('is written by the Linux build before the web UI is built', () => {
    const lines = script('build-release.sh');
    const written = lines.indexOf('"$version" "$(git -C "$src" rev-parse "$commit")" > "$src/CogiArt.Auditus.Ui/src/build-info.ts"');

    expect(written).toBeGreaterThan(-1);
    expect(written).toBeLessThan(lines.indexOf('npm run build --silent'));
  });

  it('is written by the Windows build for a clean tree only, and taken back afterwards', () => {
    const lines = script('windows/build-windows-bundle.ps1');

    expect(lines).toMatch(/if \(-not \$changes\) \{\s*\[IO\.File\]::WriteAllText\(\$buildInfo, [^\n]*\$Version[^\n]*\$commit/);
    expect(lines).toMatch(/Invoke-NpmBuild \$uiFolder\s*\}\s*finally \{\s*\[IO\.File\]::WriteAllBytes\(\$buildInfo, \$committedBuildInfo\)/);
  });
});
