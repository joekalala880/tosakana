# V20: the first free public alpha (approved by you on 25 Dec 2026)

**Goal:** people discover TOSAKANA, play it, share it and tell us what to fix, while the full game keeps growing.
- **Where:** itch.io, Windows and macOS, free.
- **When:** February or March 2027, only when the quality is ready.
- **Before publishing:** a private test with 20–50 Congolese players. **Nothing is published without your final approval.**

## 1. Order of work
1. **V19c passes everything:**
   - subtitles menu;
   - five vehicles on asphalt, dirt, hills, heavy traffic and rain;
   - handling and vehicle ads;
   - traffic comparison;
   - freeze log.
   Then V19d: Gombe rebuilt with the sidewalk and palm fixes, the showcase, and the 100 km drive.
2. **Remaining gameplay problems:**
   - 41 stuck events per 100 km (24 at buildings, 9 trees, 7 traffic);
   - the 1-second freeze;
   - the player found out of the car;
   - any V19c failure.
3. **The alpha content** (sections 2–4).
4. **Size and Windows** (section 5).
5. **Private test** (section 6). Fix what testers find.
6. **Release package** (section 7). Your approval. Publish.

## 2. Three enjoyable missions (the alpha's core)
Three story missions already exist in Gombe (chapter 1, written in `GombeStory.cs`): **Ebandeli** (meet Ya Kasongo), **Bozi azongi** (the kuluna come back to the market), **Sape na Kin** (the sapeur's suit). Plus the taxi/wewa passenger fares and the delivery jobs.

For V20 each mission must:
- **Be completable** by an automated playthrough. Each mission gets a test that plays it start to end, like the drive tests, in every build.
- **Be fun.** Clear goal, 5–10 minutes, one surprise (a chase, a jam, a police check), a reward. You and 3 testers rate each one at least 4 out of 5 before the private test.
- **Show Kinshasa.** Real streets of Gombe, the Grand Marché, Boulevard du 30 Juin; Lingala/French dialogue with LN/FR/EN subtitles.
- **Have one wewa or taxi moment.** For example: in Bozi azongi you take Mama Nzola's goods on a wewa through the jam.

The voices, in this order:
1. consented Kinois recordings (`Docs/Voice/ACCORD_ENREGISTREMENT_VOIX_FR.md`);
2. or a paid, commercially licensed AI voice with your OK;
3. otherwise subtitles only.

Never a non-commercial voice.

## 3. Realistic Kinshasa graphics and vehicles
- **Gombe:**
  - sidewalks, curbs, palms and street furniture (V19d rebuild);
  - shop fronts, wear and red dust;
  - lighting by time of day; rain with wet roads (done in V19c).
- **Vehicles:**
  - taxi jaune, esprit de mort, midibus, city bus, wewa;
  - the physics is done (V19c lab, 150 checks);
  - next: better models and details (rust, roof loads, stickers), engine sounds, and the passengers you see.
- **People:** pedestrians in Kinshasa clothing (pagnes, sapeur suits, school uniforms), vendors and wewa drivers. MetaHuman main characters where the computer can afford them.
- **Free assets first.** Anything paid is asked first, with its license.

## 4. Feedback inside the game
- From the pause menu or F1: **Report a bug / Suggest a feature / Rate the game (1–5 stars)**, with a text box.
- The game adds by itself: version, operating system, graphics level, FPS, the commune and street, and an optional screenshot. **No name, e-mail or location outside the game world** unless the player types it.
- Saved as a small file in the game's folder. Testers send the files (for example in a WhatsApp group or by e-mail).
- Online sending later, after you approve a service and a privacy note (free options exist, such as a Google Form or itch.io comments).

## 5. Under 1 GB, and Windows on modest computers
- **Download target: under 1 GB** (`STORAGE_PLAN.md`). Today's whole-map Mac build is 1.2 GB installed and about 0.49 GB to download. The alpha keeps the full map; tile packing and texture compression keep room for voices and characters.
- **Windows build:**
  - Unity's free **Windows Build Support (Mono)** module is **installed** (25 Dec 2026, with your OK): the official Unity package, signature checked, 453 MB in the editor; Unity confirms Windows 64-bit builds are supported;
  - built on the Mac; tested on at least 2 Windows PCs (friends' or testers').
- **Modest computers.** Target: a 4-core laptop with 8 GB RAM and integrated graphics (Intel Iris Xe or AMD Vega) at 30 FPS on "Low". "Low" uses:
  - a smaller streaming radius;
  - fewer people and cars, at the same street density feel;
  - no shadows far away;
  - half-resolution effects.
  The graphics settings already exist; V20 adds an automatic first-start choice.

## 6. Private test: 20–50 Congolese players (before anything is public)
- **Who:** friends, family, students, gamers in Kinshasa and in the diaspora. A mix: Windows and Mac, strong and weak computers, Lingala and French speakers, gamers and non-gamers.
- **How:**
  - a private itch.io page (password or download keys, free) or a shared folder link;
  - a WhatsApp group for questions;
  - **2 weeks**;
  - nothing goes public.
- **What we ask:**
  - play the 3 missions and drive freely for 30 minutes;
  - send the in-game feedback;
  - answer a 10-question form: fun, does Kinshasa feel real, does the Lingala sound right, performance, bugs, what they would share.
- **What we measure:**
  - crashes;
  - FPS by computer;
  - mission completion;
  - ratings;
  - the top 10 problems.
  Fix them, then a second short round if needed.
- **Agreement:** a one-paragraph tester note (private build, do not share, feedback may be used to improve the game).

## 7. Release package (prepared; published only with your approval)
- Windows and Mac builds.
  - Mac: signed and notarized only if you join the Apple Developer Program ($99/year, your decision); otherwise players must allow it once in System Settings.
- **Trailer** (60–90 s) and 3–5 short clips (wewa ride, rain on a dirt street, the jam at the Rond-point Victoire, a mission moment), from real gameplay recorded by the film mode.
- 10–20 screenshots.
- itch.io page: text in English and French, with Lingala lines; system requirements; known issues; credits and licenses.
- **Sponsor showcase:**
  - the advertising demo (billboards, taxi and bus panels with placeholder brands);
  - a short video and a one-page PDF for Congolese companies;
  - **no real brand appears without its written permission**.

## 8. After V20
Releases every few weeks, guided by the feedback, toward the full Kinshasa: more communes, more missions, the living city, the wewa job, the RPG layer (see `ROADMAP.md`).
