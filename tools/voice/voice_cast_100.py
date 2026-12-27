"""TOSAKANA Voice Engine: 80 more designed AI voices (21-100), one line each, for the listening test. With the first 20
(voice_cast_samples.py) that makes 100 distinct evaluation voices.

Model: andrjboo/omnivoice-lingala. LICENSE CC-BY-NC 4.0: NON-COMMERCIAL. Evaluation only, never in a release, kept in a folder
named NON_COMMERCIAL (Docs/AI_VOICE_LICENSING.md). The point: learn which voice types, ages and emotions work in AI Lingala,
so the commercial voices (consented Kinois speakers + a commercially clean model) can be cast the same way.

How the voices differ: each is DESIGNED from attributes (gender, age, pitch, whisper) and a different random seed, which draws a
different speaker within those attributes. No pitch shifting, no copying of a real person.
Emotion: the model has no emotion setting. It comes from the words, punctuation and the tags [laughter] and [sigh].
The lines were written by Claude and are marked "to review by Kinois". No real brands; "KIN MOBILE" etc. are made up.

Usage: voicevenv/bin/python -I voice_cast_100.py      Output: ~/Tosakana_Data/voice_tests/omnivoice_cast_100/NNN_<character>.wav + cast.tsv
"""
import csv, os, sys, time
import numpy as np
import soundfile as sf

M, F = "male", "female"
CH, TE, YA, MA, EL = "child", "teenager", "young adult", "middle-aged", "elderly"
VL, LO, MO, HI, VH = "very low pitch", "low pitch", "moderate pitch", "high pitch", "very high pitch"

