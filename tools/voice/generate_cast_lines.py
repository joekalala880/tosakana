"""TOSAKANA Voice Engine (Version 20): voice every dialogue line in every APPROVED AI voice, for offline play.

Reads Assets/Resources/Voices/AI/cast.json. Only voices with approved = true are generated, and the game only plays
voices that are also license_ok = true (VoiceCast.cs). Each voice keeps one identity: its approved sample
(~/Tosakana_Data/voice_tests/omnivoice_cast/<id>.wav) is the reference for cloning, so every line sounds like the
same person.
Output: Assets/Resources/Voices/AI/<id>/<line key>.wav (24 kHz mono), the same line names as Joel's recordings.
Joel's recordings are not touched (backup: ~/Tosakana_Data/backups/joel_voice_2026-12-24).
Usage: python generate_cast_lines.py [--only <id>] [--model andrjboo/omnivoice-lingala]
LICENSE: the default model is CC-BY-NC (non-commercial). Lines made with it are for testing in dev builds only;
release builds need a commercially licensed model (Docs/VOICE_PLAN.md).
"""
import csv, json, os, sys, time
import numpy as np
import soundfile as sf
import torch
from omnivoice import OmniVoice

def arg(name, default=None):
    return sys.argv[sys.argv.index(name) + 1] if name in sys.argv else default

def main():
    proj = os.path.expanduser("~/Tosakana")
    cast = json.load(open(os.path.join(proj, "Assets/Resources/Voices/AI/cast.json"), encoding="utf-8"))["voices"]
    only = arg("--only")
    voices = [v for v in cast if v["approved"] and (only is None or v["id"] == only)]
    if not voices:
        print("no approved voices in cast.json: nothing to do (approve a voice after the listening test first)"); return
    lines = list(csv.DictReader(open(os.path.join(proj, "tools/voice/dialogue_table.tsv"), encoding="utf-8"), delimiter="\t"))
    samples = os.path.expanduser("~/Tosakana_Data/voice_tests/omnivoice_cast")
    meta = {r["file"][:-4]: r for r in csv.DictReader(open(os.path.join(samples, "cast.tsv"), encoding="utf-8"), delimiter="\t")}
    dev = "mps" if torch.backends.mps.is_available() else "cpu"
    model = OmniVoice.from_pretrained(arg("--model", "andrjboo/omnivoice-lingala"), device_map=dev, dtype=torch.float32)
    for v in voices:
        ref = os.path.join(samples, v["id"] + ".wav")
        ref_text = meta.get(v["id"], {}).get("line (Lingala + French)")
        out = os.path.join(proj, "Assets/Resources/Voices/AI", v["id"]); os.makedirs(out, exist_ok=True)
        t0 = time.time(); n = 0
        for r in lines:
            path = os.path.join(out, r["key"] + ".wav")
            if os.path.exists(path): continue
            torch.manual_seed(7)
            a = model.generate(text=r["lingala"], language="ln", ref_audio=ref, ref_text=ref_text)[0]
            a = np.asarray(a, dtype=np.float32).reshape(-1)
            a = a / max(1e-6, float(np.abs(a).max())) * 0.9
            sf.write(path, a, 24000); n += 1
        print(f"{v['id']}: {n} lines in {time.time() - t0:.0f} s -> {out}")

if __name__ == "__main__":
    main()
