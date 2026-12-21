# The assistant bar

The input bar at the bottom of every Auditus page is the bar the owner talks to the assistant with. It is the shared input bar of the Klacks apps, which is called Ianus; its role in Auditus is called "Auditus". So its name for a screen reader and its tooltip read "Ianus, role Auditus". A turquoise stripe with an ear icon at its start shows that it listens. The assistant's own name does not appear in the bar.

Moving: the grip at the start of the bar ("Leiste verschieben") moves it. Drag it with the mouse, a finger or a pen, or focus it and press the arrow keys (10 pixels per press; with Ctrl, Alt or Meta the key is left to the browser and does not move the bar). Home on the grip or a double click puts the bar back at its standard place. The bar stays inside the content area, also on a small screen, and stays usable above an open explanation dialog. The place is remembered on this device, not on the server.

Folding: the arrow button next to the grip ("Leiste einklappen") folds the bar into a small round robot icon; a click on the icon opens the bar again with the cursor in the field. Folding is not possible during a recording or while an answer is coming; it ends a spoken reply and closes the conversation. The folded state is remembered on this device for every page. An answer that starts on its own, for example from the notification settings, opens the bar.

Conversation: the button at the end of the bar ("Gespräch einblenden" or "Gespräch ausblenden") shows or hides the conversation, the answers of the assistant, above the bar (near the top of the page below it). While it is shown, the button reports itself as expanded and points to the conversation, so a screen reader can jump there. Esc inside the bar cancels a recording; with no recording it closes the conversation and a greeting. Esc pressed elsewhere on the page does nothing to the bar.

Sending: Enter sends the question. Shift+Enter, and Enter with Ctrl, Alt or Meta, do not send. The field is one line, so Shift+Enter starts no new line either; that is a known difference to the intended behaviour, not a setting. While an answer is coming, the send icon is the stop icon; it ends the answer.

The microphone icon shows what it does: it spins while the microphone is being started or the recording is being recognised (a click does nothing then), and it shows the active tone with "Listening for an interruption" while the interruption mode listens during a spoken answer. While an answer is coming, the microphone icon is locked (the screen reader hears it as disabled) and a click does nothing, so the talk mode cannot be switched by accident; a recording that the interruption mode started during an answer can still be ended with a click. Holding the space bar types a space then.

Speaking: with the talk mode on, hold the space bar and speak, then let go; on a phone or tablet the microphone icon records itself (see "microphone_input"). The recognised text lands in the field and is only sent when the owner sends it.

The mark "Nicht korrigiert" ("Not corrected") beside the microphone icon says that the AI correction of the recognised text did not happen, for example because the model did not answer in time. The text is still the recognised text. The mark stays until the text is sent, so the owner can check it first (see "speech_name_list_and_correction").
