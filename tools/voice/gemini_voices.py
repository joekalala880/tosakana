"""TOSAKANA voices with Google Gemini 3.8 Flash TTS (lists Lingala; made once, offline: the game never goes online for speech).

  python3 gemini_voices.py samples <out folder> [sample_conversations.json | story_scenes.json]     one designed voice per character, one .m4a per conversation
  python3 gemini_voices.py scenes  <out folder> [the same]     the same with a whole exchange per request: about a third of the requests
  python3 gemini_voices.py game    <out folder> [--make]       one file per line and voice, named as the game wants them (without --make: only the plan)
  python3 gemini_voices.py batch   <out folder> [requests]     the same files, about 12 lines per request, cut apart here (fits the free tier)
  python3 gemini_voices.py check   <out folder>                a second model listens and writes down what it hears (free tier)
  python3 gemini_voices.py story   <out folder> <listen folder>  the three missions as recordings to judge, from the finished files
  python3 gemini_voices.py cost                     what the samples and the whole game would cost
The key is read from the Mac's Keychain (service "tosakana-gemini") or $GEMINI_API_KEY. It is never printed or written to a file.
Only the standard library is used. voices.json keeps the id of each designed voice, so a character sounds the same for ever.
"""
import base64, json, os, re, ssl, subprocess, sys, time, urllib.error, urllib.request, wave, array

API = "https://generativelanguage.googleapis.com/v1beta"
MODEL = os.environ.get("GEMINI_TTS", "gemini-3.8-flash-tts")
HERE = os.path.dirname(os.path.abspath(__file__))
STORE = os.path.expanduser("~/Tosakana_Data/voice_gemini"); IDS = STORE + "/voices.json"
TAGS = {"[laughter]": "<laugh>", "[sigh]": "<sigh>"}
RATE = 24000
CERTS = ssl.create_default_context(cafile="/etc/ssl/cert.pem" if os.path.exists("/etc/ssl/cert.pem") else None)   # (python.org's Python does not find the Mac's certificates by itself)


def key():
    k = os.environ.get("GEMINI_API_KEY")
    if not k:
        r = subprocess.run(["security", "find-generic-password", "-s", "tosakana-gemini", "-w"], capture_output=True, text=True)
        k = r.stdout.strip()
    if not k: sys.exit("No key yet. In Terminal:  security add-generic-password -U -a tosakana -s tosakana-gemini -w   (then paste the key; it stays hidden)")
    if len(k) < 30 or not re.fullmatch(r"[A-Za-z0-9._\-]+", k):     # (a password typed by mistake must never be sent anywhere)
        sys.exit(f"What is saved is not a Google key ({len(k)} characters; a key has 39 or more). Nothing was sent. Please save the key again.")
    return k


def call(path, body, tries=6):
    req = urllib.request.Request(API + path, json.dumps(body).encode(), {"Content-Type": "application/json", "x-goog-api-key": key()})
    for n in range(tries):
        try:
            with urllib.request.urlopen(req, timeout=300, context=CERTS) as r: return json.load(r)
        except urllib.error.HTTPError as e:
            msg = e.read().decode(errors="replace").replace(req.get_header("X-goog-api-key"), "[key]")[:900]
            if e.code == 429 and re.search("per ?day", msg, re.I): sys.exit("Today's free quota is used up; everything made so far is kept. Run the same command again tomorrow (Google resets it at midnight Pacific time).")
            if e.code in (429, 500, 503) and n < tries - 1:
                wait = re.search(r"retry in ([\d.]+)s", msg); s = min(65, float(wait.group(1)) + 1 if wait else 5 * 2 ** n)
                print(f"  busy ({e.code}), waiting {s:.0f} s", flush=True); time.sleep(s); continue
            raise RuntimeError(f"Gemini said {e.code}: {msg}")
        except (TimeoutError, urllib.error.URLError):
            if n >= 2: raise RuntimeError("Google did not answer three times: try again later") from None
            print("  no answer, once more", flush=True); time.sleep(10)


def find_audio(o):
    """the base64 audio, wherever it sits in the answer"""
    if isinstance(o, dict):
        if isinstance(o.get("data"), str) and len(o["data"]) > 1000: return o["data"]
        o = list(o.values())
    if isinstance(o, list):
        for x in o:
            a = find_audio(x)
            if a: return a
    return None


