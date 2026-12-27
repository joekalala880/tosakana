"""TOSAKANA: the same sentences spoken by each free Lingala voice model, for a fair listening comparison (25 Dec 2026).

Models (licenses and limits: Docs/AI_VOICE_LICENSING.md):
  f5    multilingual-tts/F5-TTS-OpenBible-Lingala  CC-BY-SA-4.0 (candidate, see the doc). Zero-shot: the voice comes from a reference clip.
  vits  multilingual-tts/VITS-OpenBible-Lingala    CC-BY-SA-4.0 (candidate). ONE voice (card says multispeaker; the weights are not).
  omni  andrjboo/omnivoice-lingala                 CC-BY-NC-4.0: NON-COMMERCIAL, prototype only, never in a release.

Reference voices for F5 (evaluation only; production voices need a signed voice release from the speaker):
  - the two Open Bible Lingala narrators (the model's own training data, CC-BY-SA-4.0),
  - six clips of the FSI Lingala Basic Course, 1963 (US government work, public domain; dataset CC0).
VOA journalists are deliberately NOT cloned: the recordings are public domain, but copying a living person's voice is not.

Usage: voicevenv/bin/python -I compare_models.py f5 omni     (vits runs in coquivenv: coquivenv/bin/python -I compare_models.py vits)
Output: ~/Tosakana_Data/voice_tests/compare/<model>__<voice>/<nn>_<key>.wav and timing.tsv
"""
import csv, io, json, os, sys, time, unicodedata
import numpy as np
import soundfile as sf

HOME = os.path.expanduser("~")
DATA = f"{HOME}/Tosakana_Data"
OUT = f"{DATA}/voice_tests/compare"
M = f"{DATA}/voice_models"
R = f"{DATA}/voice_refs"
SMOKE = os.environ.get("SMOKE") == "1"   # one line, one voice, on one CPU thread (safe beside a benchmark)

# The test sentences: street Lingala with French, as Kinois speak; written by Claude, to be reviewed by Kinois.
SENTENCES = [
    ("greeting", "calm", "Mbote ndeko, ozali malamu? Lelo tokei na Gombe, na marché ya centre-ville.",
     "Hello friend, are you well? Today we're going to Gombe, to the downtown market."),
    ("taxi_fare", "bargaining", "Taxi oyo ezali mille cinq cents francs, kasi pona yo nakopesa réduction.",
     "This taxi is 1,500 francs, but for you I'll give a discount."),
    ("jam_anger", "angry", "Eh! Ozali kobeta motuka na ngai? Fais attention, ndeko! Otali te?",
     "Hey! You're hitting my car? Watch out, friend! Can't you see?"),
    ("chargeur_shout", "shouting", "Victoire! Victoire! Esika moko etikali, bokota noki, on y va!",
     "Victoire! Victoire! One seat left, get in quick, let's go!"),
    ("pastor", "solemn", "Bandeko, Nzambe azali malamu. Tika tobondela elongo mpo na mboka na biso.",
     "Brothers and sisters, God is good. Let us pray together for our country."),
    ("radio", "bright", "Bonsoir na bino nyonso, bayoki ya radio. Ezali ngonga ya sango ya Kinshasa.",
     "Good evening everyone, dear listeners. It's time for the Kinshasa news."),
    ("whisper_fixer", "whispering", "Yoka malamu... mbongo ezali na kati ya sakosi. Moto moko te asengeli koyeba.",
     "Listen carefully... the money is in the bag. Nobody must know."),
    ("laugh_friend", "laughing", "Ha ha ha! Ndeko na ngai, ozali komema ngai na liboma! C'est trop, vraiment!",
     "Ha ha ha! My friend, you're driving me crazy! It's too much, really!"),
]


# The Open Bible models learned only Lingala spelling: no c, q or accents. Kinois say these French words like this
# (respelled in Lingala letters; Claude's guesses, to be checked by Kinois). Used only for f5 and vits; OmniVoice gets the real text.
RESPELL = {"marché": "marshe", "centre-ville": "santre-vil", "mille": "mil", "cinq": "sink", "cents": "sa", "francs": "fran",
           "réduction": "redyksio", "fais": "fe", "attention": "atansio", "on": "on", "y": "i", "taxi": "taksi", "va": "va", "bonsoir": "bonswar",
           "radio": "radio", "c'est": "se", "trop": "tro", "vraiment": "vreman", "victoire": "viktwar", "pona": "pona"}


