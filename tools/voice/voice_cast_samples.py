"""TOSAKANA Voice Engine: 20 designed AI character voices, one sample line each, for the listening test.

Model: andrjboo/omnivoice-lingala (fine-tune of k2-fsa/OmniVoice). LICENSE: CC-BY-NC 4.0, NON-COMMERCIAL.
These samples are for judging quality only. They never go into a release (see Docs/LICENSES.md and VOICE_PLAN.md).
The voices are DESIGNED from attributes (gender, age, pitch, whisper): no real person's voice is copied.
Emotion: the model has no emotion setting. It comes from the words, the punctuation and the non-verbal tags
([laughter], [sigh], [surprise-ah] ...). That is a known limit, tested here on purpose.
The Lingala lines were written by Claude and are marked "to review by Kinois".
Output: ~/Tosakana_Data/voice_tests/omnivoice_cast/NN_<character>.wav, plus cast.tsv (who, scene, emotion, text,
English) and a timing report.
Usage: python voice_cast_samples.py        (needs ~/Tosakana_Data/voicevenv)
"""
import csv, os, time
import numpy as np
import soundfile as sf
import torch
from omnivoice import OmniVoice

CAST = [  # character, scene, emotion, instruct, line (Lingala + French), English
    ("wewa_driver", "wewa", "excited", "male, young adult, moderate pitch",
     "Wewa! Ozo kende wapi, ndeko? Victoire? Mille cinq cents, tokende!", "Moto-taxi! Where are you going, friend? Victoire? 1,500, let's go!"),
    ("market_customer", "wewa", "frustrated", "female, middle-aged, moderate pitch",
     "Mille cinq cents? Ah non! Nakopesa mille, soki te nakotambola na makolo.", "1,500? Oh no! I'll pay 1,000, or else I'll walk."),
    ("taxi_chargeur", "taxi", "excited", "male, teenager, high pitch",
     "Victoire, Victoire! Rond-point Victoire! Esika moko etikali, bokota noki!", "Victoire! Victoire roundabout! One seat left, get in quick!"),
    ("bus_driver", "bus", "frustrated", "male, elderly, low pitch",
     "Embouteillage oyo ekoki te! Tozali awa banda ngonga mibale, motuka moko te ezo tambola!", "This traffic jam is too much! We've been here two hours, not one car is moving!"),
    ("police_officer", "police", "angry", "male, middle-aged, very low pitch",
     "Monsieur, telema! Pesa ngai permis na assurance. Ozalaki kotambwisa noki mingi.", "Sir, stop! Give me your licence and insurance. You were driving too fast."),
    ("market_vendor", "market", "happy", "female, middle-aged, high pitch",
     "Mama, yaka! Mbisi ya sika, makemba, madesu! Prix ya malamu lelo!", "Mama, come! Fresh fish, plantains, beans! Good prices today!"),
    ("young_woman_friend", "street", "happy", "female, young adult, high pitch",
     "[laughter] Eh ndeko na ngai! Sango nini? Nayebaki te ete okozala awa!", "Hey my friend! What's new? I didn't know you'd be here!"),
    ("grandmother", "street", "fear", "female, elderly, moderate pitch",
     "Nzambe na ngai! Bato wana bazali kobunda... bana, bokende na ndako noki!", "My God! Those people are fighting... children, go home quickly!"),
    ("child", "street", "excited", "female, child, very high pitch",
     "Papa, tala! Motuka ya polisi! Ezali koleka noki mingi!", "Dad, look! A police car! It's going so fast!"),
    ("taxi_driver_jam", "taxi", "angry", "male, young adult, low pitch",
     "Ozali liboma? Otali te que nazali na nzela na ngai? Longwa wana!", "Are you crazy? Don't you see I'm in my lane? Get out of there!"),
    ("radio_presenter", "radio", "happy", "male, middle-aged, moderate pitch",
     "Mbote na bino nyonso, bayoki ya Radio Tosakana! Lelo na Kinshasa molunge makasi, kasi mvula ekoya na mpokwa.", "Hello to all our Radio Tosakana listeners! Today in Kinshasa it's very hot, but rain is coming this evening."),
    ("football_commentator", "radio", "excited", "male, young adult, high pitch",
     "Abeti... abeti... but! But! Ba Léopards bazali na liboso! Kinshasa mobimba ezali kobina!", "He shoots... he shoots... goal! Goal! The Leopards are ahead! All of Kinshasa is dancing!"),
    ("ad_announcer", "radio", "happy", "female, young adult, moderate pitch",
     "Na KIN MOBILE, solola na baninga na yo mokolo mobimba, na mille francs kaka!", "With KIN MOBILE (made-up brand), talk with your friends all day for just 1,000 francs!"),
    ("church_mother", "church", "calm", "female, elderly, low pitch",
     "Bandeko, tosambela. Nzambe apambola Kinshasa mpe bato na yango nyonso.", "Brothers and sisters, let us pray. God bless Kinshasa and all its people."),
    ("tired_worker", "street", "frustrated", "male, middle-aged, low pitch",
     "[sigh] Courant ekati lisusu! Ndenge nini tokosala mosala na molunge oyo?", "The power is cut again! How are we supposed to work in this heat?"),
    ("car_wash_boy", "street", "friendly", "male, teenager, moderate pitch",
     "Boss, ozali na mbongo moke? Nakosukola motuka na yo, eloko te!", "Boss, got a little money? I'll wash your car, no problem!"),
    ("scared_young_man", "street", "fear", "male, young adult, very high pitch",
     "[surprise-ah] Bapolisi bazali koya! Tokima, tokima! Soki bakangi biso, likambo monene!", "The police are coming! Run, run! If they catch us, big trouble!"),
    ("angry_girlfriend", "story", "angry", "female, young adult, low pitch",
     "Okomi tango nini? Nazelaki yo ngonga mibale! Ozali kosakana na ngai?", "What time is it now? I waited two hours for you! Are you playing with me?"),
    ("old_mentor", "story", "serious", "male, elderly, very low pitch",
     "Mwana na ngai, Kinshasa ezali mboka ya makambo. Soki olingi kolonga, sala mosala na motema.", "My child, Kinshasa is a city of trouble. If you want to succeed, work with all your heart."),
    ("whispering_fixer", "story", "tense", "male, middle-aged, low pitch, whisper",
     "Yoka malamu... mbongo ezali na kati ya sakosi. Moto moko te asengeli koyeba.", "Listen carefully... the money is in the bag. Nobody must know."),
]

