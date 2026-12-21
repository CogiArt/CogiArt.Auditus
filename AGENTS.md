# Notes for AI agents

- **Helping a person install, update or run Auditus?** Read [`INSTALL-WITH-AI.md`](INSTALL-WITH-AI.md) first and follow its rules:
  never ask for passwords, keys, codes or the setup link in the chat, explain and confirm every root command, never weaken the
  firewall, TLS or file permissions, and never run a destructive command without a confirmed backup.
- **Working on the code?** Start with [`README.md`](README.md) and the documents in [`docs/`](docs/); the server scripts are in
  `deploy/` (native installation) and `company-server/` (Docker, several instances).
- **Styling the UI?** Layout may stay in a component; spacing (also scroll margin and padding, border spacing), radius, border
  width, shadow, font family, font size, letter spacing, background image and colours come only from the global tokens in `CogiArt.Auditus.Ui/src/assets/standard-styles/`, a repeated look becomes a
  global class there, and templates carry no inline styles. Spacing uses the steps; a `calc()` of tokens is only the
  exception for a rare odd size. Since 2026-12-13 every file follows the rule (no allowlist); a new literal fails the guard
  `style-tokens-only.guard.spec.ts`, and so does a `var(--name)` that nothing defines (Bootstrap `--bs-*` only where the app
  sets them). Rule, final token list and open points: [`docs/style-tokens.md`](docs/style-tokens.md).
- **Command icons?** A symbol with a meaning (start a pass, look up, restart, update a list, undo) comes from the one
  vocabulary `CogiArt.Auditus.Ui/src/app/presentation/shared/icon-command/command-icons.constants.ts`; circling arrows only start a pass.
  Table: `CogiArt.Auditus.Ui/README.md`, section "Command icons", enforced by `command-icons-vocabulary.guard.spec.ts`.