def pcm(b64):
    raw = base64.b64decode(b64)
    if raw[:4] == b"RIFF":
        import io
        with wave.open(io.BytesIO(raw)) as w: raw = w.readframes(w.getnframes())
    a = array.array("h"); a.frombytes(raw[:len(raw) // 2 * 2]); return a


def even(a, target=0.09):
    """the same loudness for every voice, no clipping"""
    if not a: return a
    rms = (sum(x * x for x in a) / len(a)) ** 0.5 / 32768 or 1e-6; g = target / rms
    return array.array("h", (max(-31800, min(31800, int(x * g))) for x in a))


def save(path, a):
    with wave.open(path, "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE); w.writeframes(a.tobytes())


def voice(name, who):
    os.makedirs(STORE, exist_ok=True); ids = json.load(open(IDS)) if os.path.exists(IDS) else {}
    if name in ids: return ids[name]
    desc = (f"{who['gender']} voice, {who['age']} years old: {who['who']}. {'Way of speaking: ' + who['accent'] + '. ' if who.get('accent') else ''}Lives in Kinshasa, Congo. Speaks everyday Kinshasa Lingala "
            "mixed with French, with a natural Congolese (Kinois) accent, never a European French or American accent. Sounds like a real person in the street, not an announcer.")
    err = None
    for code in ("ln-CD", "ln", "fr-CD", None):      # (the page does not state Lingala's code)
        v = {"model": MODEL, "type": "prompted", "display_name": "TOSAKANA " + name, "gender": who["gender"], "prompted": {"input": desc}}
        if code: v["language_code"] = code
        try: r = call("/voices", {"store": True, "voice": v})
        except RuntimeError as e:
            err = e
            if " 400" in str(e): continue
            raise
        vid = r.get("id") or r.get("voice", {}).get("id")
        ids[name] = vid; json.dump(ids, open(IDS, "w"), indent=1); print(f"designed {name}: {vid} (language {code})", flush=True); return vid
    raise err


def say(text, style, vid):
    for a, b in TAGS.items(): text = text.replace(a, b)
    r = call("/interactions", {"model": MODEL, "input": [{"type": "user_input", "content": [{"type": "text", "text": text,
             "annotations": [{"type": "speech_metadata", "style": style + "; natural street conversation in Kinshasa"}]}]}],
             "response_format": {"type": "audio"}, "generation_config": {"speech_config": [{"voice": vid}]}})
    b = find_audio(r)
    if not b: raise RuntimeError("no audio in the answer: " + json.dumps(r)[:400])
    return even(pcm(b))


def parts(lines):
    """cut a conversation where a third person would come in: one request can hold two speakers"""
    out = [[]]
    for l in lines:
        if len({x[0] for x in out[-1]} | {l[0]}) > 2: out.append([])
        out[-1].append(l)
    return out


def talk(lines, cast):
    """one request for a whole exchange: sounds more like people answering each other, and uses the free daily limit well"""
    who = list(dict.fromkeys(l[0] for l in lines)); turns = []
    if len(who) == 1 and len(lines) == 1: return say(lines[0][2], lines[0][1], voice(who[0], cast[who[0]]))
    for w, style, text, en in lines:
        for a, b in TAGS.items(): text = text.replace(a, b)
        turns.append({"type": "text", "text": text, "annotations": [{"type": "speech_metadata", "speaker": w, "style": style + "; natural street conversation in Kinshasa"}]})
    sp = {"speakers": [{"speaker": w, "voice": voice(w, cast[w])} for w in who]} if len(who) == 2 else [{"voice": voice(who[0], cast[who[0]])}]
    if len(who) == 1:
        for t in turns: del t["annotations"][0]["speaker"]
    r = call("/interactions", {"model": MODEL, "input": [{"type": "user_input", "content": turns}], "response_format": {"type": "audio"}, "generation_config": {"speech_config": sp}})
    b = find_audio(r)
    if not b: raise RuntimeError("no audio in the answer: " + json.dumps(r)[:400])
    return even(pcm(b))


def scenes(out, script="sample_conversations.json"):
    """like samples, but a whole exchange per request (for listening; the game itself needs one file per line)"""
    d = json.load(open(os.path.join(HERE, script), encoding="utf-8")); os.makedirs(out + "/lines", exist_ok=True)
    for c in d["conversations"]:
        m = f"{out}/{c['id']}.m4a"
        if os.path.exists(m): continue
        track = array.array("h")
        for i, ls in enumerate(parts(c["lines"])):
            p = f"{out}/lines/{c['id']}__part{i + 1}.wav"
            if os.path.exists(p):
                with wave.open(p) as w: a = array.array("h"); a.frombytes(w.readframes(w.getnframes()))
            else: a = talk(ls, d["cast"]); save(p, a)
            track.extend(a); track.extend(array.array("h", bytes(int(RATE * 0.28) * 2)))
        w = m[:-4] + ".wav"; save(w, track); subprocess.run(["afconvert", "-f", "m4af", "-d", "aac", "-b", "64000", w, m], check=True); os.remove(w)
        print(f"{c['id']}: {len(track) / RATE:.1f} s", flush=True)


def samples(out, script="sample_conversations.json"):
    d = json.load(open(os.path.join(HERE, script), encoding="utf-8")); os.makedirs(out + "/lines", exist_ok=True); total = 0.0
    for c in d["conversations"]:
        track = array.array("h")
        for i, (who, style, text, en) in enumerate(c["lines"]):
            p = f"{out}/lines/{c['id']}__{i + 1}_{who.replace(' ', '_')}.wav"
            if os.path.exists(p):                        # (already made: a stopped run goes on where it was, and nothing is paid twice)
                with wave.open(p) as w: a = array.array("h"); a.frombytes(w.readframes(w.getnframes()))
            else: a = say(text, style, voice(who, d["cast"][who])); save(p, a)
            track.extend(a); track.extend(array.array("h", bytes(int(RATE * 0.28) * 2))); total += len(a) / RATE
        w = f"{out}/{c['id']}.wav"; save(w, track)
        subprocess.run(["afconvert", "-f", "m4af", "-d", "aac", "-b", "64000", w, w[:-4] + ".m4a"], check=True); os.remove(w)
        print(f"{c['id']}: {len(track) / RATE:.1f} s", flush=True)
    print(f"done: {total:.0f} s of speech; at the paid price of 2027 that is ${total * 25 * 18 / 1e6:.3f}")


def line_key(t):
    """the file name of a line: the same rule as Lingala.Line.Key in the game"""
    t = t.lower().replace("ï", "i").replace("é", "e").replace("è", "e")
    return re.sub(r"[^a-z0-9]+", "_", t).strip("_")


def game_lines():
    """every (voice id, designed voice, line key, style, text) the game needs"""
    import csv
    g = json.load(open(HERE + "/game_voices.json", encoding="utf-8")); todo = {}
    for row in csv.DictReader(open(HERE + "/dialogue_table.tsv", encoding="utf-8"), delimiter="\t"):
        if row["group"] in g["skip_groups"]: continue       # (button labels, and prices that need the name of a place)
        want = {"NARRATOR"} if row["group"] in g["narrator_groups"] else set(re.split(r"[,/ ]+", row["speakers"]))
        for v in g["voices"]:
            if want & set(v["speaks"]) or row["group"] in v.get("also", []): todo[(v["id"], row["key"])] = (v["designed"], g["styles"][row["group"]], row["lingala"])
    ids = {v["designed"]: v["id"] for v in g["voices"]}
    names = re.search(r"CommuneNames\s*=\s*\{(.*?)\}", open(HERE + "/../../Assets/Scripts/Lingala.cs", encoding="utf-8").read(), re.S)
    for n in re.findall(r'"([^"]+)"', names[1]):          # "Bokomi malamu na Bandal!": one for each commune
        t = f"Bokomi malamu na {n}!"
        for v in g["voices"]:
            if "NARRATOR" in v["speaks"]: todo[(v["id"], line_key(t))] = (v["designed"], g["styles"]["Welcome"], t)
    for c in json.load(open(HERE + "/story_scenes.json", encoding="utf-8"))["conversations"]:
        for who, style, text, en in c["lines"]: todo[(ids[who], line_key(text))] = (who, style, text)
    return todo


def game(out, make=False):
    todo = game_lines(); cast = {}
    for f in ("sample_conversations.json", "story_scenes.json"): cast.update(json.load(open(os.path.join(HERE, f), encoding="utf-8"))["cast"])
    path = lambda k: f"{out}/{k[0]}/{k[1]}.wav"
    left = [k for k in todo if not os.path.exists(path(k))]; words = sum(len(todo[k][2].split()) for k in left); s = words / 2.2 + 0.6 * len(left)
    n = {}
    for k in todo: n[k[0]] = n.get(k[0], 0) + 1
    print(f"{len(todo)} files for {len(n)} voices: " + ", ".join(f"{a} {b}" for a, b in n.items()))
    print(f"{len(left)} still to make, about {s / 60:.0f} min of speech: ${s * 25 * 9 / 1e6:.2f} until 31 Dec 2026, ${s * 25 * 18 / 1e6:.2f} from 1 Jan 2027; about {s * 32000 / 8 / 1e6:.1f} MB in the game")
    if not make: print("(plan only; add --make to make them)"); return
    for k in left:
        who, style, text = todo[k]; a = say(text, style, voice(who, cast[who])); os.makedirs(f"{out}/{k[0]}", exist_ok=True); save(path(k), a)
    print("all made")


def loudness(a, hop=480):
    """how loud each 20 ms is"""
    return [(sum(x * x for x in a[i:i + hop]) / hop) ** 0.5 / 32768 for i in range(0, len(a) - hop, hop)]


def shorter(a, quiet, most=30, keep=22):
    """no silence longer than 0.6 s inside a line (0.44 s is left): the pause tags sometimes stretch a line's own pauses"""
    e = loudness(a); out = array.array("h"); i = 0; n = len(e)
    while i < n:
        j = i
        while j < n and e[j] < quiet: j += 1
        if j - i > most: out.extend(a[i * 480:(i + keep // 2) * 480]); out.extend(a[(j - keep // 2) * 480:j * 480]); i = j
        else: j = max(j, i + 1); out.extend(a[i * 480:j * 480]); i = j
    out.extend(a[n * 480:]); return out


def story(out, to, script="story_scenes.json"):
    """the scenes of a script (the three missions, or street_scenes.json) as recordings to listen to, from the finished files"""
    ids = {v["designed"]: v["id"] for v in json.load(open(HERE + "/game_voices.json", encoding="utf-8"))["voices"]}; os.makedirs(to, exist_ok=True)
    for c in json.load(open(HERE + "/" + script, encoding="utf-8"))["conversations"]:
        t = array.array("h"); missing = 0
        for who, style, text, en in c["lines"]:
            p = f"{out}/{ids[who]}/{line_key(text)}.wav"
            if not os.path.exists(p): missing += 1; continue
            with wave.open(p) as w: t.frombytes(w.readframes(w.getnframes()))
            t.extend(array.array("h", bytes(int(RATE * 0.45) * 2)))
        if missing: print(f"{c['id']}: {missing} lines still missing"); continue
        w = f"{to}/{c['id']}.wav"; save(w, t); subprocess.run(["afconvert", "-f", "m4af", "-d", "aac", "-b", "64000", w, w[:-4] + ".m4a"], check=True); os.remove(w); print(f"{c['id']}: {len(t) / RATE:.0f} s")


def recut(out):
    """cut the kept recordings again (after a change to cut), without asking Google for anything"""
    import glob
    todo = game_lines()
    for f in sorted(glob.glob(out + "/_raw/*.wav")):
        with wave.open(f) as w: a = array.array("h"); a.frombytes(w.readframes(w.getnframes()))
        ks = [tuple(k) for k in json.load(open(f[:-4] + ".json"))]; done, doubt = cut(a, [todo[k[:2]][2] for k in ks]); print(os.path.basename(f)[:-4], doubt or "cut cleanly")
        for k, piece in zip(ks, done or []):
            if not doubt and len(k) == 2: os.makedirs(f"{out}/{k[0]}", exist_ok=True); save(f"{out}/{k[0]}/{k[1]}.wav", piece)


def cut(a, texts):
    """One recording with several lines in it -> one piece per line. The pauses Google makes between lines vary, so each cut goes
    where the speaking time (silence not counted) fits the length of the texts, and rather through a long pause. Returns
    (pieces, doubt). The listening check then decides whether every piece has the right words."""
    import math
    e = loudness(a); top = sorted(e)[int(len(e) * 0.95)]; quiet = max(0.004, top * 0.07); n = len(texts)
    loud = [k for k, x in enumerate(e) if x >= quiet]
    if not loud: return None, "silence"
    gaps = [(x, y) for x, y in zip(loud, loud[1:]) if y - x > 12]; G = len(gaps)
    if G < n - 1: return None, f"only {G} pauses for {n} lines"
    size = [len(plain(t)) + 3.0 for t in texts]; said = [0]
    for x in e: said.append(said[-1] + (x >= quiet))
    per = said[-1] / sum(size); slow = n >= 4 and per * 0.02 > 0.08      # (normal: 0.04-0.07 s a letter; more: words were added or said twice)
    start = [loud[0]] + [y for _, y in gaps]; end = [x for x, _ in gaps] + [loud[-1]]; INF = 1e9
    price = lambda k, i, j: 6 * math.log(max(1, said[end[j] + 1] - said[start[i]]) / (size[k] * per)) ** 2
    reward = lambda j: 1.2 * math.log((gaps[j][1] - gaps[j][0]) / 25) if j < G else 0      # (0.5 s: nothing; longer: better)
    best = [[INF] * (G + 1) for _ in range(n)]; frm = [[0] * (G + 1) for _ in range(n)]
    for j in range(G + 1): best[0][j] = price(0, 0, j) - reward(j)
    for k in range(1, n):
        for j in range(k, G + 1):
            for q in range(k - 1, j):
                c = best[k - 1][q] + price(k, q + 1, j) - reward(j)
                if c < best[k][j]: best[k][j], frm[k][j] = c, q
    j, ends = G, []
    for k in range(n - 1, -1, -1): ends.append(j); j = frm[k][j]
    ends.reverse(); out, doubt, i = [], [], 0
    for k, j in enumerate(ends):
        x, y = start[i], end[j]; ratio = (said[y + 1] - said[x]) / (size[k] * per); i = j + 1
        if not 0.5 < ratio < 1.9: doubt.append(f"line {k + 1} is {ratio:.1f} times the usual length")
        piece = a[max(0, (x - 3) * 480):min(len(a), (y + 6) * 480)]; f = min(240, len(piece) // 4)
        for z in range(f): piece[z] = piece[z] * z // f; piece[-1 - z] = piece[-1 - z] * z // f
        out.append(even(shorter(piece, quiet)))
    if slow: doubt.append(f"{per * 0.02:.2f} s a letter: extra words")
    return out, "; ".join(doubt)


def batch(out, limit=99, size=12, only=None):
    """All the game's lines, many per request: the free tier counts requests, not lines. Story voices first. Stops cleanly at the
    daily limit and goes on where it was. Doubtful cuts go to <out>/_doubt with the whole recording, never into the finished folder."""
    todo = game_lines(); cast = {}; made = 0
    for f in ("sample_conversations.json", "story_scenes.json"): cast.update(json.load(open(os.path.join(HERE, f), encoding="utf-8"))["cast"])
    story = {line_key(l[2]) for c in json.load(open(HERE + "/story_scenes.json", encoding="utf-8"))["conversations"] for l in c["lines"]}
    os.makedirs(out + "/_raw", exist_ok=True); os.makedirs(out + "/_doubt", exist_ok=True); log = out + "/made.tsv"
    left = [k for k in todo if not os.path.exists(f"{out}/{k[0]}/{k[1]}.wav") and (only is None or k[0] == only)]
    left.sort(key=lambda k: (k[1] not in story, k[0]))
    groups = []
    for part in (True, False):
        by = {}
        for k in left:
            if (k[1] in story) == part: by.setdefault(k[0], []).append(k)
        for v in by.values(): n = max(1, -(-len(v) // size)); groups += [v[i::n] for i in range(n)]
    print(f"{len(left)} files to make in {len(groups)} requests", flush=True)
    for ks in groups[:limit]:
        if sum(len(plain(todo[k][2])) for k in ks) / len(ks) < 12:      # (only tiny shouts: the voice starts to invent words; two longer finished lines go in front, and their new copies are thrown away)
            done = sorted((k for k in todo if k[0] == ks[0][0] and k not in ks and os.path.exists(f"{out}/{k[0]}/{k[1]}.wav")), key=lambda k: -len(todo[k][2]))[:2]
            ks = done + ks; extra = set(done)
        else: extra = set()
        who = todo[ks[0]][0]; vid = voice(who, cast[who]); texts = [todo[k][2] for k in ks]
        turns = [{"type": "text", "text": t + " <long pause>" * 3, "annotations": [{"type": "speech_metadata", "style": todo[k][1] + "; one separate line, said once, only these words, natural Kinshasa street speech"}]} for k, t in zip(ks, texts)]
        r = call("/interactions", {"model": MODEL, "input": [{"type": "user_input", "content": turns}], "response_format": {"type": "audio"}, "generation_config": {"speech_config": [{"voice": vid}]}})
        b = find_audio(r)
        if not b: raise RuntimeError("no audio in the answer: " + json.dumps(r)[:400])
        a = pcm(b); made += 1; name = f"{ks[-1][0]}__{ks[len(extra)][1]}__{len(ks)}"; save(f"{out}/_raw/{name}.wav", a); json.dump([list(k) + ["extra"] * (k in extra) for k in ks], open(f"{out}/_raw/{name}.json", "w"))
        done, doubt = cut(a, texts)
        place = f"{out}/_doubt/{name}" if doubt else None
        for k, piece in zip(ks, done or []):
            if k in extra: continue
            d = place or f"{out}/{k[0]}"; os.makedirs(d, exist_ok=True); save(f"{d}/{k[1]}.wav", piece)
        with open(log, "a") as f: f.write(f"{time.strftime('%Y-%m-%d %H:%M')}\t{MODEL}\t{os.environ.get('VOICE_TIER', 'free tier')}\t{vid}\t{name}\t{len(ks)} lines\t{doubt or 'ok'}\n")
        print(f"{name}: {len(a) / RATE:.0f} s, {doubt or 'cut cleanly'}", flush=True)
    print(f"{made} requests made")


def plain(t):
    import unicodedata
    t = unicodedata.normalize("NFD", re.sub(r"<[^>]*>|\[[^]]*\]", "", t.lower())); return re.sub(r"[^a-z0-9]", "", t)


def check(out, per=20, ears="gemini-3.8-flash"):
    """Another model listens to every finished file without being told the text, and writes what it hears. heard.tsv has the
    likeness (1 = the same letters). A low number means: listen to it yourself. It says nothing about the accent."""
    import difflib
    todo = game_lines(); log = out + "/heard.tsv"; old = {}
    if os.path.exists(log):
        for l in open(log, encoding="utf-8"): c = l.rstrip("\n").split("\t"); old[c[0]] = c
    have = [k for k in todo if os.path.exists(f"{out}/{k[0]}/{k[1]}.wav")]
    stamp = lambda k: str(int(os.path.getmtime(f"{out}/{k[0]}/{k[1]}.wav")))
    new = [k for k in have if old.get("/".join(k), [""] * 5)[4] != stamp(k)]
    for at in range(0, len(new), per):
        ks = new[at:at + per]; parts = [{"text": f"{len(ks)} short recordings follow, each after its number. People from Kinshasa speak Lingala mixed with French. Write down exactly what you hear in each one, word for word, even if it makes no sense; do not correct or translate. Answer with a JSON list of {len(ks)} strings."}]
        for i, k in enumerate(ks):
            parts += [{"text": f"{i + 1}:"}, {"inlineData": {"mimeType": "audio/wav", "data": base64.b64encode(open(f"{out}/{k[0]}/{k[1]}.wav", "rb").read()).decode()}}]
        r = call(f"/models/{ears}:generateContent", {"contents": [{"parts": parts}], "generationConfig": {"responseMimeType": "application/json", "temperature": 0}})
        heard = json.loads("".join(p.get("text", "") for p in r["candidates"][0]["content"]["parts"]))
        if len(heard) != len(ks): print(f"  answered {len(heard)} for {len(ks)}: skipped"); continue
        for k, h in zip(ks, heard):
            like = difflib.SequenceMatcher(None, plain(todo[k][2]), plain(str(h))).ratio()
            old["/".join(k)] = ["/".join(k), f"{like:.2f}", todo[k][2], " ".join(str(h).split()), stamp(k)]
            if like < 0.6: os.makedirs(out + "/_doubt", exist_ok=True); os.replace(f"{out}/{k[0]}/{k[1]}.wav", f"{out}/_doubt/{k[0]}__{k[1]}.wav")   # (wrong words: made again next time)
        with open(log, "w", encoding="utf-8") as f: f.writelines("\t".join(c) + "\n" for c in sorted(old.values(), key=lambda c: c[1]))
    low = [c for c in old.values() if float(c[1]) < 0.75]
    print(f"{len(have)} of {len(todo)} files made, {len(old)} listened to, {len(low)} to look at" + "".join(f"\n  {c[1]} {c[0]}: {c[2]}  ->  {c[3]}" for c in sorted(low, key=lambda c: c[1])[:40]))


def pack(out, to):
    """All finished voices laid out the way the game loads them: <to>/<voice id>/<line>.wav and cast.json. Refuses while files are
    missing, or when made.tsv has anything but "paid tier" (make the paid files in a new folder, with VOICE_TIER="paid tier"). approved and license_ok are always written as false: only a person turns them on, after the user's yes and the licence check."""
    import shutil
    todo = game_lines(); g = json.load(open(HERE + "/game_voices.json", encoding="utf-8")); gone = [k for k in todo if not os.path.exists(f"{out}/{k[0]}/{k[1]}.wav")]
    if gone: print(f"{len(gone)} of {len(todo)} files are still missing: nothing packed"); return
    log = open(out + "/made.tsv", encoding="utf-8").read() if os.path.exists(out + "/made.tsv") else ""
    if not log or any("\tpaid tier\t" not in l for l in log.splitlines()):      # (Docs/AI_VOICE_LICENSING.md: free-tier files are only for judging)
        print("made.tsv does not say that every file was made on the paid tier: nothing packed"); return
    for k in todo: os.makedirs(f"{to}/{k[0]}", exist_ok=True); shutil.copyfile(f"{out}/{k[0]}/{k[1]}.wav", f"{to}/{k[0]}/{k[1]}.wav")
    cast = [{"id": v["id"], "gender": v["gender"], "age": v["age"], "role": (v.get("speaks") or [""])[0], "speaks": v.get("speaks", []), "character": v.get("character", ""), "approved": False, "license_ok": False} for v in g["voices"]]
    json.dump({"note": "A voice is used in the game only when approved (the user's yes) AND license_ok (commercial rights confirmed, Docs/AI_VOICE_LICENSING.md).", "voices": cast}, open(f"{to}/cast.json", "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    print(f"{len(todo)} files and {len(cast)} voices packed, all switched off")


def cost():
    for name, lines in (("7 sample conversations", 33), ("3,500 lines (the V20 plan)", 3500), ("10,000 lines", 10000)):
        s = lines * 4.0
        print(f"{name}: {s / 60:.0f} min of speech, ${s * 25 * 9 / 1e6:.2f} until 31 Dec 2026, ${s * 25 * 18 / 1e6:.2f} from 1 Jan 2027, {s * 32000 / 8 / 1e6:.0f} MB in the game at 32 kbit/s")


if __name__ == "__main__":
    if sys.argv[1:2] == ["samples"]: samples(os.path.expanduser(sys.argv[2]), *sys.argv[3:4])
    elif sys.argv[1:2] == ["scenes"]: scenes(os.path.expanduser(sys.argv[2]), *sys.argv[3:4])
    elif sys.argv[1:2] == ["game"]: game(os.path.expanduser(sys.argv[2]), "--make" in sys.argv)
    elif sys.argv[1:2] == ["batch"]: batch(os.path.expanduser(sys.argv[2]), int(sys.argv[3]) if len(sys.argv) > 3 else 99)
    elif sys.argv[1:2] == ["story"]: story(os.path.expanduser(sys.argv[2]), os.path.expanduser(sys.argv[3]), *sys.argv[4:5])
    elif sys.argv[1:2] == ["recut"]: recut(os.path.expanduser(sys.argv[2]))
    elif sys.argv[1:2] == ["pack"]: pack(os.path.expanduser(sys.argv[2]), os.path.expanduser(sys.argv[3]))
    elif sys.argv[1:2] == ["check"]: check(os.path.expanduser(sys.argv[2]))
    else: cost()
