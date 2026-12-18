# Authentication Scene checklist

## Scene and first launch

- [x] Prototype the first screen with **Play on this device** and **Enable cloud saves**.
- [x] Prototype the cloud consent screen with a checkbox that enables **Continue**.
- [ ] Link the published privacy notice from Authentication and Account. Review the draft wording against the data the final game actually stores.
- [x] Remember the local play choice on this device and send returning local players straight to Main Menu. Keep **Enable cloud saves** available from Account.
- [ ] Check portrait layout, safe areas, text size, keyboard overlap, and touch input on Android and iOS.

## Local play

- [ ] Create or load the device save without starting Unity Authentication or sending gameplay data. Use the same gameplay and difficulty logic as cloud mode.
- [ ] Decide how operating-system backups should handle local saves before promising that data stays on one device or disappears on uninstall.

## Cloud setup and returning players

- [x] Add a profile preview with a display name, optional age, and a gender dropdown that defaults to **Prefer not to say**. The preview does not submit or persist the entries.
- [ ] Confirm the player wants cloud sync before opening sign-in. Store the notice version with the account after a successful sign-in.
- [ ] Wire Google Play Games for Android and configure Google and Sign in with Apple for the platforms that offer them. Make sure linked providers resolve to the same game account.
- [ ] Load the account profile after sign-in. Ask a new player for a display name if the game needs one. Define the purpose and minimum information needed before adding age or gender fields.
- [ ] Keep account preferences and profile fields distinct from gameplay progress and difficulty settings in Cloud Save.
- [ ] Restore the session and skip completed setup on later launches. Give players a way back to local play when they cancel sign-in or lose the connection.
- [x] Reopen this same setup from **Account → Enable cloud saves**, with a way back to Main Menu before sign-in.
- [ ] If local and cloud saves both contain progress, let the player choose which save to keep before overwriting either one.

## Menu handoff and verification

- [x] Disable the legacy automatic sign-in and cloud write in Main Menu.
- [x] Add Authentication Scene as the startup scene and connect local play to Main Menu.
- [ ] Test first launch, returning local and cloud players, sign-in cancellation, interrupted sync, device change, and enabling sync with progress in both places.
- [ ] Verify the Account screen can reopen setup and gives players separate actions to send feedback, delete game data, or delete the account.
