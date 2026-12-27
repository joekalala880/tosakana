"""TOSAKANA: the authenticity test. 20 different characters say the SAME 4 street sentences, so native Kinois can judge accent,
pronunciation, rhythm, emotion and naturalness side by side (rating form: Docs/Voice/NATIVE_RATING_PROTOCOL.md).

- OmniVoice-Lingala (CC-BY-NC, NON-COMMERCIAL, evaluation only): each character clones its own sample from the 100-voice test,
  so it keeps the same voice in every sentence. Tags [laughter] are real non-verbal tokens of the model.
- F5-TTS-OpenBible-Lingala (CC-BY-SA candidate, not cleared): the same 4 sentences in its 8 reference voices, French respelled
  with tools/voice/kinshasa_lexicon.tsv; it has no laughter token, so the tags are removed.
No pitch or speed changes. The sentences are Claude's draft of street Kinois and must be corrected by native speakers.
Usage: voicevenv/bin/python -I authenticity_20.py   (takes the benchmark lock through voice_round_auth.sh)
"""
import csv, os, sys, time
import numpy as np
import soundfile as sf

H = os.path.expanduser("~")
SRC = f"{H}/Downloads/Tosakana_Files/AI_voices_100/1_NON_COMMERCIAL_OmniVoice_100_designed_voices"
OUT = f"{H}/Downloads/Tosakana_Files/AI_voices_authenticity_20"
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

SENTENCES = [
    ("1_greeting", "warm, surprised", "Eh ndeko, mbote! Sango nini? Ça fait longtemps, ozalaki wapi boye?",
     "Hey friend, hello! What's new? It's been a long time, where have you been?"),
    ("2_argument", "angry, arguing", "Zongisa ngai mbongo na ngai lelo! Nakoki lisusu te, c'est fini, oyoki?",
     "Give me back my money today! I can't take it anymore, it's over, you hear?"),
    ("3_joke", "joking, laughing", "[laughter] Tala ye! Alati costume na molunge boye, akomi lokola ministre! [laughter]",
     "Look at him! Wearing a suit in this heat, he thinks he's a minister!"),
    ("4_traffic", "impatient", "Embouteillage oyo ekoki te! Chauffeur, kanga porte, tokende, on est en retard!",
     "This traffic jam is too much! Driver, shut the door, let's go, we're late!"),
]
# 20 characters from the 100-voice test: ages, genders, jobs (file, short name)
CAST = ["001_wewa_driver", "002_market_customer", "005_police_officer", "007_young_woman_friend", "008_grandmother", "009_child",
        "011_radio_presenter", "014_church_mother", "024_taxi_driver_woman", "025_taxi_driver_old", "033_chargeur_kid",
        "043_fruit_seller_grandma", "053_pastor_preaching", "058_morning_show_host", "069_boy_football", "076_rapper", "078_sapeur",
        "081_girlfriend_arguing", "083_grandfather_storyteller", "089_gang_boss"]

MORE_RESPELL = {"ça": "sa", "fait": "fe", "longtemps": "lonta", "costume": "kostim", "chauffeur": "shofer", "porte": "port",
                "est": "et", "en": "an", "retard": "retar", "ministre": "minist", "fini": "fini", "embouteillage": "ambutiyaz"}


def norm(w):
    w = np.asarray(w, dtype=np.float32).reshape(-1)
    return w / max(1e-6, float(np.abs(w).max())) * 0.9


def main():
    import torch
    rows = []
    lines = {r["file"]: r for r in csv.DictReader(open(f"{SRC}/LISTEN_AND_RATE.tsv", encoding="utf-8"), delimiter="\t")}
    nc = f"{OUT}/1_NON_COMMERCIAL_OmniVoice_20_characters"; os.makedirs(nc, exist_ok=True)
    from omnivoice import OmniVoice
    dev = "mps" if torch.backends.mps.is_available() else "cpu"
    model = OmniVoice.from_pretrained("andrjboo/omnivoice-lingala", device_map=dev, dtype=torch.float32)
    for who in CAST:
        ref = f"{SRC}/{who}.wav"; ref_text = lines[who + ".wav"]["line (Lingala + French)"]
        for key, emo, text, en in SENTENCES:
            torch.manual_seed(7)
            t = time.time()
            a = model.generate(text=text, language="ln", ref_audio=ref, ref_text=ref_text)[0]
            w = a.float().cpu().numpy() if hasattr(a, "cpu") else np.asarray(a)
            name = f"{who}__{key}.wav"; sf.write(f"{nc}/{name}", norm(w), 24000)
            rows.append(["OmniVoice (NON-COMMERCIAL)", who, name, emo, text, en, f"{len(w) / 24000:.1f}", f"{time.time() - t:.1f}"])
            print(f"omni {name}", flush=True)
    del model
    if torch.backends.mps.is_available(): torch.mps.empty_cache()
    # F5 candidate, same sentences
    import compare_models as cm
    cm.RESPELL.update(MORE_RESPELL)
    cm.SENTENCES[:] = [(k, e, t.replace("[laughter]", "").strip(), en) for k, e, t, en in SENTENCES]
    cm.OUT = f"{OUT}/2_CANDIDATE_CC-BY-SA_F5_8_voices"
    f5rows = []
    cm.run_f5(f5rows)
    for r in f5rows: rows.append(["F5 OpenBible (CC-BY-SA candidate)", r[1], r[2], r[3], r[4], "", r[7], r[8]])
    with open(f"{OUT}/samples.tsv", "w", newline="", encoding="utf-8") as f:
        wr = csv.writer(f, delimiter="\t"); wr.writerow(["model", "character / voice", "file", "emotion asked", "line", "English", "seconds", "made in s"]); wr.writerows(rows)
    print(f"done: {len(rows)} clips -> {OUT}")


if __name__ == "__main__":
    main()
