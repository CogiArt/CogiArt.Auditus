# CogiArt.Auditus.PluginKit

The programming environment for channel plugins of CogiArt.Auditus. The guide is `docs/channel-plugins.md`.

| Part | Purpose |
|---|---|
| `manifest.schema.json` | JSON Schema (draft-07) of `manifest.json`: every rule of the package design that a schema can express. |
| `recording.schema.json` | JSON Schema of a replay recording. |
| `auditus-plugin.d.ts` | The types of the script contract (the original; the template and the plugins carry byte-identical copies in `types/`). |
| `template/` | A ready plugin project to copy (`auditus-plugin new` copies it). |
| `cli/` | The .NET command-line tool `auditus-plugin`: `new`, `validate`, `run --replay\|--live`, `pack`, `sign`. It runs the server's own package reader, sandbox and guarded client. |
| `test/` | Node tests of the kit files, and a quick replay that plays recordings without .NET. |

Plugins that ship with Auditus live in `../CogiArt.Auditus.Plugins/` (`hacker-news`, `github`). `hacker-news` is only a runnable example
("Hacker News (example)", `"example": true` in `packages/index.json`): Auditus has a built-in Hacker News channel.

## The tool

```
dotnet build cli -c Release
cli/bin/Release/net10.0/auditus-plugin --help
```

The guide `docs/channel-plugins.md` (section 11) lists every command, option and exit code. The .NET tests in `CogiArt.Auditus.Tests/PluginKit`
play all recordings of both reference plugins against the committed packages in `../CogiArt.Auditus.Plugins/packages/` and check that each
package equals its readable source and its entry in `index.json`.

## Tests of the kit files

Needs Node 22.22+ or 24.14+ (the replay uses `node:vm` modules). From this folder:

```
node test/build-all.mjs                  npm ci and npm run build in the template and both plugins
npm test                                 schemas, shared files, every recording of every project, strictness of the replay
node --experimental-vm-modules test/replay-cli.mjs ../CogiArt.Auditus.Plugins/github     plays one project's recordings
```

The quick replay (`test/replay.mjs`) loads `dist/plugin.js` into a bare `node:vm` context, serves only declared routes and checks the
limits it can. It is not the sandbox of the server: the real replay is `auditus-plugin run <plugin> --replay recordings`, which uses the
server's runner and its output rules, its `auditus.htmlToText` and all of its limits. When the two disagree, the tool is right.
The dev dependencies of the three projects are never shipped with Auditus, so the licence page needs no entry for them.
