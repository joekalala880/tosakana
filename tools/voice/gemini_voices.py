"""TOSAKANA voices with Google Gemini 3.8 Flash TTS (lists Lingala; made once, offline: the game never goes online for speech).

  python3 gemini_voices.py samples <out folder> [sample_conversations.json | story_scenes.json]     one designed voice per character, one .m4a per conversation
  python3 gemini_voices.py scenes  <out folder> [the same]     the same with a whole exchange per request: about a third of the requests
  python3 gemini_voices.py game    <out folder> [--make]       one file per line and voice, named as the game wants them (without --make: only the plan)
  python3 gemini_voices.py cost                     what the samples and the whole game would cost
The key is read from the Mac's Keychain (service "tosakana-gemini") or $GEMINI_API_KEY. It is never printed or written to a file.
Only the standard library is used. voices.json keeps the id of each designed voice, so a character sounds the same for ever.
"""
import base64, json, os, re, ssl, subprocess, sys, time, urllib.error, urllib.request, wave, array

API = "https://generativelanguage.googleapis.com/v1beta"
MODEL = "gemini-3.8-flash-tts"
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
            with urllib.request.urlopen(req, timeout=120, context=CERTS) as r: return json.load(r)
        except urllib.error.HTTPError as e:
            msg = e.read().decode(errors="replace").replace(req.get_header("X-goog-api-key"), "[key]")[:900]
            if e.code == 429 and re.search("per ?day", msg, re.I): sys.exit("Today's free quota is used up; everything made so far is kept. Run the same command again tomorrow (Google resets it at midnight Pacific time).")
            if e.code in (429, 500, 503) and n < tries - 1:
                wait = re.search(r"retry in ([\d.]+)s", msg); s = min(65, float(wait.group(1)) + 1 if wait else 5 * 2 ** n)
                print(f"  busy ({e.code}), waiting {s:.0f} s", flush=True); time.sleep(s); continue
            raise RuntimeError(f"Gemini said {e.code}: {msg}")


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


def cost():
    for name, lines in (("7 sample conversations", 33), ("3,500 lines (the V20 plan)", 3500), ("10,000 lines", 10000)):
        s = lines * 4.0
        print(f"{name}: {s / 60:.0f} min of speech, ${s * 25 * 9 / 1e6:.2f} until 31 Dec 2026, ${s * 25 * 18 / 1e6:.2f} from 1 Jan 2027, {s * 32000 / 8 / 1e6:.0f} MB in the game at 32 kbit/s")


if __name__ == "__main__":
    if sys.argv[1:2] == ["samples"]: samples(os.path.expanduser(sys.argv[2]), *sys.argv[3:4])
    elif sys.argv[1:2] == ["scenes"]: scenes(os.path.expanduser(sys.argv[2]), *sys.argv[3:4])
    elif sys.argv[1:2] == ["game"]: game(os.path.expanduser(sys.argv[2]), "--make" in sys.argv)
    else: cost()
