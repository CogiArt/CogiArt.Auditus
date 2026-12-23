# The assistant bar inside the Ianus desktop app

Inside Ianus, the desktop app, no Auditus page has an input bar of its own. Ianus shows the bar as a small window of its own, always on top. In a normal browser nothing changes: the bar stays at the bottom of the pages (see "assistant_bar").

Typing, sending, stopping, the microphone, "Insert original" and stopping a spoken reply work in that window as in the page bar. Sending a question shows the panel next to the bar: the conversation with its action cards (confirm, cancel, undo) and the icon that deletes the history. The panel has no input. Its close icon or Esc hides it; the conversation button of the bar shows it again. A typed "yes" in the bar confirms the open card as usual.

Signing in: without a session the bar shows "Sign in to Auditus to ask"; the button opens the sign-in page in the Ianus text window. Signing out in one window signs out the bar and the panel and empties the conversation shown there.

Other apps: the bar recognises while the owner types or dictates which app the text is meant for (Auditus, Dictor or Ratio, as far as Ianus reports them). Only the role symbol and its colour change then; Enter sends the text to that app and brings its bar to the front. Pasted text and text from files do not count. A click on the role symbol moves the text to the next app at once, or only switches the app while the field is empty; that choice holds until the text is sent or the field is emptied. While an answer runs or a card waits, typing changes nothing. The text stays in the field until the other app has taken it; if it refuses, the bar says why. If Ianus does not allow Auditus to hand text over (the apps that may exchange text are ticked in Ianus), no text leaves the bar and a click only switches.

Text from another app: Auditus takes it in the bar. It refuses while signed out, while an answer runs, while a card waits for a decision, while dictation runs, while the field holds text and, for a text it would send at once, while no usable AI model is set up. It sends it at once only when it was typed or dictated on this computer; otherwise it is only put into the field, pasted or foreign text stays marked as foreign, and the owner checks it and presses Enter. Text taken over never confirms an action card, not even a "yes"; the card is confirmed with its button, or with a "yes" typed after the field was emptied. None of this exists in a browser.

Switching Ianus to another role only hides the window: a running recording stops, the typed text stays. A spoken reply stops too.

Folding the bar (the fold icon or Esc) only hides the windows in a current Ianus: text, a running answer and an open card stay until the bar is opened again. To start a new conversation, delete the history in the panel. An older Ianus loads bar and panel again on folding; there the bar stays open while dictation or an answer runs, a card waits for a decision or unsent text is in the field, says which, and Esc only hides the panel. A lost connection can still empty the bar there.

Theme, language and speech settings changed in the text window reach the bar and the panel at once; talk mode and interruption are switched on there once the bar is visible and the microphone is allowed. The help icon of the notification card asks through the bar and is missing while the bar is not shown.

When the assistant wants to open the dialog of a channel or the setup guide, the settings open in the text window; the right dialog does not open by itself there yet. The setup guide itself appears on the pages in the text window.

Not available inside Ianus for now (all of it works in a normal browser): the start greeting, the explain icons on the pages, and the speaker icon that reads a single answer aloud. Spoken replies to a question work.
