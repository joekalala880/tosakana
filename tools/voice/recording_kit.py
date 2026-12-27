#!/usr/bin/env python3
"""TOSAKANA recording kit: the list of lines a consenting Kinois speaker reads.

Makes, from the game's own line lists:
  Docs/Voice/RECORDING_SCRIPT.md   the script to print or show on a phone (French + English instructions)
  tools/voice/recording_lines.json the same lines with their game file names, for import_recordings.py

A line's file name is the game's Lingala.Line.Key: the Lingala text in lower case, everything that
is not a-z or 0-9 becomes "_" ("Mbote na yo, ndeko!" -> "mbote_na_yo_ndeko").
Run:  python3 tools/voice/recording_kit.py
"""
import csv, json, os, re, glob

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def key(text):
    t = text.lower().replace('ï', 'i').replace('é', 'e').replace('è', 'e')
    k = ''.join(c if ('a' <= c <= 'z' or '0' <= c <= '9') else '_' for c in t)
    while '__' in k:
        k = k.replace('__', '_')
    return k.strip('_')


def lines():
    out, seen = [], set()

    def add(section, text, english, who, note=''):
        k = key(text)
        if not k or k in seen:
            return
        seen.add(k)
        out.append({'n': len(out) + 1, 'key': k, 'section': section, 'text': text, 'english': english, 'who': who, 'note': note})

    # 1. the game's lines (taxi, police, fights, greetings...)
    table = os.path.join(ROOT, 'tools/voice/dialogue_table.tsv')
    places = sorted(os.path.basename(p)[len('bokomi_malamu_na_'):-4]
                    for p in glob.glob(os.path.join(ROOT, 'Assets/Resources/Voices/bokomi_malamu_na_*.wav')))
    for r in csv.DictReader(open(table, encoding='utf-8'), delimiter='\t'):
        if r['lingala'].strip() == 'Bokomi malamu na':
            for p in places:
                name = ' '.join(w.capitalize() for w in p.split('_')).replace("N Djili", "N'djili").replace('De ', 'de ')
                add('Game lines', 'Bokomi malamu na ' + name, 'Welcome to ' + name, r['speakers'], 'airport / taxi arrival')
            continue
        add('Game lines', r['lingala'].strip(), r['english'].strip(), r['speakers'], r['group'])

    # 2. street conversations (only after a Kinois has checked them: drafts are marked)
    conv = os.path.join(ROOT, 'tools/voice/street_conversations.tsv')
    for c in csv.reader(open(conv, encoding='utf-8'), delimiter='\t'):
        if len(c) < 9 or c[0] == 'conv':
            continue
        add('Street conversations', c[4].strip(), c[5].strip(), c[3].strip(),
            c[6].strip() + ('' if c[8].strip() == 'OK' else '; draft, check the words first'))
    return out


def main():
    ls = lines()
    json.dump(ls, open(os.path.join(ROOT, 'tools/voice/recording_lines.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    md = ['# TOSAKANA — Script d\'enregistrement / Recording script', '',
          '**Avant de commencer / Before you start:** the speaker signs the agreement first '
          '(`Docs/Voice/ACCORD_ENREGISTREMENT_VOIX_FR.md`). No signature, no recording in the game.', '',
          '## Comment enregistrer / How to record', '',
          '1. Une pièce calme, porte et fenêtres fermées, pas de ventilateur ni de télé. / A quiet room, no fan or TV.',
          '2. Téléphone à 20–30 cm de la bouche, toujours à la même place. / Phone 20–30 cm from the mouth, always the same place.',
          '3. App « Dictaphone » (iPhone) ou « Enregistreur » (Android). Tout format marche. / Voice Memos or any recorder; any format works.',
          '4. Lisez les lignes **dans l\'ordre**, une par une. Dites le numéro, attendez, dites la ligne, puis **2 secondes de silence**. '
          '/ Read the lines in order. After each line, stay silent for 2 seconds (the tool cuts there).',
          '   *Ne dites pas le numéro à voix haute* / Do not say the number aloud.',
          '5. Une erreur ? Attendez 2 secondes et redites toute la ligne : gardez une note du numéro. / A mistake? Pause and say the whole line again; note its number.',
          '6. Parlez comme dans la rue à Kinshasa, avec l\'émotion indiquée. Si une phrase sonne faux, dites-la comme vous la diriez et notez-le. '
          '/ Speak as people do in Kinshasa. If a line sounds wrong, say it your way and note it.',
          '7. Un fichier par partie (A, B, C…) de 20 lignes. Envoyez les fichiers à Joel tels quels. / One file per part of 20 lines; send the files as they are.', '',
          f'{len(ls)} lignes / lines.', '']
    part = 0
    for i, l in enumerate(ls):
        if i % 20 == 0:
            part += 1
            md += ['', f'## Partie {chr(64 + part)} / Part {chr(64 + part)} (lines {i + 1}–{min(i + 20, len(ls))})', '',
                   '| # | Ligne (à dire) | English | Qui / émotion |', '|---|---|---|---|']
        md.append(f"| {l['n']} | **{l['text']}** | {l['english']} | {l['who']}; {l['note']} |")
    open(os.path.join(ROOT, 'Docs/Voice/RECORDING_SCRIPT.md'), 'w', encoding='utf-8').write('\n'.join(md) + '\n')
    print(len(ls), 'lines,', part, 'parts')


if __name__ == '__main__':
    main()
