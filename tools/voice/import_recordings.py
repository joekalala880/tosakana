#!/usr/bin/env python3
"""Import a consenting speaker's recordings into the game (see Docs/Voice/RECORDING_SCRIPT.md).

  python3 tools/voice/import_recordings.py <folder> --id 03_mama_kalamu --gender female --age middle-aged --role vendor
         [--retakes A:5,12] [--dry]

<folder> holds one file per part of the script (A.m4a, B.m4a ... or any names, taken in name order); any format
macOS can read (m4a, wav, mp3, caf, aac). Each file is cut where the speaker paused (about 1 s of silence or more),
so part A must give 20 pieces. "--retakes A:5,12" means lines 5 and 12 of part A were said twice: the second take is kept.

Writes Assets/Resources/Voices/AI/<id>/<line key>.wav (44.1 kHz mono, trimmed, even loudness) and adds the speaker to
Resources/Voices/AI/cast.json with approved=false and license_ok=false. The game uses the voice only after Joel sets
   "license_ok": true   once the agreement is signed (and "consent": "<file of the signed agreement>")
   "approved": true     once Joel and a Kinois have listened to it.
The signed agreement itself stays private: never in the repository.
"""
import argparse, json, os, subprocess, sys, tempfile, wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RATE = 44100
PER_PART = 20


def load(path, tmp):
    out = os.path.join(tmp, os.path.basename(path) + '.wav')
    subprocess.run(['afconvert', '-f', 'WAVE', '-d', f'LEI16@{RATE}', '-c', '1', path, out], check=True, capture_output=True)
    b = open(out, 'rb').read()          # (afconvert writes the "extensible" WAV header, which the wave module refuses)
    i = 12
    while i + 8 <= len(b):
        size = int.from_bytes(b[i + 4:i + 8], 'little')
        if b[i:i + 4] == b'data':
            return np.frombuffer(b[i + 8:i + 8 + size], dtype=np.int16).astype(np.float32) / 32768.0
        i += 8 + size + (size & 1)
    raise ValueError('no sound in ' + path)


def pieces(x, min_gap=1.0, min_len=0.25):
    hop = int(RATE * 0.02)
    n = len(x) // hop
    if n == 0:
        return []
    rms = np.sqrt(np.mean(x[:n * hop].reshape(n, hop) ** 2, axis=1) + 1e-12)
    db = 20 * np.log10(rms)
    floor, loud = np.percentile(db, 10), np.percentile(db, 95)
    on = db > floor + max(10.0, (loud - floor) * 0.3)
    segs, start, quiet = [], None, 0
    for i, v in enumerate(on):
        if v:
            if start is None:
                start = i
            quiet = 0
        elif start is not None:
            quiet += 1
            if quiet * 0.02 >= min_gap:
                segs.append((start, i - quiet + 1)); start, quiet = None, 0
    if start is not None:
        segs.append((start, n))
    pad = int(0.08 / 0.02)
    return [x[max(0, a - pad) * hop:min(n, b + pad) * hop] for a, b in segs if (b - a) * 0.02 >= min_len]


def even(y):
    rms = np.sqrt(np.mean(y ** 2) + 1e-12)
    y = y * (10 ** (-20 / 20) / rms)          # about -20 dBFS, like the other voices
    peak = np.max(np.abs(y))
    if peak > 0.89:
        y = y * (0.89 / peak)                 # never above -1 dBFS
    fade = int(RATE * 0.01)
    y[:fade] *= np.linspace(0, 1, fade); y[-fade:] *= np.linspace(1, 0, fade)
    return y


def save(path, y):
    with wave.open(path, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE)
        w.writeframes((np.clip(y, -1, 1) * 32767).astype(np.int16).tobytes())


def main():
    a = argparse.ArgumentParser()
    a.add_argument('folder'); a.add_argument('--id', required=True); a.add_argument('--gender', required=True)
    a.add_argument('--age', default='adult'); a.add_argument('--role', default='any')
    a.add_argument('--retakes', default=''); a.add_argument('--dry', action='store_true')
    o = a.parse_args()
    lines = json.load(open(os.path.join(ROOT, 'tools/voice/recording_lines.json'), encoding='utf-8'))
    files = sorted(f for f in os.listdir(o.folder) if not f.startswith('.'))
    retakes = {}
    for part in filter(None, o.retakes.split(';')):
        p, nums = part.split(':'); retakes[p.strip().upper()] = {int(n) for n in nums.split(',')}
    dest = os.path.join(ROOT, 'Assets/Resources/Voices/AI', o.id)
    done, problems = 0, []
    with tempfile.TemporaryDirectory() as tmp:
        for i, f in enumerate(files):
            letter = chr(65 + i)
            want = lines[i * PER_PART:(i + 1) * PER_PART]
            if not want:
                problems.append(f'{f}: more files than parts in the script'); continue
            got = pieces(load(os.path.join(o.folder, f), tmp))
            # a retake: the line was said twice; keep the second
            twice = sorted(retakes.get(letter, ()))
            kept, j = [], 0
            for k in range(len(want)):
                if (k + 1) in twice and j + 1 < len(got):
                    j += 1
                kept.append(got[j] if j < len(got) else None); j += 1
            if len(got) != len(want) + len(twice):
                problems.append(f'part {letter} ({f}): {len(got)} pieces, expected {len(want) + len(twice)} '
                                f'(lengths: {", ".join(f"{len(g) / RATE:.1f}" for g in got)}); nothing saved for this part')
                continue
            if not o.dry:
                os.makedirs(dest, exist_ok=True)
                for l, y in zip(want, kept):
                    save(os.path.join(dest, l['key'] + '.wav'), even(y))
            done += len(want)
            print(f'part {letter} ({f}): {len(want)} lines OK')
    if done and not o.dry:
        cp = os.path.join(ROOT, 'Assets/Resources/Voices/AI/cast.json')
        cast = json.load(open(cp, encoding='utf-8'))
        cast['voices'] = [v for v in cast['voices'] if v.get('id') != o.id]
        cast['voices'].append({'id': o.id, 'gender': o.gender, 'age': o.age, 'role': o.role, 'source': 'recorded',
                               'design': 'recorded by a consenting Kinois speaker', 'consent': '', 'approved': False, 'license_ok': False})
        json.dump(cast, open(cp, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print(f'{done} of {len(lines)} lines imported for {o.id}' + (' (dry run)' if o.dry else ''))
    for p in problems:
        print('PROBLEM', p)
    sys.exit(1 if problems else 0)


if __name__ == '__main__':
    main()
