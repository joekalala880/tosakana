# AI Lingala voices: licenses, evidence and limits (25 Dec 2026)

**The question:** which AI voices can we legally use for 100 voices and 10,000 lines of Kinshasa Lingala, mixed with French, in a paid game on Steam, Google Play, the App Store and future consoles?

**The short answer:** none of the six options is ready to ship today without either paying or getting written answers first.
- The two free Open Bible models (F5 and VITS) are the closest free candidates. They are licensed CC-BY-SA-4.0, but they come with conditions and open questions (section 3).
- The three websites (ElevenLabs, Giggy, Notevibes) allow commercial use only on a **paid** plan. Spending money needs your OK.
- Simba-TTS-lin is non-commercial in practice.
- Nothing has been put into the game. The default game voices are unchanged.

This is research, not legal advice. Before release, a lawyer should read sections 3 and 4.

---

## 0. Update, 27 Dec 2026: a usable commercial option appeared

**Recommended to test first: Google Gemini 3.8 Flash TTS.** Read on Google's own pages on 27 Dec 2026 (aistudio.google.com/docs: speech-generation, voice-design, pricing, terms):

| | Gemini 3.8 Flash TTS | ElevenLabs (Eleven v3) |
|---|---|---|
| Lingala | in the supported-languages table | in the v3 list (`ln`); **not** in the newer v4 list |
| Status | generally available (not a preview) | "previous generation", still offered |
| Distinct voices | 30 ready voices, a bigger library, and **new voices designed from a text description** (up to 200 kept per project) | designed voices and a voice library (a library voice can be withdrawn by its owner) |
| Emotion | a style per line ("angry, out of breath") and tags such as `<laugh>`, `<sigh>` | audio tags |
| Who owns the audio | "Google won't claim ownership over that content" | "you retain all rights in and to your Output"; paid plans only, and it stays usable after cancelling |
| Price | free tier; paid about $0.0135 per minute until 31 Dec 2026, about $0.027 from 1 Jan 2027 | Starter $6 a month (30,000 credits), Creator $22 (121,000) |
| 3,500 lines (233 min) | **about $3 to $6, once** | about one to two months of Creator (estimate: credits per character not confirmed) |

