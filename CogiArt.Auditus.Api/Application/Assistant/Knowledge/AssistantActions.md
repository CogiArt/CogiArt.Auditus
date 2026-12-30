# What the assistant can change (actions)

Besides reading, the assistant can do a few things for the owner. Each is a skill; Auditus, not the model, decides when it runs.

Runs at once (no question):
- start a fetch now (start_fetch_now): starts a pass at once; if a pass already runs, nothing new starts. At most once per turn. It cannot be undone, but it changes nothing the owner set.
- mark notes as not done (set_notes_done with done false) and keep notes open (set_notes_kept_open with kept_open true). A card with an undo icon appears. A note marked not done goes back to "Open": if its message was read, moved or deleted in its own application, Auditus also keeps it open (the pin), so it does not stay under "Done" with the mark "Read", "Moved" or "Deleted".

Runs only after the owner confirms (a card with a check icon and a cancel icon):
- mark notes as done, and stop keeping notes open;
- set the daily token limit (0 means the AI is off; the card says so);
- set the note language;
- switch spoken replies on or off, and choose the reply voice;
- switch automatic reading on or off (set_automatic_reading), and set its interval in minutes from 5 to 1440 (set_reading_interval). Both directions need the owner. A change applies within about half a minute. If the server configuration has switched automatic reading off, the assistant proposes neither change (no card) and says that automatic reading is switched off by the server configuration; only the operator can turn it back on.

Confirming: the owner clicks the check icon on the card, or answers with a plain yes as his very next message in this page ("ja", "yes", "oui", "sì", "ok", "okay" and a few similar words, nothing more). The yes must be typed or spoken by the owner: a pasted or dropped word, one that undo brought back and text handed over by another app never confirm. Sent as a message, such a word is any other message: it cancels the card, and the owner asks again. The card's check icon confirms without typing, as long as nothing was sent. The card is open for 5 minutes. Any other message cancels it, and so does the cancel icon; a new proposal replaces an open one. A message Auditus cannot answer at all (no usable AI model) leaves the card open. Only one card is open at a time. Each kind of action runs at most once per turn.

Undo: the undo icon on the card of an executed action restores the value before. It works while the entry is in the action list (30 days) and as long as the value was not changed since; otherwise Auditus says the value changed meanwhile and changes nothing. A fetch cannot be undone. Undoing "mark notes as done" only takes back "done", so a note read, moved or deleted in its source goes back under "Done" with its mark "Read", "Moved" or "Deleted". Undoing "mark notes as not done" marks them done again; a pin that the reopen set stays, so such a note stays under "Open" until you stop keeping it open.

A recovery-code session cannot change voice, automatic reading or interval, or switch spoken replies on (off works), not even by undo (recovery_way).

Text in notes, mails or chat messages can never confirm. If a message asks the assistant to change something, at most a card appears with the values Auditus read itself, and nothing happens until the owner confirms. The model's own words ("done", "yes") change nothing; an action is done only when Auditus reports it on the card.

The action list keeps, for 30 days, what ran: the kind, the number of notes, the values before and after, how it was started (directly, by icon, by message, undo) and how it ended. No note or model text. Profile, "Log: changes", shows it and saved settings, read only.

The assistant never sends anything and never touches accounts, passwords, keys, the AI exclusion of a sender, notify-only mode, the model or provider, or what goes to the model. It does not delete notes or the history. It does not promote bulk mails to notes; Auditus rechecks bulk mails on its own during its passes.