# number, character, group, gender, age, pitch, whisper, emotion, line (Lingala + French), English
CAST = [
    # drivers
    (21, "wewa_driver_teen", "drivers", M, TE, HI, 0, "cheeky", "Mama, wewa! Nakokumisa yo na Matete noki noki, casque ezali!", "Mama, moto-taxi! I'll get you to Matete fast, I have a helmet!"),
    (22, "wewa_driver_veteran", "drivers", M, MA, LO, 0, "calm", "Kanga ngai malamu, ndeko. Nzela ya Limete ezali na mabulu mingi.", "Hold on tight, friend. The Limete road has lots of potholes."),
    (23, "wewa_driver_rain", "drivers", M, YA, MO, 0, "worried", "Mvula ezo ya makasi... tokotelema awa moke, soki te tokokweya.", "The rain is coming hard... we'll stop here a bit, or we'll fall."),
    (24, "taxi_driver_woman", "drivers", F, MA, MO, 0, "confident", "Ozali kokamwa ete mwasi azali kotambwisa taxi? Kota, tokende!", "Surprised a woman drives a taxi? Get in, let's go!"),
    (25, "taxi_driver_old", "drivers", M, EL, LO, 0, "tired", "[sigh] Mibu tuku misato na volant... Kinshasa ebongwani mingi, ndeko.", "Thirty years behind the wheel... Kinshasa has changed a lot, friend."),
    (26, "taxi_driver_hustler", "drivers", M, YA, HI, 0, "fast-talking", "Bombo, bombo, Kintambo magasin! Deux mille, pas de discussion!", "Here, here, Kintambo Magasin! Two thousand, no discussion!"),
    (27, "esprit_driver", "drivers", M, MA, VL, 0, "reckless", "Botika ngai! Esprit de mort ebangaka nzela te, tokokoma liboso ya bango nyonso!", "Leave me be! The esprit de mort fears no road, we'll get there before all of them!"),
    (28, "esprit_driver_young", "drivers", M, YA, LO, 0, "laughing", "[laughter] Frein? Frein ezali kaka mpo na bato babangaka!", "Brakes? Brakes are only for people who are scared!"),
    (29, "bus_driver_woman", "drivers", F, YA, MO, 0, "firm", "Bato nyonso bokota na nsima! Porte ya liboso ezali kaka mpo na kobima.", "Everyone get in at the back! The front door is only for getting out."),
    (30, "truck_driver", "drivers", M, EL, VL, 0, "gruff", "Camion oyo emema sima ya Matadi. Pesa ngai nzela, soki te tokobunda!", "This truck carries cement from Matadi. Give me the road, or we'll fight!"),
    (31, "boss_chauffeur", "drivers", M, MA, MO, 0, "polite", "Patron, motuka ezali prête. Tokokende na bureau to na ndako liboso?", "Boss, the car is ready. Do we go to the office or home first?"),
    (32, "ambulance_driver", "drivers", F, MA, HI, 0, "urgent", "Bolongwa na nzela! Ambulance! Moto azali kokufa na kati!", "Get off the road! Ambulance! Someone is dying inside!"),
    # chargeurs and conductors
    (33, "chargeur_kid", "chargeurs", M, TE, VH, 0, "shouting", "UPN, UPN, UPN! Esika mibale etikali! Bokota, bokota!", "UPN, UPN, UPN! Two seats left! Get in, get in!"),
    (34, "receveur_bus", "chargeurs", M, YA, MO, 0, "impatient", "Mbongo ya transport, bandeko! Mille cinq cents, monnaie ezali te!", "Fare money, everyone! 1,500, there's no change!"),
    (35, "chargeur_woman", "chargeurs", F, YA, HI, 0, "playful", "Mama na bana, yaka! Esika ya malamu na liboso etikali mpo na yo!", "Mama with the kids, come! A nice front seat is left for you!"),
    (36, "receveur_old", "chargeurs", M, EL, MO, 0, "grumbling", "Bilenge ya lelo, bafutaka te, balingaka kaka kosolola!", "Young people today don't pay, they only want to chat!"),
    # police and traffic
    (37, "roulage_officer_woman", "police", F, MA, LO, 0, "stern", "Telema! Pesa ngai mikanda ya motuka. Ceinture ezali wapi?", "Stop! Give me the car papers. Where's your seat belt?"),
    (38, "police_chief", "police", M, EL, VL, 0, "authoritative", "Bato na ngai, bokanga nzela nyonso. Moto moko te abima na quartier oyo!", "My men, block every road. Nobody leaves this neighbourhood!"),
    (39, "police_recruit", "police", M, TE, HI, 0, "nervous", "Chef... chef, nazali kokanga ye? To... to natika ye akende?", "Chief... chief, do I arrest him? Or... or let him go?"),
    (40, "gendarme", "police", M, MA, LO, 0, "threatening", "Ozali koseka? Okoseka lisusu na cachot, ndeko.", "You're laughing? You'll laugh again in the cell, friend."),
    (41, "traffic_warden", "police", M, YA, MO, 0, "whistle-blowing", "Eh eh eh! Lumbu oyo, feu rouge! Otalaki te?", "Hey hey hey! Today, red light! Didn't you look?"),
    (42, "police_radio", "police", F, YA, MO, 0, "radio", "Unité deux, unité deux, motuka moindo ezo kima na boulevard du 30 juin. À vous.", "Unit two, unit two, a black car is fleeing on Boulevard du 30 Juin. Over."),
    # vendors and trades
    (43, "fruit_seller_grandma", "vendors", F, EL, HI, 0, "warm", "Mwana na ngai, mangolo ya sukali! Somba mibale, nakopesa yo moko ofele.", "My child, sweet mangoes! Buy two, I'll give you one free."),
    (44, "credit_seller", "vendors", M, TE, MO, 0, "fast", "Crédit, crédit! Unités ya KIN MOBILE, mille, deux mille! Ozali na besoin?", "Credit, credit! KIN MOBILE units, one thousand, two thousand! Need some?"),
    (45, "shoe_vendor", "vendors", F, YA, LO, 0, "persuasive", "Sapato oyo ewutaki na Paris, ndeko! Tala ndenge ezo ngenga!", "These shoes came from Paris, friend! Look how they shine!"),
    (46, "water_seller", "vendors", F, TE, VH, 0, "singing", "Mai ya malili, mai ya malili! Pio pio, cent francs!", "Cold water, cold water! Ice cold, a hundred francs!"),
    (47, "bread_vendor", "vendors", F, MA, MO, 0, "cheerful", "Mapa ya moto! Mapa ya ntongo, ewuti na four sika oyo!", "Hot bread! Morning bread, straight from the oven!"),
    (48, "fish_market_woman", "vendors", F, MA, LO, 0, "bargaining", "Mbisi oyo ezali ya lelo! Soki olingi te, kende kosomba epai mosusu!", "This fish is from today! If you don't want it, go buy somewhere else!"),
    (49, "pharmacist", "vendors", F, YA, MO, 0, "careful", "Mela kinini oyo mbala misato na mokolo, sima ya kolia. Comprendre?", "Take this pill three times a day, after eating. Understood?"),
    (50, "mechanic", "vendors", M, MA, LO, 0, "diagnosing", "[sigh] Moteur oyo ekufi, ndeko. Ezali kosenga pièce ya sika, ekosala mokolo mobimba.", "This engine is dead, friend. It needs a new part, it'll take all day."),
    (51, "tailor", "vendors", M, EL, MO, 0, "proud", "Costume oyo nakatela yo, ata ba sapeurs bakokamwa!", "The suit I'll cut for you, even the sapeurs will be amazed!"),
    (52, "money_changer", "vendors", F, MA, HI, 0, "whispering", "Dollar, dollar... taux ya malamu lelo, kasi kosolola makasi te.", "Dollars, dollars... good rate today, but don't talk loud.", ),
    # church
    (53, "pastor_preaching", "church", M, MA, LO, 0, "preaching", "Alleluia! Bandeko, Nzambe azali na biso! Bosepela, bobina, bopesa ye lokumu!", "Hallelujah! Brothers and sisters, God is with us! Rejoice, dance, give Him glory!"),
    (54, "choir_leader", "church", F, YA, HI, 0, "joyful", "Chorale, toyemba elongo! Moko, mibale, misato!", "Choir, let's sing together! One, two, three!"),
    (55, "prophet_elder", "church", M, EL, VL, 0, "solemn", "Nayoki mongongo... mobulu ekoya, kasi bato ya motema malamu bakobika.", "I hear a voice... trouble will come, but the good-hearted will be saved."),
    (56, "deacon", "church", M, MA, MO, 0, "announcing", "Lobi, mayangani ya bamama na ngonga ya mitano. Bokoma na ntango!", "Tomorrow, the women's meeting at five o'clock. Come on time!"),
    (57, "worship_leader_young", "church", F, TE, HI, 0, "excited", "Botombola maboko! Oyo ezali mokolo ya esengo!", "Raise your hands! This is a day of joy!"),
    # radio and TV
    (58, "morning_show_host", "radio", F, YA, MO, 0, "bright", "Bonjour Kinshasa! Ezali ngonga ya nsambo, bobima mbangu, embouteillage ebandi!", "Good morning Kinshasa! It's seven o'clock, leave early, the traffic jam has started!"),
    (59, "news_anchor", "radio", M, MA, LO, 0, "formal", "Sango ya mokolo: mvula makasi esali makama na Ngaliema. Bato misato bazoki.", "News of the day: heavy rain caused damage in Ngaliema. Three people were injured."),
    (60, "sports_reporter_woman", "radio", F, YA, HI, 0, "excited", "Vita Club na Daring, match ezali makasi! Stade ya Martyrs etondi!", "Vita Club against Daring, the match is tough! The Stade des Martyrs is full!"),
    (61, "night_dj", "radio", M, YA, MO, 0, "smooth", "Kinshasa na butu... bobina, bolinga, botika makambo. Musique ezali kobanda.", "Kinshasa at night... dance, love, forget your troubles. The music is starting."),
    (62, "rumba_show_host", "radio", M, EL, LO, 0, "nostalgic", "Ba nzembo ya kala... Rumba ya Kinshasa ekufaka te, bandeko.", "The old songs... Kinshasa rumba never dies, my friends."),
    # business owners
    (63, "nganda_owner", "business", F, MA, LO, 0, "welcoming", "Boyei malamu na nganda na ngai! Mwambe ezali, liboke ezali, masanga ya malili!", "Welcome to my place! There's moambe, there's liboke, cold drinks!"),
    (64, "hotel_manager", "business", F, MA, MO, 0, "professional", "Chambre ezali prête, monsieur. Petit-déjeuner na ngonga ya nsambo.", "The room is ready, sir. Breakfast at seven o'clock."),
    (65, "ceo_woman", "business", F, MA, LO, 0, "decisive", "Réunion esili. Contrat oyo tosengeli kosinya yango liboso ya vendredi.", "The meeting is over. We must sign this contract before Friday."),
    (66, "bar_owner", "business", M, EL, LO, 0, "jovial", "[laughter] Ndeko! Ozongi lisusu? Primus ya malili ezali kozela yo!", "Friend! You're back again? A cold beer is waiting for you!"),
    (67, "phone_shop_owner", "business", F, YA, MO, 0, "salesman", "Téléphone oyo ezali na garantie ya sanza motoba. Prix ya famille pona yo!", "This phone has a six-month warranty. Family price for you!"),
    (68, "construction_boss", "business", M, MA, VL, 0, "shouting", "Bosala noki! Mur oyo esengeli kosila lelo, soki te mbongo ezali te!", "Work fast! This wall must be finished today, or there's no money!"),
    # children
    (69, "boy_football", "children", M, CH, VH, 0, "excited", "Pesa ngai ballon! Nakobeta but lokola Mbemba!", "Give me the ball! I'll score a goal like Mbemba!"),
    (70, "girl_laughing", "children", F, CH, VH, 0, "laughing", "[laughter] Mama, tala! Nkoko azali kobina!", "Mama, look! Grandpa is dancing!"),
    (71, "boy_crying", "children", M, CH, HI, 0, "crying", "Mama... mama azali wapi? Nazali kobanga...", "Mama... where is mama? I'm scared..."),
    (72, "schoolgirl", "children", F, CH, HI, 0, "proud", "Lelo maîtresse apesi ngai point ya zomi! Nazali premier na kelasi!", "Today the teacher gave me ten points! I'm first in class!"),
    (73, "boy_cars", "children", M, CH, HI, 0, "amazed", "Motuka ya monene boye! Lobi nakozala na yango, nakotambwisa Papa!", "Such a big car! One day I'll have one, I'll drive Dad!"),
    (74, "kid_hiding", "children", M, CH, HI, 1, "whispering", "Kosolola te... bazali koluka biso. Tobombana awa.", "Don't talk... they're looking for us. Let's hide here."),
    # teens and young adults
    (75, "student", "young", F, YA, MO, 0, "stressed", "Examen ezali lobi mpe courant ekati! Nakotanga na lampe ya téléphone.", "The exam is tomorrow and the power is cut! I'll read by phone light."),
    (76, "rapper", "young", M, YA, LO, 0, "rhythmic", "Kin la belle, Kin la poubelle, kasi mboka na ngai, nakotika yango te!", "Kin the beautiful, Kin the dump, but it's my city, I'll never leave it!"),
    (77, "gossip_girl", "young", F, TE, HI, 0, "gossiping", "Oyoki sango? Fiancé ya Nathalie akimi na mwasi mosusu! [laughter]", "Did you hear? Nathalie's fiancé ran off with another woman!"),
    (78, "sapeur", "young", M, YA, MO, 0, "proud", "Griffe oyo, ndeko, ezali Japonais! Sape ezali religion na ngai.", "This label, friend, is Japanese! La Sape is my religion."),
    (79, "football_fan", "young", M, TE, HI, 0, "celebrating", "But! But! Léopards! Kinshasa mobimba, bobima na balabala!", "Goal! Goal! Leopards! All of Kinshasa, come out to the streets!"),
    (80, "boyfriend_arguing", "young", M, YA, LO, 0, "arguing", "Nayebi te ozali koloba nini! Nazalaki na mosala, oyoki?", "I don't know what you're talking about! I was at work, hear me?"),
    (81, "girlfriend_arguing", "young", F, YA, MO, 0, "arguing", "Na mosala? Na ngonga ya zomi ya butu? Kokosa ngai te!", "At work? At ten at night? Don't lie to me!"),
    (82, "job_seeker", "young", F, YA, MO, 0, "hopeful", "Nasili université, kasi mosala ezali te. Lelo nakomeka lisusu.", "I finished university, but there's no work. Today I'll try again."),
    # elderly
    (83, "grandfather_storyteller", "elderly", M, EL, LO, 0, "storytelling", "Na ntango ya kala, Kinshasa ezalaki Léopoldville. Nakoyebisa yo lisolo...", "In the old days, Kinshasa was Léopoldville. Let me tell you a story..."),
    (84, "grandmother_scolding", "elderly", F, EL, HI, 0, "scolding", "Yo mwana oyo! Okei wapi na butu oyo? Zonga na ndako noki!", "You, child! Where are you going this late? Come home now!"),
    (85, "retired_teacher_woman", "elderly", F, EL, MO, 0, "wise", "Boyekola, bana na ngai. Mayele ezali bozwi oyo moto moko te akoki koyiba.", "Study, my children. Knowledge is wealth nobody can steal."),
    (86, "old_neighbor_laughing", "elderly", F, EL, MO, 0, "laughing", "[laughter] Eh! Ozali kaka mwana moke lokola kala!", "Ha! You're still the little kid you always were!"),
    (87, "old_soldier", "elderly", M, EL, VL, 0, "grave", "Namonaki bitumba. Kinshasa esengeli kozala na kimia, bana.", "I've seen wars. Kinshasa must have peace, children."),
    (88, "grandmother_blessing", "elderly", F, EL, LO, 0, "gentle", "Nzambe akamba nzela na yo, mwana na ngai. Kende malamu.", "May God guide your road, my child. Go well."),
    # story characters
    (89, "gang_boss", "story", M, MA, VL, 0, "menacing", "Ozali na niongo na ngai. Lobi, mbongo nyonso, to... oyebi.", "You owe me. Tomorrow, all the money, or... you know."),
    (90, "informant", "story", M, YA, MO, 1, "whispering", "Bazali na entrepôt ya Kingabwa. Kasi koloba te ete ezali ngai.", "They're at the Kingabwa warehouse. But don't say it was me."),
    (91, "detective_woman", "story", F, MA, LO, 0, "determined", "Moto moko azali kokosa. Nakoluka solo, ata soki ezali koumela.", "Someone is lying. I'll find the truth, even if it takes time."),
    (92, "politician", "story", M, EL, LO, 0, "orating", "Bato ya Kinshasa! Lobi, nzela, courant, mai! Bopona ngai!", "People of Kinshasa! Tomorrow: roads, power, water! Vote for me!"),
    (93, "journalist", "story", F, YA, MO, 0, "probing", "Monsieur le ministre, mbongo ya projet ekei wapi? Bato bazali koyeba solo.", "Minister, where did the project money go? People want the truth."),
    (94, "smuggler", "story", M, MA, LO, 1, "whispering", "Bateau ekoya na butu, na ebale. Moto moko te asengeli komona biso.", "The boat comes at night, on the river. Nobody must see us."),
    (95, "rival_driver", "story", M, YA, HI, 0, "taunting", "[laughter] Okolonga ngai? Na motuka wana ya kala? Kolota!", "You'll beat me? In that old car? Dream on!"),
    (96, "mysterious_woman", "story", F, YA, LO, 0, "mysterious", "Nayebi nani ozali... mpe nayebi oyo olukaka. Landa ngai.", "I know who you are... and I know what you're looking for. Follow me."),
    # reactions to gameplay
    (97, "pedestrian_near_miss", "reactions", F, MA, VH, 0, "screaming", "Ayo! Okokanga ngai! Ozali liboma?! Tala nzela!", "Ah! You almost hit me! Are you crazy?! Watch the road!"),
    (98, "crowd_cheer", "reactions", F, TE, HI, 0, "cheering", "Eeeh! Asali yango! Tala ndenge apumbwi! Mokonzi!", "Yeah! He did it! Look how he jumped! King!"),
    (99, "robbery_victim", "reactions", F, YA, HI, 0, "panicked", "Moyibi! Moyibi! Akamati sakosi na ngai! Bosunga ngai!", "Thief! Thief! He took my bag! Help me!"),
    (100, "witness_grandma_calling_police", "reactions", F, EL, MO, 0, "alarmed", "Polisi! Polisi! Motuka wana ebeti moto mpe ekimi!", "Police! Police! That car hit someone and drove off!"),
]


