# Passes, the first read and the page "Abgelegt und aufgegeben"

## A pass

A pass ("Abruf") reads every enabled mailbox and chat account, read-only, and writes a note for every new message. Advertising, newsletters and other automatic mails are put aside without a note. Passes run by themselves (see automatic reading); the page "Abruf" and "Jetzt abrufen" on the dashboard start one by hand. Only one pass runs at a time; the page shows how far a running pass is and the outcome of the last one. When a pass read or processed no message, the page says so; an account that reports an error below could not be read.

On the page "Abruf" every command is an icon with a tooltip. The start ("Abruf jetzt starten") in the card "Abruf jetzt" shows the same circling arrows as the menu item "Abruf"; while a pass runs it turns into a spinner and cannot be pressed. The magnifying glass only reads the display again and never starts a pass: at "Letzter Abruf" ("Stand neu laden") it fetches the latest status, which the owner needs when an automatic pass ran while the page stood open (the page follows a pass by itself only while one runs); next to the status ("Erneut prüfen", shown only when Distill did not answer) it asks again; at the accounts ("Konten neu laden", shown only when the list could not be read) it reads the account list again. "Jetzt abrufen" on the dashboard is the same start, with the same symbol and spinner.

A symbol means the same everywhere in Distill: the circling arrows only start a pass; the magnifying glass looks something up and changes nothing (search, reload a settings card, "Erneut prüfen" in a sign-in dialog); the step back to the start ("Neu starten") begins a sign-in, a link or a stopped helper program again; the cloud with an arrow down ("Modelle aktualisieren") asks the providers for their models; the arrow turning left puts an earlier value back (undo, "Standard verwenden").

## The first read of a new account

When an account is connected, Distill fetches only a little of the time before:
- Slack: at most 50 messages from the 7 days before connecting, the newest from the conversations and mentions it reaches first; not the rest of that week.
- Telegram: notes of at most 50 messages from the 7 days before; older messages never become notes.
- Mastodon: at most 50 messages from those 7 days, newest first.
- Hacker News: at most 50 replies from those 7 days, newest first; replies to items older than 15 days are left out.
- Discourse and Misskey: at most 20 messages from those 7 days, newest first.
After that Distill reads what arrives new: Slack, Mastodon and Hacker News at most 50 messages per pass, Discourse and Misskey at most 20.

## The page "Abgelegt und aufgegeben"

Distill never deletes, moves or marks anything as read in a mailbox or chat account. This page lists two things:
- Stored ("Abgelegt"): advertising, newsletters and other automatic mails that Distill put aside without a note. "wird nachgeprüft" means Distill has not decided yet and a later pass looks again; "wichtig, wartet" means it judged the mail important after all and writes a note at one of the next passes; "erledigt" means it stays without a note.
- Given up ("Aufgegeben"): a mail that failed in three passes in a row is skipped and listed here, so the mails behind it are still read; it stays unchanged in the mailbox and the owner reads it there. A Slack, Telegram, Mastodon, Hacker News, Discourse or Misskey message lands here when Distill could not write a note for it after three tries, or at once when a waiting message no longer exists there.

The id under an entry helps to find it again: for a mail the number after the colon is the mail's number in its folder on the mail server (UID). Many mail programs do not show it; sender and subject, where stored, are the easier way.

The assistant can list stored and given-up messages (list_bulk_messages, list_failed_messages); it cannot retry or delete them.
