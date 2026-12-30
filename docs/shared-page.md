# Auditus inside a page of several apps

Auditus runs alone as before. In addition, one page can show it together with other CogiArt apps.

## Setting

| Key | Meaning |
|---|---|
| `Auditus:Hosting:FrameOrigins` (list) | exact origins of that page; default none |

`GET /api/common/frame` describes Auditus to the page. Every writing route states who may call it (`KcWrite`): ordinary work,
Auditus' own page only, or another program. A test fails for a route that does not state it.

## Web app

The entry file is `src/main.ts`; it starts alone or mounted (`kcStartApp`). Mounted, the app follows theme and language of the
page and draws no header, navigation, footer or messages of its own.

- **Settings and profile** show the same cards. Of AI and speech only what the page does not have is shown: daily limit and
  start greeting, microphone test and voice; providers, models and the speech engine are left to the page. A control that only
  Auditus' own page may use opens that page in a window of its own; the card reads again afterwards. The microphone test and
  playing a voice sample stay usable where they are.
- **Input bar.** When the page draws one bar for all apps, the assistant hands its bar over; conversation and greeting stay in
  Auditus.
- **Changed where the page stands.** The automatic reading and its interval, the briefing, the language of the notification
  messages and the switch for reading answers aloud. Saving the automatic reading or the briefing, or changing the
  language of the interface, writes one entry per changed value into the action log (`GET /api/assistant/actions`), from either page. Saving the language through the notification card of Auditus' own
  page (`PUT /api/owner-notifications/settings`) writes no entry. The settings list this log in the section of the pass, read only, on either page. Accounts, the choice
  of the voice, the daily token limit and everything that gives access stay on Auditus' own page. A page that does not pass one of these
  routes on answers 404: the cards of the automatic reading and the briefing then say so, while the language of the messages is not
  stored and nothing is shown.
- **Cards of the assistant.** A change of the daily token limit, the note language or the reply voice is confirmed and undone on
  Auditus' own page; work on mails and notes, the automatic reading, its interval and reading answers aloud are answered where the
  card stands. `GET /api/assistant/actions/waiting` says that a card waits.
- **Chat window.** `/panel` shows the conversation of the main window. Where that window can list the conversations of every app, the head has a command
  for that list; nothing is listed until it is used. A page that draws card and head itself gets the delete command from the app and passes on
  what is done there; the app asks and closes as on its own page.
- **Bell.** The count and the panel are Auditus' own; a page with one bell for all apps reads the apps itself.
