# The start greeting

When the owner opens Auditus signed in, a small bubble at the assistant bar may greet him, with a play icon when the voice can read it aloud and a close icon. It goes away by itself 15 seconds after it is shown (counted again after reading aloud; never while it is read, still asks something, or the pointer or the keyboard focus is on it); the overlay keeps it as its first line. It is not part of the history.

When: the first greeting of each installation day is the full one (decided by the server, so two tabs do not both get it). Every further greeting that day is short, "welcome back": a fixed template without facts, never the model. The day of the full greeting is stored, so a restart of Auditus (an update) does not bring a second one.

Welcome: when a fresh installation still lacks a first step and the full greeting has nothing to report, it is a welcome instead (always the template): connect an AI provider (Settings, section AI) while no default model was ever chosen, else, while no channel is connected, that the AI is ready and Auditus can help connect the channels. It asks "Shall I take you there?" or "Shall we start?"; "Yes, show me" opens the AI section or the channel setup guide, "Later" removes only the question. A welcome naming the AI disappears as soon as a key is saved and a default model exists, so it never shows an out-of-date step.

Reminder: while channels chosen in the channel setup guide are neither connected nor skipped and the guide is postponed or running, every full greeting adds a line naming them, with "Continue", "Later" (only this greeting) and "Discard" (drops the unfinished guide); it is never sent to the model or read aloud.

The facts are only numbers: the notes new since the owner's last visit, counted exactly like the briefing "Since your last visit" (from the last look at the briefing, 24 hours back without one, at most seven days back), so both always name the same number; the open notes; the deadlines today, tomorrow and overdue; the urgent notes (all open notes of importance 4 or higher); open fetch failures; whether an account needs a new sign-in. Notes excluded from AI and of notify-only accounts are not counted.

The text: with the setting "Model" (the default) the default model words it; with "Template only" the fixed template in the four interface languages is shown; with "Off" there is none. The template is also shown without a usable model, when the budget would not hold the call, when the call takes over 6 seconds or fails, when the model breaks the rules, and after the third model call of a day. A model text needs at most 400 characters and two lines, a sentence end (. ! ? or …), no number that was not sent, no pseudonym token, link, address or markup; an answer cut at the output limit is never shown.

Day and time of day ("Good morning" until 12, "Good afternoon" until 18, then "Good evening") follow the installation's time zone (Auditus:TimeZoneId; a server gets it at installation, Europe/Zurich by default; without it UTC).

What goes to the model: the interface language, the time of day, the numbers that are not zero and two yes/no hints (an account fails to fetch, needs a new sign-in). Never a name (not even the owner's), an account, a sender, a subject or a note text. It is told never to name a period for the new notes (no "overnight"). Thinking is switched off (Qwen Cloud: its own switch).

Budget: about 400 tokens, normally once a day, from the same daily budget; a call that was made is paid for. It takes no turn, so a question asked at once is not refused.

Reading aloud: the play icon reads it when spoken replies are on and the local voice is ready; by itself only when the browser already allowed sound.

Setting: "Start greeting" in the settings, section AI: Off, Template only or Model. The assistant cannot change it.