def respell(text):
    import re
    def one(m):
        w = m.group(0); r = RESPELL.get(w.lower().replace("\u2019", "'"))
        if r is None: return w
        return r.capitalize() if w[0].isupper() else r
    return re.sub(r"[A-Za-zÀ-ÿ'\u2019]+(?:-[A-Za-zÀ-ÿ]+)*", one, text)


def clean_for(chars, text):
    """Keep only the letters a model knows (accents stripped first); report what was lost."""
    t = text.replace("\u2019", "'")
    t = "".join(c for c in unicodedata.normalize("NFD", t) if unicodedata.category(c) != "Mn")
    kept = "".join(c for c in t if c in chars)
    return kept, sorted(set(c for c in t if c not in chars))


def save(path, w, sr):
    w = np.asarray(w, dtype=np.float32).reshape(-1)
    w = w / max(1e-6, float(np.abs(w).max())) * 0.9
    sf.write(path, w, sr)
    return len(w) / sr


def openbible_refs():
    """One 6-10 s clip per Open Bible narrator, resampled to 24 kHz."""
    import librosa, pyarrow.parquet as pq
    out = {}
    t = pq.read_table(f"{R}/openbible/test-00000.parquet").to_pandas()
    for spk in sorted(t["speaker_id"].unique()):
        rows = t[(t.speaker_id == spk) & (t.duration_seconds >= 6) & (t.duration_seconds <= 10)]
        r = rows.iloc[0]
        a, sr = sf.read(io.BytesIO(r["audio"]["bytes"]))
        if a.ndim > 1: a = a.mean(axis=1)
        a = librosa.resample(a.astype(np.float32), orig_sr=sr, target_sr=24000)
        p = f"{R}/openbible/ref_{spk}.wav"; sf.write(p, a, 24000)
        out[f"openbible_{spk.lower()}"] = (p, r["text"])
    return out


def fsi_refs():
    meta = {json.loads(l)["id"]: json.loads(l) for l in open(f"{R}/fsi/metadata.jsonl", encoding="utf-8")}
    return {f"fsi_{os.path.basename(p)[:-4]}": (f"{R}/fsi/clips/{p}", meta[p[:-4]]["text_plain"]) for p in sorted(os.listdir(f"{R}/fsi/clips"))}


def run_f5(rows):
    sys.path.insert(0, f"{DATA}/voice_stubs")   # empty wandb/datasets: training-only imports
    import torch, torchaudio
    def load(path, *a, **k):   # torchaudio 2.11 wants torchcodec to read a wav; soundfile does it
        w, sr = sf.read(path, dtype="float32", always_2d=True)
        return torch.from_numpy(w.T.copy()), sr
    torchaudio.load = load
    from omegaconf import OmegaConf
    from hydra.utils import get_class
    from f5_tts.infer.utils_infer import infer_process, load_model, load_vocoder
    d = f"{M}/f5_openbible_lingala"
    dev = "mps" if torch.backends.mps.is_available() and not SMOKE else "cpu"
    if SMOKE: torch.set_num_threads(1)
    t0 = time.time()
    cfg = OmegaConf.load(f"{d}/F5-TTS_OpenBible_Lingala.yaml")
    model = load_model(get_class(f"f5_tts.model.{cfg.model.backbone}"), cfg.model.arch, f"{d}/model_last.pt",
                       mel_spec_type="vocos", vocab_file=f"{d}/vocab.txt", use_ema=True, device=dev)
    voc = load_vocoder(vocoder_name="vocos", is_local=True, local_path=f"{M}/vocos_mel_24khz", device=dev)
    print(f"f5 loaded in {time.time() - t0:.0f} s on {dev}", flush=True)
    chars = set(l.rstrip("\n") for l in open(f"{d}/vocab.txt", encoding="utf-8"))
    refs = {**openbible_refs(), **fsi_refs()}
    if SMOKE: refs = dict(list(refs.items())[:1])
    for voice, (ref, ref_text) in refs.items():
        os.makedirs(f"{OUT}/f5__{voice}", exist_ok=True)
        rt, _ = clean_for(chars, ref_text)
        for i, (key, emo, text, en) in enumerate(SENTENCES[:1] if SMOKE else SENTENCES, 1):
            gt, lost = clean_for(chars, respell(text))
            t = time.time()
            w, sr, _ = infer_process(ref, rt + " ", gt, model, voc, mel_spec_type="vocos", device=dev, nfe_step=32, show_info=lambda *a: None)
            dt = time.time() - t
            secs = save(f"{OUT}/f5__{voice}/{i:02d}_{key}.wav", w, sr)
            rows.append(["f5", voice, f"{i:02d}_{key}.wav", emo, text, gt, "".join(lost), f"{secs:.1f}", f"{dt:.1f}"])
            print(f"f5 {voice} {key}: {secs:.1f} s of speech in {dt:.1f} s" + (f"  (letters the model lacks, dropped: {''.join(lost)})" if lost else ""), flush=True)


