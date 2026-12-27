# TOSAKANA Voice Plan: AI Lingala voices (24 Dec 2026)

**Goal.** The default voices in the game will be many AI Lingala voices: men and women of different ages, characters and emotions, speaking Lingala mixed with French the way Kinois do. They are generated once and played offline, so there are no fees during gameplay. Joel's own recordings stay backed up and become optional, not the default.

**Rule.** No voice ships until:
1. Joel and Kinois approve how it sounds, **and**
2. the model, its base model and its training data are all licensed for commercial game distribution, in writing.

"Free to download" is not enough.

> **25 Dec 2026:** the six options you sent (F5 and VITS Open Bible, Simba, ElevenLabs, Giggy, Notevibes) are checked in **`Docs/AI_VOICE_LICENSING.md`**. 100 evaluation voices are in `~/Downloads/Tosakana_Files/AI_voices_100/` (non-commercial and candidate samples in separate folders).

## 1. What we found (checked on the model and dataset pages)

| Option | Quality for Lingala | Several voices? | Commercial use? | Use now |
|---|---|---|---|---|
| **OmniVoice-Lingala** (`andrjboo/omnivoice-lingala`, 2.3 GB) | best open option found. Its card reports a lower error rate than ElevenLabs v4 on 500 unseen Lingala sentences, and it handles Lingala–French switching | yes: designed voices (gender, age, pitch, whisper) or cloned from a sample | **No: CC-BY-NC 4.0** | **listening test only** (the 20 samples) |
| Simba-TTS-lin (UBC-NLP) | works; one flat voice | no (1 speaker) | **No in practice**: a fine-tune of Meta MMS (CC-BY-NC), even though its card says CC-BY | pipeline tests only |
| Meta MMS-TTS Lingala | basic | no | No (CC-BY-NC) | none |
| DigitalUmuganda lingala_vits_tts | ? | ? | No license stated, so not usable | none |
| ElevenLabs v4 (`ln`) | commercial service, measured by the OmniVoice-Lingala team | yes | yes, on paid plans (check the plan terms) | **costs money: only with your OK** |
| Azure / Google | Lingala speech-to-text exists; no Lingala voice confirmed | – | – | none |

**Data that IS commercially usable:**
- **VOA Lingala Speech**: 950 hours, many speakers, Lingala + French. License **CC-BY-4.0**; the source broadcasts are US public domain.
- **BibleTTS Lingala** (OpenSLR 129): 86 hours, one speaker. License **CC-BY-SA 4.0**. The "share-alike" part could apply to a model trained on it, so we prefer VOA.

The OmniVoice **code** is Apache-2.0 (free for commercial use). Its **base weights** have no license on their page, and the Lingala fine-tune calls them non-commercial. Until k2-fsa answers, we treat them as non-commercial.

## 2. The clean commercial path (recommended)

1. **Now (free):** the 20-voice listening test with OmniVoice-Lingala, to learn whether AI Lingala sounds Kinois enough at all, and which voice types work. Prototype only.
2. **Ask, in writing (free):**
   - **k2-fsa (OmniVoice):** what license covers the base weights?
   - **andrjboo:** can we get a commercial license for the Lingala fine-tune?

   If both say yes, this model becomes usable as it is.
3. **If not: train our own model (code Apache-2.0 or MIT) only on commercially licensed data** (VOA Lingala, CC-BY, with credit in the game's credits).
   - New voices come from **mixed speaker embeddings**, so no single real journalist's voice is reproduced.
   - Training needs a GPU for about 1–3 days. On the Mac it's possible but slow (nights). A rented GPU costs about $30–150: **your decision**.
4. **Emotion and story:** VOA is calm news speech, so AI anger, fear and joy will be weaker than an actor's.
   - Main story scenes: **Kinois voice actors with contracts** (paid, your decision).
   - Their recordings, with written consent, can also teach our model new emotional voices.
5. **Paid shortcut (your decision):** ElevenLabs supports Lingala. We would generate all lines once and cache them; the cost is per character, one time only.

## 3. The voice engine in the game (built step by step, free)

| Part | State |
|---|---|
| Dialogue table: Lingala, French, English for every line | 61 lines, all 3 languages done (`tools/voice/dialogue_table.tsv`) |
| Subtitle language setting (all 3, LN+FR, LN+EN, one language) | in V19b, being tested |
| Offline cache: lines generated once, shipped as audio files, no internet or fees during play | ready to use (`Resources/Voices/...`, loaded by `Voice.cs`) |
| Cast: each character keeps one voice (a designed voice saved as its reference) | samples running now |
| 3D sound (voices come from the speaker's position) | `Voice.cs` plays on the speaker; check distance settings in V20 |
| Lip sync | V20: mouth driven by the audio's loudness first (free, works for any language), visemes later |
| NPC-to-NPC conversations (wewa ↔ passenger, drivers in jams, vendors, police) | V20: conversation scripts in the table, triggered by place and situation |
| **Voice cast in the game (V20)** | `VoiceCast.cs` + `Resources/Voices/AI/cast.json`. Each character keeps one AI voice (matched by role and gender). Order: that character's approved AI voice → Joel's recording (backup) → silence. A voice plays only if `approved` **and** `license_ok`: all 20 are false today, so the game sounds the same as before |
| Voicing every line in an approved voice | `tools/voice/generate_cast_lines.py`: the approved sample is the reference, so every line keeps the same person |
| Your voice: backup, then optional | backed up in `~/Tosakana_Data/backups/joel_voice_2026-12-24` (74 files) and in git |

**Toward 3,500 lines:**
- batches by context: greetings, wewa fares, taxis, buses, vendors, police, jam arguments, NPC chats, radio, news, football, ads, story;
- every batch reviewed by Kinois **before** it is generated;
- each approved line is generated once in about 20 voices and cached offline.
