# Recording Kinois voices (with consent)

TOSAKANA's voices will come from real Kinshasa speakers who agree in writing. This page is the whole process.

## Who

About 6 adult speakers cover the game's characters. Each one records all 123 lines once, in about 20–30 minutes.

| Voice id (example) | Who | Used for |
|---|---|---|
| `10_young_man` | man, 18–30 | wewa riders, taxi drivers, street guys |
| `11_man` | man, 30–55 | drivers, shop owners, passers-by |
| `12_old_man` | man, 55+ | elders, Blessings lines |
| `13_young_woman` | woman, 18–30 | passers-by, customers |
| `14_mama` | woman, 30–60 | market sellers (mamans), passers-by |
| `15_police` | man or woman with a firm voice | police and roulage lines |

Adults only (18+). No children's voices.

## Steps

1. **Agreement first.** The speaker reads and signs `ACCORD_ENREGISTREMENT_VOIX_FR.md`, which covers game use, sales, trailers and an AI voice made from the recordings. Keep the signed copy (photo or scan) in `~/Tosakana_Data/consent/`, outside the repository. It holds personal data, so it is never uploaded. Payment, if any, is agreed with Joel before the session.
2. **The script.** The speaker gets `RECORDING_SCRIPT.md` (printed or on a phone). It has 7 parts of up to 20 lines, with a 2-second pause after each line.
3. **Recording.** One file per part, from any phone recorder app, in a quiet room. If a line was said twice, write down its part and number (for example A5).
4. **Import.** Put the 7 files in one folder and run:

   ```
   python3 tools/voice/import_recordings.py <folder> --id 14_mama --gender female --age middle-aged --role vendor --retakes "A:5;C:12"
   ```

   The tool cuts each file at the pauses and evens out the loudness. It saves the lines as `Assets/Resources/Voices/AI/14_mama/<line>.wav`. A part whose number of pieces doesn't match the script is refused, not guessed.
5. **Switching it on.** In `Assets/Resources/Voices/AI/cast.json`, set `"license_ok": true` and `"consent"` (the name of the signed file, not the person's name) only once the agreement is signed. Set `"approved": true` after Joel and a Kinois have listened to it. Until both are true, the game doesn't use that voice.
6. **Withdrawal.** If a speaker withdraws (section 8 of the agreement), delete their folder, remove their entry from `cast.json`, and rebuild.

## Before the recordings

The 38 street-conversation lines are drafts. Get them checked first (`~/Downloads/Tosakana_Files/street_conversations_check.md`) so speakers record the corrected words. Re-run `python3 tools/voice/recording_kit.py` after any change to the line lists.
