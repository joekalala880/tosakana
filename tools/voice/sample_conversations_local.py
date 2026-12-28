"""TOSAKANA: the seven sample conversations with the voices already on this Mac (OmniVoice-Lingala, CC-BY-NC: LISTENING TEST ONLY,
never in the game). Each speaker keeps one voice. One .m4a per conversation, for Joel to judge the scripts and the kind of voices.
Usage: voicevenv/bin/python -I sample_conversations_local.py <out folder>"""
import csv, json, os, subprocess, sys, time
import numpy as np, soundfile as sf, torch
from omnivoice import OmniVoice
H = os.path.expanduser("~"); here = os.path.dirname(os.path.abspath(__file__)); out = sys.argv[1]; os.makedirs(out + "/lines", exist_ok=True)
SRC = f"{H}/Downloads/Tosakana_Files/AI_voices_100/1_NON_COMMERCIAL_OmniVoice_100_designed_voices"
d = json.load(open(here + "/sample_conversations.json", encoding="utf-8"))
ref = {r["file"][:-4]: r["line (Lingala + French)"] for r in csv.DictReader(open(f"{SRC}/LISTEN_AND_RATE.tsv", encoding="utf-8"), delimiter="\t")}
m = OmniVoice.from_pretrained("andrjboo/omnivoice-lingala", device_map="mps" if torch.backends.mps.is_available() else "cpu", dtype=torch.float32)
for c in d["conversations"]:
    t = time.time(); parts = []
    for i, (who, style, text, en) in enumerate(c["lines"]):
        done = f"{out}/lines/{c['id']}__{i + 1}_{who.replace(' ', '_')}.wav"
        if os.path.exists(done): w = sf.read(done, dtype="float32")[0]; parts += [w, np.zeros(int(24000 * 0.28), np.float32)]; continue
        r = d["cast"][who]["ref"]; torch.manual_seed(11 + i)
        a = m.generate(text=text, language="ln", ref_audio=f"{SRC}/{r}.wav", ref_text=ref[r])[0]
        w = np.asarray(a.float().cpu().numpy() if hasattr(a, "cpu") else a, dtype=np.float32).reshape(-1)
        loud = np.sqrt(np.mean(w ** 2)) + 1e-6; w = np.clip(w * (0.09 / loud), -0.97, 0.97)     # the same loudness for everyone
        sf.write(f"{out}/lines/{c['id']}__{i + 1}_{who.replace(' ', '_')}.wav", w, 24000)
        parts += [w, np.zeros(int(24000 * 0.28), np.float32)]
    wav = f"{out}/{c['id']}.wav"; sf.write(wav, np.concatenate(parts), 24000)
    subprocess.run(["afconvert", "-f", "m4af", "-d", "aac", "-b", "64000", wav, wav[:-4] + ".m4a"], check=True); os.remove(wav)
    print(f"{c['id']}: {sum(len(p) for p in parts) / 24000:.1f} s made in {time.time() - t:.0f} s", flush=True)