**Still open:**
- **The accent.** "Supports Lingala" does not mean "sounds Kinois". Only Joel and other Kinois can judge that, on the sample conversations.
- **Free tier.** Google may use what is sent to improve its products, and its terms neither forbid nor clearly grant commercial use of free output. So: samples on the free tier, **game lines on the paid tier** (a few dollars, only with Joel's OK).
- **Terms read again on 27 Dec 2026 (still not legal advice).** The ownership text is the same for the free and the paid tier. No sentence clearly grants shipping the audio in a game that is sold (see the correction of 1 Jan 2027 below). On the free tier people at Google may review what is sent. The free daily limit for this model is shown only inside AI Studio, and no page gives Lingala's language code.
- **Age rule.** Google's terms forbid using the API in apps for under-18s. The game never calls the API (only finished audio files ship), but this should be in the legal check before release.
- **No competing models.** The audio may not be used to train another voice model.
- The price rows came from a page summary; check the live page before paying.

**Also confirmed:** the OmniVoice base weights are now stated as CC-BY-NC, so neither OmniVoice nor OmniVoice-Lingala can be used in the game. `aguashah/lingala-tts` is CC-BY-SA with one Bible-reading voice: not a fit.

**Before release, all of these must be true** (28 Dec 2026). Until then `license_ok` stays `false` in `cast.json`, and the game does not play the voice:

- [ ] Every shipped line was made on the **paid** tier, with the date and the model written down
- [ ] Google's terms saved as they read on that day (they can change)
- [ ] Google's Generative AI Prohibited Use Policy read, and nothing in it touches the game's use
- [ ] The free samples used for judging are **not** in the build
- [ ] The age rule and "no sentence clearly grants commercial use" looked at by a lawyer, or answered in writing by Google
- [ ] The credits say that voices are AI-generated; the store pages say so where the store asks for it (check each store's own rule)
- [ ] No designed voice copies a real person (all 16 are made from text descriptions only)

### Read again on 1 Jan 2027 (Google's live pages; still not legal advice)

**One correction.** On 27 Dec we wrote that nothing found forbids shipping the audio. That is too strong:
- The general **Google APIs Terms, section 5e**, which also apply to the Gemini API, forbid keeping permanent copies of, selling or distributing "content returned from the APIs" unless the content owner or the law permits it.
- The Gemini terms say Google won't claim ownership of generated content. That suggests the developer may allow it, but no sentence says so. **Google or a lawyer must answer this.**

**A clearer route to check: the same company's Google Cloud terms** (Service Specific Terms, last modified 20 Dec 2026, section 20):
- Generated output counts as the customer's own data, and Google asserts no ownership of new intellectual property in it.
- For paid services on Google's indemnified list, Google also covers some claims that the output copies someone else's work.
- Model, Lingala, designed voices and price: see "Google Cloud, checked later" below.

**Where each point of the checklist stands:**

| Point | State on 1 Jan 2027 |
|---|---|
| Lines made on the paid tier | open. All files so far are free-tier files, for judging only. |
| Terms saved | saved on 1 Jan 2027 on the Mac (not in this repo). Save again on the day the paid lines are made. |
| Prohibited Use Policy | read, with the version that starts **5 Jan 2027**. New there: no "misrepresenting the provenance of generated content", so always say the voices are AI. The policy also covers insults and violence; it allows exceptions for artistic work. The game's threats and insults ("Ozali liboma?") are story lines, but the lawyer should see them. |
| Free samples not in the build | `pack` refuses files made on the free tier |
| Age rule | open. Both sets of terms forbid using the service as part of an app likely to be used by people under 18. The game ships only finished audio and never calls Google, but ask. |
| AI credit and store pages | Steam asks for pre-made AI content, sound included, in its content survey. The other stores are not checked. The credit line is not in the game yet. |
| No real person copied | all 16 voices are made from text descriptions |

**Price since 1 Jan 2027** (live page): $18 per million audio tokens, $0.027 a minute. Making the 457 lines again, with the pauses between lines and a few repeats, is about 30 to 40 minutes of audio: **about $1 to $2, once**. Google AI Studio's billing page says the smallest prepayment is usually $5.

**Google Cloud, checked later on 1 Jan 2027** (live pages, copies saved on the Mac; not legal advice). This now looks like the best route:
- The same model is there, and its table lists Lingala. Our kind of voice, made from a description ("voice design"), is there as a **Preview**.
- Google's voice design page says customers may use this Preview "for production or commercial purposes" and may pass the output to third parties. This is the clearest written permission found so far.
- Previews come "as is" and **without** Google's protection against claims (Service Specific Terms, section 5). The under-18 rule is there too.
- The price is the same as above. It needs a Cloud billing account: only with the user's OK. Our tool and our 16 voice descriptions are not tested there.

**Where to send the question**
- **Google AI developer forum: no use.** In four threads about selling this audio (one about finished files in an app, one about section 5e), Google staff answered that they "can't provide specific legal guidance on this forum".
- **Google Cloud sales form: the best place found**, <https://cloud.google.com/contact/form?direct=true>. It takes 1,000 characters and asks for a company name and a business email. Step 2 was not opened. It is a sales team, so an answer on rights is not certain; keep any written answer. The same page has a chat, Monday 9 AM to Friday 7 PM, New York time.

**Message (fits the form; only the user sends it):**

> We are making a video game to sell in stores. We want to use gemini-3.8-flash-tts on the Gemini platform (Google Cloud, paid) with voices made by Voice design, to create about 460 short voice lines in Lingala and French, once, offline. The game ships only the finished audio files and never calls Google.
>
> Please answer in writing, or send this to the right team:
> 1. Your Voice design page says customers may use this Preview for commercial purposes and disclose the output to third parties. Does that cover keeping the audio files permanently and selling them inside our game?
> 2. Does the rule about users under 18 apply to a game that contains only finished audio files?
> 3. Do you require a credit or label for the audio?
> 4. If we make the same lines with a paid Gemini API key from AI Studio instead, does section 5e of the Google APIs Terms stop us from selling them in the game?

Tool: `tools/voice/gemini_voices.py` (one designed voice per character, sample conversations, cost). The key stays in the Mac's Keychain.

---

## 1. The six options at a glance

| | F5-TTS-OpenBible-Lingala | VITS-OpenBible-Lingala | Simba-TTS-lin | ElevenLabs | Giggy | Notevibes |
|---|---|---|---|---|---|---|
| **License stated** | CC-BY-SA-4.0 | CC-BY-SA-4.0 | CC-BY-4.0 on the card | Terms of service | Terms of service | Terms of service |
| **Real status** | candidate, 2 open questions | candidate | **not commercial** (fine-tune of Meta MMS, CC-BY-NC) | commercial on paid plans | commercial on paid plans / bought credits | commercial on paid plans |
| **Training data** | Open Bible Lingala (Biblica open.bible, CC-BY-SA-4.0) | same | MMS (Bible recordings, non-commercial) | not published | not published | not published |
| **Paid game use of the audio** | probably yes, with share-alike duties (section 3) | same | no | yes, paid plan | yes, active plan | yes, paid plan |
| **Credit / share-alike** | credit + share-alike + no Biblica trademark | same | – | none found | none found | none found |
| **Runs offline on the Mac** | yes, tested (M5, MPS GPU and CPU) | yes, tested (CPU) | yes, tested | no (cloud); the audio files are kept | no (cloud) | no (cloud) |
| **Kinshasa Lingala + French** | Bible-reading Lingala; no letters c, q or accents, so French words must be respelled | same, fewer letters (no c, q, x, accents, capitals) | Bible-reading Lingala | has a Lingala voice; French mixing not tested | not tested | 30 Lingala voices advertised; not tested |
| **Distinct voices** | any voice, from a 5–10 s reference clip (zero-shot) | **one** (card says "multispeaker"; weights are not) | one | many | many | 30 |
| **Emotion** | copies the reference clip's tone; no emotion control | none | none | some (paid tiers) | unknown | unknown |
| **Same voice every time** | yes, with the same reference clip | yes | yes | yes | yes | yes |
| **Model size on disk** | 5.0 GB checkpoint (+ 52 MB vocoder) | 960 MB | 145 MB | – | – | – |
| **Speed measured here** | **2.96 s per second of speech on the M5 GPU (MPS)**: 64 clips, 352 s of speech in 17 min; 13.2 s/s on one CPU thread. 10,000 lines ≈ 33 h (a few nights) | **0.33 s per second of speech on 1 CPU thread** | not timed here | – | – | – |
| **Cost** | free | free | free | paid plan needed | paid plan or credits | paid plan |

Samples of the free models (the same 8 sentences each) are in `~/Downloads/Tosakana_Files/AI_voices_100/2_same_8_sentences_every_model/`.

---

## 2. Evidence for each option

### 2.1 F5-TTS-OpenBible-Lingala (priority 1)
Source: <https://huggingface.co/multilingual-tts/F5-TTS-OpenBible-Lingala>

**License**
- The card's license is `cc-by-sa-4.0`.
- The card says the model was "trained from scratch on the Open Bible corpus using the F5-TTS architecture".
- **Open question 1:** the card's metadata also says `base_model: SWivid/F5-TTS`. SWivid's own pretrained F5-TTS weights are **CC-BY-NC** (trained on the Emilia dataset). If this model were a fine-tune of those weights, it would be non-commercial.
- Evidence that it really is from scratch:
  - the training config (`F5-TTS_OpenBible_Lingala.yaml`) has no pretrained checkpoint;
  - it uses its own character vocabulary built from the Lingala transcripts, which does not match SWivid's;
  - the card describes 500,000 updates on 4 GPUs, which is a from-scratch budget.
  - So `base_model` most likely names the architecture. **We still need this in writing from the author** (free to ask; draft in section 6).

**The other parts**
- F5-TTS code: MIT.
- Vocos vocoder (`charactr/vocos-mel-24khz`): MIT.

**Training data**
- `davidguzmanr/open-bible-resources`, config `Lingala`. It comes from Biblica's open.bible recordings.
- The BibleTTS paper (Interspeech 2022) and OpenSLR 129 publish the same Biblica Lingala recordings under CC-BY-SA-4.0.
- eBible's page for this Lingala Bible gives the conditions:
  - credit Biblica;
  - derivative works must say what was changed;
  - the "Biblica" trademark may not appear on derivative works.
- **Open question 2:** the audio edition says "© 2021 Biblica, Inc." together with a recording partner. Biblica's own licensing page says some of its audio Bibles are CC-BY-SA and others are not (streaming only). OpenSLR and BibleTTS release this Lingala audio as CC-BY-SA, but we have not found the open.bible page for this exact recording. **Confirm before release.**

**What it can do (tested on this Mac, 25 Dec 2026)**
- Runs on Apple Silicon. F5-TTS 1.2.1 in `voicevenv`, PyTorch with MPS.
- Two small stand-in modules: F5-TTS imports its training logger (wandb) and a dataset library even just to speak. We never train or upload.
- **Voices:** the voice comes from a 5–10 s reference clip, so F5 can make any number of voices. Each clip must be a person who agreed (section 4).
  - The Open Bible Lingala data has exactly **2 narrators** (SPEAKER_00 and SPEAKER_01).
- **French:** the vocabulary has no lowercase `c`, no `q` and no accents (é, è, à, ç).
  - In the first test "marché" became "marhe" and "centre" became "entre".
  - We now respell French words the way Kinois say them ("marshe", "santre-vil", "atansio"). `compare_models.py` has the list; Kinois must check it.
  - This works for a fixed script, but it is a real limit for natural code-switching.
- **Style:** it learned from Bible reading, so expect calm, formal, read speech. Street shouting and laughing will be weak.
- **Emotion:** none to control. The output copies the tone of the reference clip, so an angry voice needs an angry reference recording.
- **Same voice every time:** yes, with the same reference clip.
- **Speed:** on the M5 GPU, 2.96 s to make each second of speech (64 clips: 352 s of speech in 1,042 s). On one low-priority CPU thread, 13.2 s. For comparison, OmniVoice takes 0.94 s per second on the GPU, and VITS 0.33 s on one CPU thread.
- **Memory:** loading the 5 GB checkpoint pushed the Mac to about 4 GB of swap. Fine for night runs; trimming it to the inference weights would help.
- **Storage:** 5.0 GB checkpoint. It holds training data too; the inference weights alone are about 1.3 GB at full precision. The game ships the audio files, not the model.

### 2.2 VITS-OpenBible-Lingala (priority 2)
Source: <https://huggingface.co/multilingual-tts/VITS-OpenBible-Lingala>
- **License:** CC-BY-SA-4.0. Same data, same open question 2.
- Coqui TTS code: MPL-2.0, which is fine for a game; we ship only audio.
- **One voice only:**
  - The card says "multispeaker" and ships a `speakers.pth` with 2 names.
  - But the weights contain **no speaker table**, and `config.json` says `use_speaker_embedding: false, num_speakers: 0`.
  - So it is one voice: in practice a blend of the two narrators.
- **Letters:** only `abcdefghijklmnoprstuvwyz` and punctuation. No c, q, x, capitals or accents, so French must be respelled.
- **Quality notes:**
  - 22 kHz audio.
  - Fast: 56 s of speech in 18 s on one CPU thread.
  - The shouting line ("Victoire! Victoire! … on y va!") came out only 3.1 s long, with 4 bursts of sound for 12 words. It probably dropped part of the line.
- **Fit:** useful for background lines at most. It cannot give 100 voices.

### 2.3 Simba-TTS-lin (UBC-NLP)
Source: <https://huggingface.co/UBC-NLP/Simba-TTS-lin>
- The card says CC-BY-4.0.
- But the model's `config.json` says `_name_or_path: ./tmp/mms_finetuned_lin/`, so it is a fine-tune of Meta **MMS-TTS**, which is **CC-BY-NC-4.0**. A fine-tune cannot remove the base model's non-commercial condition.
- One speaker, 16 kHz.
- **Verdict:** pipeline tests only (we used it for that in V19). Not for the game.

### 2.4 ElevenLabs
Source: <https://elevenlabs.io/text-to-speech/lingala>
- **Terms of service:**
  - free users may use the output only non-commercially;
  - paying subscribers may use the output commercially, and keep their rights in it;
  - ElevenLabs gets a broad license to what we upload (text and voice clips).
- It has a Lingala page.
- The OmniVoice-Lingala team measured ElevenLabs on Lingala: their card reports a lower error rate for their own model on 500 unseen sentences.
- **Not tested here:** French mixing, Kinshasa accent, emotion.
- **Cost:** a paid plan is needed. We would generate all 10,000 lines once and keep the files, with no fee during play. **Your decision.**

### 2.5 Giggy
Source: <https://giggy.ai/text-to-speech/lingala>
- Commercial use only with an active paid plan or bought credits.
- Their terms say a plan also covers clips made up to 30 days before, and each clip gets a license certificate.
- Free credits are non-commercial.
- **Not tested.** Costs money.

### 2.6 Notevibes
Source: <https://notevibes.com/lingala-text-to-speech/>
- Advertises 30 Lingala voices with 3 accents.
- Every paid plan includes commercial rights. The free plan is non-commercial.
- **Not tested.** Costs money.

### 2.7 Also checked
| Name | License | Use |
|---|---|---|
| `andrjboo/omnivoice-lingala` (our 100 test voices) | **CC-BY-NC-4.0** | evaluation only, kept in `NON_COMMERCIAL` folders |
| `k2-fsa/OmniVoice` (its base model) | no license on the weights | ask k2-fsa |
| `andrjboo/voa-lingala-speech`: 950 h, many speakers, Lingala + French, 24 kHz | **CC-BY-4.0**; VOA broadcasts are US public domain | **clean training data** (credit only, no share-alike) |
| `andrjboo/fsi-lingala`: 2,138 clips, 1963 course, with tones | **CC0** | clean training data / tone reference |
| `multilingual-tts/EveryVoice-OpenBible-Lingala` | CC-BY-SA-4.0 | same family as F5/VITS |
| `Herdysk/tts_lingala` | MIT, but 0 downloads and unknown data | not trusted |
| `exyms/lingala-tts-speecht5`, `DigitalUmuganda/lingala_vits_tts` | no license | not usable |
| Meta MMS-TTS `lin` | CC-BY-NC-4.0 | not usable |

---

## 3. What CC-BY-SA would mean for a paid game

If we used the F5 or VITS Open Bible models for real game lines:

1. **Credit.** The credits must name the model, its author, Open Bible / Biblica (as eBible's page asks, without using the Biblica trademark as our brand), and the license. That is easy.
2. **Share-alike might cover the generated audio.**
   - It is not settled whether speech made by a model is an "adaptation" of the model or of its training recordings.
   - The careful reading: release the **voice clips** made this way under CC-BY-SA too.
   - That would let anyone reuse those audio files. It does **not** make the game's code, art or story open: CC-BY-SA treats putting material in a collection differently from adapting it.
3. **DRM and app stores.**
   - CC-BY-SA 4.0, section 2(a)(5)(B), forbids applying "Effective Technological Measures" (DRM) to the licensed material if that stops people using their license rights.
   - Creative Commons' own drafting notes say App Store distribution of CC material could conflict with this. Steam DRM and console packaging raise the same question.
   - A common answer is to also publish those voice clips DRM-free (for example a free voice pack). **A lawyer must confirm** this for Steam, Google Play, the App Store and consoles.
4. **Voices of real people.** The license covers the recordings, not a right to copy a person's voice (section 4).

**Conclusion:** CC-BY-SA voices are possible for a paid game, but they bring duties and uncertainty, especially on consoles and the App Store. They are not the clean path.

---

## 4. Whose voice is it? (reference voices)

F5 (and any zero-shot model) copies the voice in the reference clip.
- **Open Bible narrators:** their recordings are CC-BY-SA, but they never agreed to voice a gang boss in a video game. Using their cloned voices in a release could hurt them and the publisher's reputation. **Evaluation only.**
- **FSI 1963 speakers:** the recordings are US public domain (CC0 dataset), and the people are not named. Lower risk. **Still evaluation only.**
- **VOA journalists:** the recordings are public domain, but they are living, known people. We **did not** clone them.
- **Production rule:** every game voice comes from a person who signed a voice release for this game (paid or volunteer), or is a designed voice from a model whose license allows it. Your own voice stays a backup, not the default.

---

## 5. The clean path to 100 voices and 10,000 lines

Ranked from cleanest to quickest:

1. **Record Kinois, then let a clean model voice the rest (recommended).**
   - Find about 100 Kinois of all ages: drivers, mamas at the market, pastors, students, elders.
   - Each records 1–2 minutes with a signed voice release: a few lines in several moods (calm, angry, laughing, shouting, whispering).
   - A zero-shot model then speaks all 10,000 lines in their voices, with their real accent and emotion.
   - The model must be commercially clean: F5-TTS code (MIT) **trained from scratch** on clean data (VOA CC-BY + FSI CC0 + our consented recordings), or the F5 Open Bible model if the author confirms "from scratch" and a lawyer accepts section 3.
   - **Costs:** paying the speakers, and probably a rented GPU to train (the Open Bible F5 took 500,000 updates on 4 GPUs; on the MacBook Air that would take weeks). **Your decision before anything is spent.**
2. **Kinois voice actors for the story.** Main characters and big scenes: real actors with contracts. Their recordings also become reference voices (with consent).
3. **A paid service** (ElevenLabs, Notevibes or Giggy).
   - Generate everything once on a paid plan and keep the files. No fees during play, and it works offline.
   - First test the free tier for quality only (free output is non-commercial, so it is not used).
   - Check French mixing and the Kinshasa accent with Kinois.
   - Read the exact plan terms and **your OK** before paying.
4. **CC-BY-SA Open Bible models as they are.** Only for minor background lines, and only after the two open questions are answered and a lawyer accepts the share-alike and DRM points.

Whichever path: **everything is generated once and shipped as audio files**, so the game works offline with no recurring fees.
- 10,000 lines of about 4 s each, as compressed mono audio (Ogg Vorbis, about 48 kbit/s), is roughly **240 MB**.
- Subtitles stay in Lingala, French and English (`dialogue_table.tsv`).

---

## 6. Questions to send (free; only with your OK, since they go out in your name)

- **To the F5/VITS Open Bible author (davidguzmanr, Hugging Face / GitHub `open-bible-models`):** "Is F5-TTS-OpenBible-Lingala trained from scratch, without SWivid's pretrained weights? The card's `base_model` field says SWivid/F5-TTS. Is speech generated with it, for a commercial game, under CC-BY-SA-4.0? Which open.bible audio edition was used, and under which license?"
- **To k2-fsa (OmniVoice):** "What license covers the OmniVoice base weights?"
- **To andrjboo (OmniVoice-Lingala):** "Is a commercial license possible for omnivoice-lingala?"

---

## 7. What is verified and what is not

| Claim | Status |
|---|---|
| Licenses written on each model card and in each site's terms | read on the pages, 24–25 Dec 2026 |
| VITS has one voice only | **verified**: no speaker table in the weights |
| Open Bible Lingala has 2 narrators | **verified** in the dataset (`speaker_id` column) |
| F5 lacks c, q and accents | **verified** in `vocab.txt` and in a test clip |
| F5 really trained from scratch | likely (config and vocab), **not confirmed** by the author |
| Open Bible Lingala audio is CC-BY-SA | stated by OpenSLR 129 and the BibleTTS paper; **open.bible page for this recording not found** |
| Whether generated speech is share-alike | **unsettled law**: ask a lawyer |
| CC-BY-SA and app store / console DRM | **open**: ask a lawyer |
| ElevenLabs / Giggy / Notevibes quality for Kinshasa Lingala + French | **not tested** (costs money) |
| How natural each model sounds | **needs your ears and a Kinois listener**: rate `LISTEN_AND_RATE.tsv` |

Files:
- `tools/voice/compare_models.py` (same 8 sentences, every model)
- `tools/voice/voice_cast_100.py` (voices 21–100)
- `tools/voice/organize_voices_100.py`
- the downloaded models and reference clips are in `~/Tosakana_Data/voice_models` and `~/Tosakana_Data/voice_refs`, outside the repo.

---

## 8. Cost of paid voices for 1,000, 5,000 and 10,000 lines (25 Dec 2026)

**Assumptions**
- Our lines average **62 characters**: the 80 new test lines, Lingala with French.
- We plan for **2 takes per line**, to pick the best one.
- So 1,000 lines ≈ 124,000 characters, 5,000 ≈ 620,000, and 10,000 ≈ 1.24 million.
- Prices come from the companies' pages and price guides (Dec 2026). **Check the live page before paying.**

| Service | Commercial use | 1,000 lines | 5,000 lines | 10,000 lines | Notes |
|---|---|---|---|---|---|
| **ElevenLabs** | Starter ($6/mo) and up | **≈ $22**: one month of Creator (121,000 credits; a few lines over or ≈ $1 extra) | **≈ $99**: one month of Pro (600,000 credits, plus ≈ $4 extra) | **≈ $200**: two months of Pro | 1 credit ≈ 1 character for standard models. Lingala supported, not yet tested by us. Instant voice cloning of consented speakers from Starter; professional cloning from Creator. Check the terms for whether output made while subscribed stays licensed after cancelling. |
| **Notevibes** | one listing says full commercial rights only on **Pro, $990/year**; the official page shows Personal $19/month, 200,000 credits | ≈ $990 (one year of Pro) if Pro is required | same | same | 30 Lingala voices advertised; credits vs characters unclear; **sources disagree**: ask them in writing |
| **Giggy** | only with an active paid plan or bought credits (per-clip certificates) | unknown: plans from about $3/month; credits per character not published | unknown | unknown | prices not on a page we could read; ask them |
| Free tiers (all three) | **non-commercial** | – | – | – | usable only to judge quality, never in the game |

**For the V20 alpha (about 500–1,000 lines), the cheapest cleared option is ElevenLabs Creator for one month (≈ $22).** It still needs:
1. a free-tier quality test by you and a Kinois listener (free output is not used in the game);
2. your OK to pay;
3. reading the exact plan terms on the day.

The voices would be either ElevenLabs' own library voices (their license) or consented Kinois speakers cloned with their written agreement (section 10).

## 9. Free models with commercial licenses that could learn Lingala

No model we found supports Lingala out of the box. These have permissive licenses, so a **Lingala fine-tune of them would stay commercially usable**, unlike F5's SWivid base (CC-BY-NC) or XTTS-v2 (Coqui Public Model License, not commercial):

| Model | License (checked on Hugging Face) | Languages | Cloning |
|---|---|---|---|
| openbmb/VoxCPM2 | Apache-2.0 | about 30 | yes |
| Qwen/Qwen3-TTS (1.7B base) | Apache-2.0 | 10 | yes, from about 3 s |
| ResembleAI/chatterbox (multilingual) | MIT | 23 | yes, but no longer maintained |
| Zyphra/Zonos v0.1 | Apache-2.0 | several | yes |
| hexgrad/Kokoro-82M | Apache-2.0 | a few | no (fixed voices); tiny and fast |

**Plan:** fine-tune one of them on **VOA Lingala (CC-BY-4.0, 950 h, with French)** + **FSI (CC0)** + our consented Kinois recordings.
- Fine-tuning is much cheaper than training from scratch, likely tens of GPU hours rather than thousands. That is perhaps $40–150 of rented GPU: **your decision**.
- A small trial could run on the Mac at night.
- Not downloaded yet. The models are 1–4 GB; we download only once you pick this path.
- Also needed: the base model's own training-data terms must not restrict our use. Check each card before choosing.

## 10. Our own Congolese voice library: start with 10–20 consenting speakers

**Who:** 10–20 Kinois, balanced:
- 5 women, 5 men;
- at least 2 elders, 2 young people, and 1–2 teenagers with a parent's or guardian's signature;
- if possible a pastor, a radio voice, a wewa driver and a market mama;
- children only later, with extra care.

**What each records** (about 20–30 minutes, phone in a quiet room, or a borrowed USB microphone):
- 50 game lines in Lingala with French;
- the same 10 lines in 5 moods: calm, happy/laughing, angry/shouting, afraid, whispering;
- 2 minutes of free talk about their day.

**Rights:** each signs the French agreement (`Docs/Voice/ACCORD_ENREGISTREMENT_VOIX_FR.md`): consent, commercial use, AI voice, payment, withdrawal limits, credit.

**Pay:** a fixed fee per session, set by you. Suggest an amount fair for Kinshasa, paid by mobile money with a receipt. Nothing is spent without your OK.

**Then:**
1. Their real recordings voice the alpha's most important lines directly (no AI needed).
2. The AI model (ElevenLabs cloning or our fine-tune) speaks the rest in their voices, with the same consent.
3. Each speaker's voice gets an ID. `VoiceCast.cs` keeps one person for one character, so voices stay consistent.

**Records kept:** for each speaker, the signed agreement (photo or PDF), ID check, date, recordings, payment receipt, and the list of characters using their voice. These are stored outside the public repo (personal data).

## 11. The rights checklist for every voice that ships

A line may go into a public build only if **all** are true:
1. **Training data:** the model's training data allows commercial use (written license: CC-BY, CC0, or the vendor's terms).
2. **Model:** the weights and every base model are licensed for commercial use (Apache-2.0, MIT, CC-BY, CC-BY-SA with its duties, or a paid plan that grants it).
3. **Voice consent:** the person whose voice it is (or whose voice was cloned) signed an agreement that covers games, commercial use and AI cloning. For designed voices: no real person is copied.
4. **Output:** the generated audio may be redistributed inside a paid game on Steam, itch.io, Google Play, the App Store and consoles, with no DRM conflict (no CC-BY-SA audio without a lawyer's OK).
5. **Recorded in `LICENSES.md`** with the source, date and proof.

The non-commercial OmniVoice samples fail point 2, so they never ship.

## 12. Message to the F5 / VITS Open Bible author (draft: you send it, or tell me to)

Where: the model's Hugging Face "Community" tab, <https://huggingface.co/multilingual-tts/F5-TTS-OpenBible-Lingala/discussions>, or the `open-bible-models` GitHub repository's issues. Sending needs your account, so it is posted only with your OK. Draft: `Docs/Voice/MESSAGE_F5_AUTHOR.md`.

## 13. Training our own Kinois voice model (researched 25 Dec 2026)

The goal is authentic Kinshasa speech, built from **recordings of consenting native speakers**. No public model speaks Kinois Lingala under a commercial licence, so the clean path is to **fine-tune a permissively licensed base model on our own consented recordings**. Nothing about Lingala was found; the closest proven recipes are for Yoruba and other low-resource languages.

| Base | Licence (weights) | Evidence it can learn a new language | Fit |
|---|---|---|---|
| **VoxCPM2** | Apache-2.0 | Two Yoruba fine-tunes, one trained on Yoruba–English **code-switching** (~1,039 h). Their notes: LoRA was not enough, a full fine-tune worked, and cloning from a reference clip works better than voice design | **best match**: Lingala–French code-switching is exactly our case |
| **Chatterbox Multilingual** | MIT (one NVIDIA page names another agreement for its hosted copy; check upstream) | Tajik and Slovak fine-tunes, training only its text-to-token part and borrowing a close language token. Swahili is in the base, which is useful for Bantu sounds | good second; lighter training |
| Spark-TTS (Nigerian languages fine-tune) | Apache-2.0 (per its card) | Igbo, Yoruba, Hausa, Pidgin | worth a test |
| F5-TTS | base is CC-BY-NC (Emilia data) | many fine-tunes | **not usable** for release |
| XTTS-v2 | Coqui public licence (non-commercial) | Wolof fine-tune | **not usable** for release |

**How much speech:**
- Community guides say 10–50 h for a new language. The Yoruba code-switching model used about 1,000 h.
- Our plan: **10–20 consenting Kinois, 1–2 h each = 10–40 h**, mostly natural conversation, plus clearly licensed Lingala text-reading audio if we find any. That is enough to start; more speakers later make it better.

**Compute:**
- A full fine-tune is too slow on the MacBook. It needs a rented GPU, roughly tens of GPU-hours. That costs money, so **it needs your approval first**; I will price it before asking.
- The Mac can do data preparation, tests and generation.

**What we own at the end:**
- the fine-tuned weights (Apache-2.0 or MIT base, plus our data);
- the speakers' written consent;
- generated lines we can ship.

The training data must have no non-commercial source mixed in.

**Next steps (no spending):**
1. Your listening and rating results from round 1 (NATIVE_RATING_PROTOCOL.md).
2. Recruit speakers with the agreement once a lawyer has reviewed it.
3. A 1-speaker pilot fine-tune once compute is approved.

Sources:
- VoxCPM2-Yoruba: https://huggingface.co/LyngualLabs/VoxCPM2-Yoruba
- Yoruba–English code-switching: https://huggingface.co/LyngualLabs/YorubaEnglish-CodeSwitching-TTS
- Chatterbox card: https://huggingface.co/ResembleAI/chatterbox/blob/main/README.md
- Chatterbox Tajik: https://huggingface.co/Tohirju/chatterbox-mtl-tajik
- Chatterbox low-resource notes: https://dev.to/pekisko/fine-tuning-chatterbox-on-a-low-resource-language-7-things-that-mattered-13e1
- NVIDIA hosted card: https://build.nvidia.com/resembleai/chatterbox-multilingual-tts/modelcard
- Spark-TTS African: https://huggingface.co/9jaLingo/9jaLingo-TTS-African-ckpt-25k
- African synthetic speech paper: https://arxiv.org/pdf/2507.17578
