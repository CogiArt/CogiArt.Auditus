# Sign-in locks and «Alle Sperren aufheben»

A lock is Auditus' brake against somebody guessing passwords or codes. The locks exist only to protect the owner; they delete nothing.

When a lock starts (the counters survive a restart):
- 5 wrong passwords within 15 minutes from one address: the password sign-in from that address is refused for 15 minutes, even with the right password.
- 10 wrong passwords within 24 hours from anywhere: the password sign-in is locked for everybody for 15 minutes. In the internet mode every further wrong password locks it again at once, twice as long each time, at most 24 hours, until a successful sign-in with the password or the reset on the server.
- The recovery-code way has the same brake per address and its own lock for everybody (10 wrong codes behind the right password within 24 hours, then 1 hour).
- The passkey sign-in has its own brake per address (5 refused answers, then 15 minutes). Confirming the sign-in and changing the password in "Profile" have a brake per signed-in device.
- Separate from the locks: in the internet mode, more than 30 requests per minute from one address to the routes that check a password or a code are refused (a flood brake); lifting does not touch it.

A lock of the password way never blocks a passkey: whoever guesses passwords cannot lock the owner out, the owner signs in with the passkey. Every lock ends by itself when its time is over.

How the owner learns about it: a lock of the password way or of the recovery-code way for everybody is a Telegram security alert (security_alerts), if the notification bot is paired. A lock of one address, of one device's confirmation or password change is not sent; it stands in "Profile", "Security: sign-ins". A lock of the recovery-code way means somebody knows the password: change it at once.

The button «Alle Sperren aufheben» ("Profile", card "Passkeys", internet mode only, because the local mode has no passkeys): it deletes every counter of the brake at once, of every way and every address, the doubling level included, so the next lock starts again at 15 minutes. Auditus first asks for a passkey if none confirmed this session within the last 15 minutes; the app code, the password or a recovery code are not accepted. Without a passkey the dialog says so and nothing is lifted: then wait until the lock ends, or reset the sign-in on the server (that lifts every lock too). A session opened with a recovery code, or with a passkey still in its 48-hour wait, cannot lift them (recovery_way). Lifting is written in the sign-in log and sent as a security alert.

When to press it: only when the owner must sign in with the password right now (for example on a device without a passkey) and cannot wait for the lock to end. It does not stop the guesser: if somebody keeps guessing, the lock comes back. If the owner did not cause the lock, it is better to leave it, sign out everywhere and change the password.

Once the sign-in was handed over to the shared sign-in (sign_in_through_another_app), there is no password or recovery-code lock any more, only the passkey brake per address.

Nothing is lost by lifting: notes, sources, settings, passkeys and signed-in devices stay as they are.