def run_vits(rows):
    import torch
    from TTS.utils.synthesizer import Synthesizer
    from TTS.tts.utils.speakers import SpeakerManager
    d = f"{M}/vits_openbible_lingala"
    t0 = time.time()
    # The card says "multispeaker", but the weights have no speaker table (no emb_g) and config.json says
    # use_speaker_embedding false: it is ONE voice, a blend of the two Open Bible narrators.
    syn = Synthesizer(tts_checkpoint=f"{d}/model_last.pth", tts_config_path=f"{d}/config.json", use_cuda=False)
    print(f"vits loaded in {time.time() - t0:.0f} s on cpu", flush=True)
    chars = set("abcdefghijklmnoprstuvwyz!\"'(),-.:;? ")
    for spk in [None]:
        voice = "openbible_single_voice"
        os.makedirs(f"{OUT}/vits__{voice}", exist_ok=True)
        for i, (key, emo, text, en) in enumerate(SENTENCES, 1):
            gt, lost = clean_for(chars, respell(text).lower())
            t = time.time()
            w = syn.tts(gt, speaker_name=None)
            dt = time.time() - t
            secs = save(f"{OUT}/vits__{voice}/{i:02d}_{key}.wav", w, syn.output_sample_rate)
            rows.append(["vits", voice, f"{i:02d}_{key}.wav", emo, text, gt, "".join(lost), f"{secs:.1f}", f"{dt:.1f}"])
            print(f"vits {voice} {key}: {secs:.1f} s in {dt:.1f} s" + (f"  (dropped: {''.join(lost)})" if lost else ""), flush=True)


def run_omni(rows):
    import torch
    from omnivoice import OmniVoice
    dev = "mps" if torch.backends.mps.is_available() else "cpu"
    t0 = time.time()
    model = OmniVoice.from_pretrained("andrjboo/omnivoice-lingala", device_map=dev, dtype=torch.float32)
    print(f"omni loaded in {time.time() - t0:.0f} s on {dev}", flush=True)
    for voice, instruct, seed in [("designed_man_young", "male, young adult, moderate pitch", 1001), ("designed_woman_middleaged", "female, middle-aged, moderate pitch", 1002)]:
        os.makedirs(f"{OUT}/omni_NONCOMMERCIAL__{voice}", exist_ok=True)
        for i, (key, emo, text, en) in enumerate(SENTENCES, 1):
            torch.manual_seed(seed)
            ins = instruct + (", whisper" if emo == "whispering" else "")
            t = time.time()
            a = model.generate(text=text, language="ln", instruct=ins)
            dt = time.time() - t
            w = a[0].float().cpu().numpy() if hasattr(a[0], "cpu") else np.asarray(a[0])
            secs = save(f"{OUT}/omni_NONCOMMERCIAL__{voice}/{i:02d}_{key}.wav", w, 24000)
            rows.append(["omni (NON-COMMERCIAL)", voice, f"{i:02d}_{key}.wav", emo, text, text, "", f"{secs:.1f}", f"{dt:.1f}"])
            print(f"omni {voice} {key}: {secs:.1f} s in {dt:.1f} s", flush=True)


def main():
    os.makedirs(OUT, exist_ok=True)
    rows = []
    for m in sys.argv[1:]:
        {"f5": run_f5, "vits": run_vits, "omni": run_omni}[m](rows)
    path = f"{OUT}/timing{'_smoke' if SMOKE else ''}.tsv"; new = not os.path.exists(path)
    with open(path, "a", newline="", encoding="utf-8") as f:
        wr = csv.writer(f, delimiter="\t")
        if new: wr.writerow(["model", "voice", "file", "emotion", "line asked", "text the model got", "letters dropped", "seconds", "made in s"])
        wr.writerows(rows)
    a = sum(float(r[7]) for r in rows); t = sum(float(r[8]) for r in rows)
    print(f"done: {len(rows)} clips, {a:.0f} s of speech in {t:.0f} s ({t / max(1, a):.2f} s per second of speech) -> {OUT}")


if __name__ == "__main__":
    main()
