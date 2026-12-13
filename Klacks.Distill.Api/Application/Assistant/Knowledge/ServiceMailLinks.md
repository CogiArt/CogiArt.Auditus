# Service mails and their links

Distill recognises notification mails of GitHub, Facebook, Instagram, LinkedIn, Reddit, Discord, TikTok, Snapchat, Quora, Pinterest, Tumblr and Teams by the sender's domain. A fixed rule, never the AI, then decides from the own mail provider's check whether the mail really comes from that service. There are three cases, and the open links of the note follow them:

- Verified (the provider proved the service's domain): the main link "{Dienst} öffnen (die Seite des Dienstes, nicht die Mail)" opens the service's fixed entry page, for example the GitHub notifications; the small envelope icon next to it opens the mail. Only this link carries the channel vault (see "channel_vault"), so the browser extension may fill the login.
- Sender not confirmed (the sender's domain names the service, but no check proved or refuted it): the main link opens the mail as for any mail. A small second link "{Dienst} öffnen (Startseite; Absender nicht bestätigt)" opens the service's fixed entry page. It never fills a login and is no label: the "Von Instagram" on the card is only the name the mail itself gives.
- Recognised forgery (the check failed under the service's own policy): no open link at all, only the warning note.

As long as Distill checks no mail provider (today none is set up), every service mail is "sender not confirmed", a forged one too. That is why the second link only ever goes to the service's own page.

Where the addresses come from: every service address is fixed in Distill's code and checked again in the browser. Distill never takes a link from the text of a mail. Opening a service page does not count as opening the message, so it does not trigger the later check of the message.

Web addresses in a mail body: before the text goes to the AI or into a preview, every address that starts with http, https or www. loses its query string and fragment, the usual place of tracking and one-click sign-in parameters. This is best effort, not a guarantee: a token inside the address path, a user name and password before the host, an address broken over two lines or another kind of address stays as it is.
