"""Puts the AI voice evaluation samples in ~/Downloads/Tosakana_Files/AI_voices_100/, with non-commercial and candidate audio in
separate, clearly named folders, plus a rating sheet. Copies only; the originals stay in ~/Tosakana_Data/voice_tests."""
import csv, os, shutil

H = os.path.expanduser("~")
SRC = f"{H}/Tosakana_Data/voice_tests"
DST = f"{H}/Downloads/Tosakana_Files/AI_voices_100"
NC = f"{DST}/1_NON_COMMERCIAL_OmniVoice_100_designed_voices"
CMP = f"{DST}/2_same_8_sentences_every_model"
REF = f"{DST}/3_reference_clips_used_by_F5"
os.makedirs(NC, exist_ok=True); os.makedirs(CMP, exist_ok=True); os.makedirs(REF, exist_ok=True)

rows = []
first = f"{SRC}/omnivoice_cast/cast.tsv"
if os.path.exists(first):
    for r in csv.DictReader(open(first, encoding="utf-8"), delimiter="\t"):
        n = int(r["file"][:2]); name = f"{n:03d}_{r['character']}.wav"
        shutil.copy2(f"{SRC}/omnivoice_cast/{r['file']}", f"{NC}/{name}")
        rows.append([name, r["character"], r["scene"], r["emotion"], r["voice design"], 1000 + n, r["line (Lingala + French)"], r["English"]])
more = f"{SRC}/omnivoice_cast_100/cast.tsv"
if os.path.exists(more):
    for r in csv.DictReader(open(more, encoding="utf-8"), delimiter="\t"):
        shutil.copy2(f"{SRC}/omnivoice_cast_100/{r['file']}", f"{NC}/{r['file']}")
        rows.append([r["file"], r["character"], r["group"], r["emotion"], r["voice design"], r["seed"], r["line (Lingala + French)"], r["English"]])
with open(f"{NC}/LISTEN_AND_RATE.tsv", "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f, delimiter="\t")
    w.writerow(["file", "character", "group", "emotion asked", "voice design", "seed", "line (Lingala + French)", "English",
                "natural? 1-5", "sounds Kinois? 1-5", "emotion right? y/n", "different from the others? y/n", "Lingala correct? (Kinois reviewer)", "notes"])
    w.writerows(sorted(rows))

for d in sorted(os.listdir(f"{SRC}/compare")) if os.path.isdir(f"{SRC}/compare") else []:
    p = f"{SRC}/compare/{d}"
    if os.path.isdir(p):
        label = ("CANDIDATE_CC-BY-SA__" if d.startswith(("f5__", "vits__")) else "") + d
        shutil.copytree(p, f"{CMP}/{label}", dirs_exist_ok=True)
for t in ["timing.tsv"]:
    if os.path.exists(f"{SRC}/compare/{t}"): shutil.copy2(f"{SRC}/compare/{t}", f"{CMP}/{t}")
R = f"{H}/Tosakana_Data/voice_refs"
for src, name in [(f"{R}/openbible/ref_SPEAKER_00.wav", "openbible_narrator_00 (CC-BY-SA-4.0, Biblica open.bible).wav"),
                  (f"{R}/openbible/ref_SPEAKER_01.wav", "openbible_narrator_01 (CC-BY-SA-4.0, Biblica open.bible).wav")]:
    if os.path.exists(src): shutil.copy2(src, f"{REF}/{name}")
if os.path.isdir(f"{R}/fsi/clips"):
    for c in sorted(os.listdir(f"{R}/fsi/clips")): shutil.copy2(f"{R}/fsi/clips/{c}", f"{REF}/fsi_{c[:-4]} (FSI 1963, public domain, CC0).wav")

open(f"{DST}/README.txt", "w", encoding="utf-8").write(f"""TOSAKANA - AI Lingala voices for evaluation (25 Dec 2026)
Nothing in this folder is in the game. Nothing here may be used in a release as it is.

1_NON_COMMERCIAL_OmniVoice_100_designed_voices  ({len(rows)} voices)
   Model: andrjboo/omnivoice-lingala, license CC-BY-NC-4.0 = NON-COMMERCIAL. For judging only.
   Each voice is designed from gender, age, pitch (and whisper) and its own random seed: different speakers, not pitch-shifts.
   001-020 are the first listening test; 021-100 are new (drivers, chargeurs, police, vendors, church, radio, business owners,
   children, young people, elderly, story characters, reactions to gameplay).
   Fill in LISTEN_AND_RATE.tsv (open it in Numbers or Excel). The Lingala lines were written by Claude: a Kinois should check them.

2_same_8_sentences_every_model
   The same 8 lines (street Lingala with French; calm, bargaining, angry, shouting, solemn, radio, whisper, laughing) by:
   - CANDIDATE_CC-BY-SA__f5__...   F5-TTS-OpenBible-Lingala (CC-BY-SA-4.0). The voice comes from a reference clip (folder 3).
   - CANDIDATE_CC-BY-SA__vits__... VITS-OpenBible-Lingala (CC-BY-SA-4.0). Only one voice.
   - omni_NONCOMMERCIAL__...       OmniVoice-Lingala (non-commercial), for comparison.
   "Candidate" means: possibly usable commercially, with conditions and open questions. Read Docs/AI_VOICE_LICENSING.md first.
   The Open Bible models know only Lingala letters (no c, q or accents), so French words were respelled
   (marché -> marshe, attention -> atansio); timing.tsv shows exactly what each model was given.

3_reference_clips_used_by_F5
   Open Bible narrators (the model's own training data) and FSI Lingala Basic Course 1963 (public domain).
   Used only to test the model. A real game voice needs a signed voice release from the person speaking.
""")
print(f"organized: {len(rows)} designed voices, {len(os.listdir(CMP))} comparison entries -> {DST}")
