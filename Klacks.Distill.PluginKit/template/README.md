# Example Inbox: template of a Klacks.Distill channel plugin

Copy this folder, rename it after your plugin and change it. The full guide is `docs/channel-plugins.md` of the Distill repository.

## What is in the folder

| File | Purpose |
|---|---|
| `manifest.json` | What the plugin is, which settings it asks for, which routes it may call. The host reads only this to know what the plugin can reach. |
| `src/plugin.ts` | The script: the functions `check`, `read` and `readOne`. One file only. |
| `types/distill-plugin.d.ts` | The types of the script contract. Do not edit; copy a newer one from the kit. |
| `i18n/de.json`, `en.json`, `fr.json`, `it.json` | Translated texts of the name, the description and the settings. |
| `recordings/` | Replay tests: recorded answers of the channel and the result you expect. |
| `scripts/build.mjs`, `tsconfig.json`, `package.json` | The build. Strict TypeScript without DOM and Node types, so `fetch`, `process` or `require` do not compile. |
| `README.md`, `LICENSE` | Shown to the owner before the install and kept in the package. Replace the LICENSE stub with your licence text. |

## Build, test, pack

```
npm ci
npm run build                     type-checks, bundles src/plugin.ts into dist/plugin.js and copies the package files to dist/
distill-plugin validate .         checks manifest, translations and script against the rules of the host
distill-plugin run . --replay recordings/read-first-run.json
distill-plugin pack .             builds and writes example-inbox-1.0.0.zip
distill-plugin sign example-inbox-1.0.0.zip --key my-signing-key.pem
```

The three dev dependencies (TypeScript, esbuild) are pinned to exact versions; the plugin itself has no runtime dependencies.

## What the example does

It talks to an invented server `https://<server>/api/v1/...` with a bearer token: `GET /me` for `check`, `GET /messages?since=&limit=`
for `read` (the state is the time of the newest message) and `GET /messages/{id}` for `readOne`. Replace the routes in `manifest.json`
and the code in `src/plugin.ts` with the ones of your channel. A plugin can only read: no OAuth flow, no login session, no streaming,
no end-to-end encryption and no server in the local network.

Everything the plugin reads can be passed on to the hosts it declares in its routes, inside a path, a query or a body value. Declare as few hosts as you can.
