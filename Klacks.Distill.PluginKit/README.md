# Klacks.Distill.PluginKit

The programming environment for channel plugins of Klacks.Distill. The guide is `docs/channel-plugins.md`.

| Part | Purpose |
|---|---|
| `manifest.schema.json` | JSON Schema (draft-07) of `manifest.json`: every rule of the package design that a schema can express. |
| `recording.schema.json` | JSON Schema of a replay recording. |
| `distill-plugin.d.ts` | The types of the script contract (the original; the template and the plugins carry byte-identical copies in `types/`). |
| `template/` | A ready plugin project to copy. |
| `test/` | Tests of the kit and a stand-in replay that plays recordings without the .NET runner. |

Plugins that ship with Distill live in `../Klacks.Distill.Plugins/` (`hacker-news`, `github`).

## Tests

Needs Node 22.22+ or 24.14+ (the replay uses `node:vm` modules). From this folder:

```
node test/build-all.mjs                  npm ci and npm run build in the template and both plugins
npm test                                 schemas, shared files, every recording of every project, strictness of the replay
node --experimental-vm-modules test/replay-cli.mjs ../Klacks.Distill.Plugins/github     plays one project's recordings
```

The stand-in replay (`test/replay.mjs`) loads `dist/plugin.js` into a bare `node:vm` context, serves only declared routes and checks
the limits it can. Its `htmlToText` only approximates the host's; the .NET runner is the reference.
The dev dependencies of the three projects are never shipped with Distill, so the licence page needs no entry for them.
