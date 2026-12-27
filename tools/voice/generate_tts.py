"""TOSAKANA Voice Engine, step 2: test a free Lingala AI voice (UBC-NLP Simba-TTS-lin, MMS/VITS, CC-BY-4.0).
Nothing goes into the game from here: clips go to ~/Tosakana_Data/voice_tests/<model>/ for listening tests first.
  1. every line of dialogue_table.tsv, spoken by the model (<key>.wav)
  2. mixed Lingala + French lines, to hear how it handles switching (the model only learned Lingala)
  3. a blind A/B sample: 10 lines, your recording vs the AI voice, in random order (blind/NN_A.wav, NN_B.wav),
     with the answers in blind/answers.txt (open it only after listening)
  4. the time to make each clip (offline generation and caching cost)
Usage: python generate_tts.py <Tosakana project dir>      (needs ~/Tosakana_Data/voicevenv)
LICENSE: PROTOTYPE ONLY. Simba-TTS-lin is a fine-tune of Meta MMS (CC-BY-NC 4.0): never ship its audio (Docs/LICENSES.md).
"""
import csv, os, random, shutil, sys, time
import numpy as np
import scipy.io.wavfile as wavfile
import torch
from transformers import VitsModel, AutoTokenizer

MODEL = "UBC-NLP/Simba-TTS-lin"
MIXED = [  # Lingala with French, as Kinois speak (to check pronunciation of the French parts)
    ("mix_ca_va", "Mbote ndeko, ça va? Ozali malamu?"),
    ("mix_taxi", "Chauffeur, tokende Victoire, nazali pressé!"),
    ("mix_prix", "Ntalo boni? C'est trop cher, kitisa moke."),
    ("mix_police", "Monsieur l'agent, nazali na mikanda nyonso."),
    ("mix_wewa", "Wewa! Ozo kende wapi? Mille cinq cents, tokende!"),
]

def main(proj):
    here = os.path.dirname(os.path.abspath(__file__))
    rows = list(csv.DictReader(open(os.path.join(here, "dialogue_table.tsv"), encoding="utf-8"), delimiter="\t"))
    out = os.path.expanduser("~/Tosakana_Data/voice_tests/simba_lin"); os.makedirs(out, exist_ok=True)
    dev = "mps" if torch.backends.mps.is_available() else "cpu"
    t0 = time.time()
    tok = AutoTokenizer.from_pretrained(MODEL); model = VitsModel.from_pretrained(MODEL).to(dev).eval()
    sr = model.config.sampling_rate
    print(f"model loaded in {time.time() - t0:.1f} s on {dev}, {sr} Hz")
    def say(text, path):
        inp = tok(text, return_tensors="pt").to(dev)
        if inp["input_ids"].shape[1] == 0: return None
        torch.manual_seed(243)
        with torch.no_grad(): w = model(**inp).waveform[0].float().cpu().numpy()
        w = w / max(1e-6, float(np.abs(w).max())) * 0.9
        wavfile.write(path, sr, (w * 32767).astype(np.int16))
        return len(w) / sr
    times, secs = [], 0.0
    for r in rows:
        t = time.time(); d = say(r["lingala"], os.path.join(out, r["key"] + ".wav")); times.append(time.time() - t)
        if d: secs += d
    for k, text in MIXED:
        say(text, os.path.join(out, k + ".wav"))
    print(f"{len(rows)} lines + {len(MIXED)} mixed lines -> {out}; {secs:.0f} s of speech, {np.mean(times) * 1000:.0f} ms per line")
    # the blind A/B sample against your own recordings
    rec = [r for r in rows if r["recorded"] == "you"]
    random.seed(7); pick = random.sample(rec, min(10, len(rec)))
    blind = os.path.join(out, "blind"); shutil.rmtree(blind, ignore_errors=True); os.makedirs(blind)
    ans = ["Blind test: for each number, listen to A and B. Which sounds like a real Kinois? Rate each 1-5 for",
           "pronunciation and naturalness. Only then read the answers below.", ""]
    for i, r in enumerate(pick, 1):
        mine = os.path.join(proj, "Assets/Resources/Voices", r["key"] + ".wav"); ai = os.path.join(out, r["key"] + ".wav")
        if not os.path.exists(ai): continue
        a, b = (mine, ai) if random.random() < 0.5 else (ai, mine)
        shutil.copy(a, os.path.join(blind, f"{i:02d}_A.wav")); shutil.copy(b, os.path.join(blind, f"{i:02d}_B.wav"))
        ans.append(f"{i:02d}  \"{r['lingala']}\"  ({r['english']})  ->  A = {'you' if a == mine else 'AI'}, B = {'you' if b == mine else 'AI'}")
    open(os.path.join(blind, "answers.txt"), "w").write("\n".join(ans[:3]) + "\n\n\n\n\n\n\n\n\n\n" + "\n".join(ans[3:]) + "\n")
    print(f"blind sample: {len(ans) - 3} pairs in {blind}")

if __name__ == "__main__":
    main(sys.argv[1])