def main():
    out = os.path.expanduser("~/Tosakana_Data/voice_tests/omnivoice_cast"); os.makedirs(out, exist_ok=True)
    dev = "mps" if torch.backends.mps.is_available() else "cpu"
    t0 = time.time()
    model = OmniVoice.from_pretrained("andrjboo/omnivoice-lingala", device_map=dev, dtype=torch.float32)
    print(f"model loaded in {time.time() - t0:.0f} s on {dev}")
    rows, total_audio, total_time = [], 0.0, 0.0
    for i, (who, scene, emo, instruct, text, en) in enumerate(CAST, 1):
        torch.manual_seed(1000 + i)
        t = time.time()
        audio = model.generate(text=text, language="ln", instruct=instruct)
        dt = time.time() - t
        w = audio[0].float().cpu().numpy() if hasattr(audio[0], "cpu") else np.asarray(audio[0])
        w = w / max(1e-6, float(np.abs(w).max())) * 0.9
        name = f"{i:02d}_{who}.wav"
        sf.write(os.path.join(out, name), w, 24000)
        secs = len(w) / 24000; total_audio += secs; total_time += dt
        rows.append([name, who, scene, emo, instruct, text, en, f"{secs:.1f}", f"{dt:.1f}"])
        print(f"{name}: {secs:.1f} s of speech in {dt:.1f} s")
    with open(os.path.join(out, "cast.tsv"), "w", newline="", encoding="utf-8") as f:
        wr = csv.writer(f, delimiter="\t")
        wr.writerow(["file", "character", "scene", "emotion", "voice design", "line (Lingala + French)", "English", "seconds", "made in s"])
        wr.writerows(rows)
    print(f"20 voices: {total_audio:.0f} s of speech made in {total_time:.0f} s ({total_time / max(1, total_audio):.2f} s per second of speech) -> {out}")

if __name__ == "__main__":
    main()