def main():
    import torch
    from omnivoice import OmniVoice
    out = os.path.expanduser("~/Tosakana_Data/voice_tests/omnivoice_cast_100"); os.makedirs(out, exist_ok=True)
    assert len(CAST) == 80 and [c[0] for c in CAST] == list(range(21, 101))
    designs = [(c[3], c[4], c[5], c[6]) for c in CAST]
    dev = "mps" if torch.backends.mps.is_available() else "cpu"
    t0 = time.time()
    model = OmniVoice.from_pretrained("andrjboo/omnivoice-lingala", device_map=dev, dtype=torch.float32)
    print(f"model loaded in {time.time() - t0:.0f} s on {dev}", flush=True)
    rows, total_audio, total_time = [], 0.0, 0.0
    for n, who, group, g, age, pitch, wh, emo, text, en in CAST:
        instruct = f"{g}, {age}, {pitch}" + (", whisper" if wh else "")
        seed = 2000 + n   # a different speaker for every voice, even with the same attributes
        torch.manual_seed(seed)
        t = time.time()
        audio = model.generate(text=text, language="ln", instruct=instruct)
        dt = time.time() - t
        w = audio[0].float().cpu().numpy() if hasattr(audio[0], "cpu") else np.asarray(audio[0])
        w = np.asarray(w, dtype=np.float32).reshape(-1); w = w / max(1e-6, float(np.abs(w).max())) * 0.9
        name = f"{n:03d}_{who}.wav"
        sf.write(os.path.join(out, name), w, 24000)
        secs = len(w) / 24000; total_audio += secs; total_time += dt
        rows.append([name, who, group, emo, instruct, seed, text, en, f"{secs:.1f}", f"{dt:.1f}"])
        print(f"{name}: {secs:.1f} s in {dt:.1f} s", flush=True)
    with open(os.path.join(out, "cast.tsv"), "w", newline="", encoding="utf-8") as f:
        wr = csv.writer(f, delimiter="\t")
        wr.writerow(["file", "character", "group", "emotion", "voice design", "seed", "line (Lingala + French)", "English", "seconds", "made in s"])
        wr.writerows(rows)
    print(f"80 voices: {total_audio:.0f} s of speech in {total_time:.0f} s ({total_time / max(1, total_audio):.2f} s per second of speech) -> {out}")


if __name__ == "__main__":
    main()
