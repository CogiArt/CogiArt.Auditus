# Notes for AI agents

- **Helping a person install, update or run Distill?** Read [`INSTALL-WITH-AI.md`](INSTALL-WITH-AI.md) first and follow its rules:
  never ask for passwords, keys, codes or the setup link in the chat, explain and confirm every root command, never weaken the
  firewall, TLS or file permissions, and never run a destructive command without a confirmed backup.
- **Working on the code?** Start with [`README.md`](README.md) and the documents in [`docs/`](docs/); the server scripts are in
  `deploy/` (native installation) and `company-server/` (Docker, several instances).
- **Styling the UI?** Layout may stay in a component; spacing, radius, border width, shadow, font size, letter spacing and
  colours come only from the global tokens in `Klacks.Distill.Ui/src/assets/standard-styles/`, a repeated look becomes a
  global class there, and templates carry no inline styles. Spacing uses the steps; a `calc()` of tokens is only the
  exception for a rare odd size. Rule, token scale and migration status:
  [`docs/style-tokens.md`](docs/style-tokens.md), enforced by `style-tokens-only.guard.spec.ts`.
