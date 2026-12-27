# Native-speaker rating protocol (AI Lingala voices)

The goal is **authenticity**: the voices must sound like people born and raised in Kinshasa.
Having many voices is not the goal.
No voice reaches the game until native Kinois rate it **4.5 / 5 or higher on average**, and its licence is cleared ([AI_VOICE_LICENSING.md](../AI_VOICE_LICENSING.md)).

## 1. What is tested

- **The same sentences for every character.** This lets the raters compare voices, not scripts.
- The first round has 4 sentences: a greeting, an argument, a joke with laughter, and impatience in traffic. Each mixes Lingala and French the way people do in the street.
- The sentences were written by Claude and **must be corrected by a Kinois before the next round**.
- Folder: `~/Downloads/Tosakana_Files/AI_voices_authenticity_20/`:
  - `1_NON_COMMERCIAL_OmniVoice_20_characters`: 20 characters × 4 sentences. Each character keeps its own voice.
  - `2_CANDIDATE_CC-BY-SA_F5_8_voices`: the same 4 sentences in the 8 F5 voices.
  - `samples.tsv`: the list of clips.
- **Characters are not made by changing pitch or speed.** Each one is a separate designed or recorded voice. Pitch and speed are never edited afterwards.

## 2. Who rates

- **At least 5 raters per round, and 10 or more before approving a voice for production.**
- Raters must be born in Kinshasa, or have lived there 10+ years and speak Lingala daily.
- Mix them:
  - at least 2 women and 2 men;
  - ages 18–30, 30–50 and 50+;
  - at least 3 different communes (for example one from Gombe/Lingwala, one from Kalamu/Matonge, one from Masina/N'djili or Kimbanseke).
- Raters do not know which model made which clip (**blind**). Clips get new random numbers for each rater; the key stays with us.
- Each rater listens with headphones, in a quiet place, and can replay clips as often as they like.

## 3. The rating form (per clip)

| Score (1–5) | Question |
|---|---|
| **Accent** | Does this sound like a Kinois, not a foreigner reading Lingala? |
| **Pronunciation** | Are the Lingala words, names and French words said the way Kinois say them? |
| **Rhythm** | Is the speed, the flow and the stress natural for this situation? |
| **Emotion** | Do you hear the emotion we asked for (joy, anger, a joke, impatience)? |
| **Naturalness** | Could this be a real person recorded in the street? |

Scale: 1 = not at all, 2 = poor, 3 = acceptable, 4 = good, 5 = I would believe it is a real Kinois.

Also per clip:
- Which word sounds wrong? (free text)
- How would a Kinois really say this sentence? (free text, or a voice note)
- Would you guess the age and the gender? (to check the character comes through)

## 4. How a voice is approved

- **Clip score** = the average of the 5 scores.
- **Voice score** = the average of all its clips, from all raters.
- A voice is **approved for production** only if all of these hold:
  1. its voice score is **≥ 4.5**;
  2. none of its 5 categories is below 4.2 on average;
  3. at least 10 raters scored it;
  4. no rater flagged it as offensive or as a mockery of a group;
  5. its model and voice source are commercially cleared, with written consent from the speaker if a real voice was used.
- Voices from 3.5 to 4.5 get another round after fixing the words people flagged.
- Voices under 3.5 are dropped.
- Results go in `tools/voice/ratings/round_<n>.tsv`. A script turns the forms into scores. Joel signs off on the final list.

## 5. Order of the work

1. **Round 1 (now): 20 characters**, the same 4 sentences. This round finds out which models and voices can sound Kinois at all.
2. Correct the sentences and fill in the pronunciation dictionary (`tools/voice/kinshasa_lexicon.tsv`, 136 entries; the column "checked by Kinois" must be filled in).
3. **Round 2: the best models with recordings of consenting native speakers.** 10–20 speakers sign the agreement ([ACCORD_ENREGISTREMENT_VOIX_FR.md](ACCORD_ENREGISTREMENT_VOIX_FR.md)). Each records 30–60 minutes:
   - natural speech;
   - greetings, jokes and laughter;
   - arguments, played;
   - free conversation in pairs.
   Spontaneous conversation matters more than read sentences.
4. Only after **4.5 or higher on round 2 and a cleared licence**: expand to 100 voices.
5. Only after the 100 voices pass a spot check (10 % re-rated): generate up to 10,000 game lines. 5 % of the lines are re-rated as they are made.

## 6. What the dictionary is for

`tools/voice/kinshasa_lexicon.tsv` lists, for each entry:
- the written form;
- how to say it, respelled in Lingala letters for models that lack c, q and accents;
- the meaning and a note.

It covers:
- all 24 communes;
- big streets and places (Boulevard du 30 Juin, Victoire, UPN, Zando, Échangeur…);
- greetings and street expressions;
- transport words (wewa, chargeur, esprit de mort…);
- money, food and slang.

Entries marked "verify" are uncertain. **Nothing in it is final until a Kinois has checked it.**

## 7. Not allowed

- Changing pitch or speed to fake a new character.
- Using Joel's voice as the default.
- Shipping any clip from a non-commercial model, even if it scores 5/5. Those clips are only used to learn what "authentic" sounds like.
- Paying a rater, a speaker or a service without Joel's approval.
