"""
朵莉姆的原創日文歌〈離去之人〉（日文：去りゆく人）

主題：夢境、離成為神只差一步、把自己關起來。A 小調、76 BPM、4/4，約兩分鐘。
一個音符一個假名（mora），可以直接匯入 OpenUtau／Synthesizer V 讓歌聲聲庫演唱。

輸出（assets/music/song/）
  sariyuku_hito.mid          伴奏＋人聲旋律（人聲軌每個音符帶平假名歌詞，MIDI lyric 事件）
  sariyuku_hito_vocal.mid    只有人聲旋律＋歌詞（匯入歌聲合成軟體用）
  sariyuku_hito_inst.wav     伴奏
  sariyuku_hito_guide.wav    伴奏＋合成母音導唱（聽旋律用，不是正式歌聲）
  歌詞.md                    日文、假名、羅馬拼音、中文翻譯、簡譜

python tools/compose_song.py
"""
from __future__ import annotations

import struct
import sys
import wave
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import compose_music as cm  # noqa: E402

OUT = cm.ROOT / "assets" / "music" / "song"
BPM = 76
TITLE = "離去之人"
TITLE_JP = "去りゆく人"

# ---------------------------------------------------------------- 歌詞（一行＝兩小節；每個假名一個音：(假名, 拍長, midi)）
LYRICS = {
    "verse": [
        ("夢の底で　ひとり", "ゆめのそこで　ひとり", "在夢的最深處　獨自一人",
         [("ゆ", 1, 69), ("め", .5, 71), ("の", .5, 72), ("そ", 1, 71), ("こ", .5, 69), ("で", 1.5, 67),
          ("ひ", 1, 64), ("と", 1, 67), ("り", 2, 69)]),
        ("まぶたを閉じた", "まぶたをとじた", "閉上了眼睛",
         [("ま", 1, 72), ("ぶ", 1, 76), ("た", 1, 74), ("を", 1, 71), ("と", 1, 69), ("じ", 1, 71), ("た", 2, 69)]),
        ("誰の声も　届かない", "だれのこえも　とどかない", "誰的聲音　都傳不進來",
         [("だ", .5, 69), ("れ", .5, 71), ("の", 1, 72), ("こ", .5, 76), ("え", .5, 74), ("も", 1, 72),
          ("と", .5, 71), ("ど", .5, 72), ("か", 1, 76), ("な", 1, 74), ("い", 1, 72)]),
        ("静かな夜で", "しずかなよるで", "在安靜的夜裡",
         [("し", 1, 67), ("ず", 1, 69), ("か", 1, 71), ("な", 1, 72), ("よ", 1, 71), ("る", 1, 67), ("で", 2, 64)]),
    ],
    "pre": [
        ("あと一つで　神になれる", "あとひとつで　かみになれる", "只差一步　就能成為神",
         [("あ", .5, 72), ("と", .5, 74), ("ひ", 1, 76), ("と", .5, 77), ("つ", .5, 79), ("で", 1, 81),
          ("か", .5, 79), ("み", .5, 81), ("に", 1, 84), ("な", 1, 83), ("れ", .5, 81), ("る", .5, 79)]),
        ("なのにどうして　ためらうの", "なのにどうして　ためらうの", "可是為什麼　我卻退縮了呢",
         [("な", .5, 76), ("の", .5, 79), ("に", 1, 83), ("ど", .5, 81), ("う", .5, 79), ("し", .5, 77), ("て", .5, 76),
          ("た", 1, 74), ("め", 1, 76), ("ら", 1, 79), ("う", .5, 81), ("の", .5, 83)]),
    ],
    "chorus": [
        ("閉じ込めた　心の鍵を", "とじこめた　こころのかぎを", "把鎖起來的　心的鑰匙",
         [("と", 1, 81), ("じ", .5, 84), ("こ", .5, 83), ("め", 1, 81), ("た", 1, 79),
          ("こ", .5, 81), ("こ", .5, 83), ("ろ", 1, 84), ("の", .5, 86), ("か", .5, 84), ("ぎ", .5, 83), ("を", .5, 81)]),
        ("月の光に　預けたの", "つきのひかりに　あずけたの", "交給了月光保管",
         [("つ", .5, 79), ("き", .5, 81), ("の", 1, 84), ("ひ", .5, 88), ("か", .5, 86), ("り", .5, 84), ("に", .5, 81),
          ("あ", 1, 79), ("ず", 1, 81), ("け", 1, 83), ("た", .5, 81), ("の", .5, 76)]),
        ("あの子が去った　あの日のまま", "あのこがさった　あのひのまま", "就這樣停在　她離去的那一刻",
         [("あ", .5, 79), ("の", .5, 81), ("こ", .5, 84), ("が", .5, 83), ("さ", 1, 88), ("っ", .5, 88), ("た", .5, 86),
          ("あ", .5, 84), ("の", .5, 83), ("ひ", 1, 86), ("の", .5, 84), ("ま", .5, 81), ("ま", 1, 79)]),
        ("夢は　いつまでも　止まらない", "ゆめは　いつまでも　とまらない", "夢境始終無法停止",
         [("ゆ", .5, 76), ("め", .5, 79), ("わ", .5, 81),  # 助詞「は」唱成「わ」
          ("い", .5, 84), ("つ", .5, 83), ("ま", .5, 81), ("で", .5, 79), ("も", .5, 81),
          ("と", 1, 84), ("ま", .5, 81), ("ら", .5, 79), ("な", 1, 76), ("い", 5, 81)]),
    ],
    "outro": [
        ("起きないで　まだ", "おきないで　まだ", "還不要醒來　再一下下",
         [("お", 1, 72), ("き", 1, 71), ("な", 1, 69), ("い", .5, 67), ("で", .5, 69), ("ま", 1, 67), ("だ", 3, 69)]),
        ("また　会えるかもしれない", "また　あえるかもしれない", "或許我們能夠再次相見",
         [("ま", 1, 72), ("た", 1, 76), ("あ", .5, 74), ("え", .5, 72), ("る", 1, 76),
          ("か", .5, 79), ("も", .5, 76), ("し", .5, 74), ("れ", .5, 72), ("な", 1, 71), ("い", 5, 69)]),
    ],
}

# 和弦（每小節：低音, 襯底和弦, 名稱）
C = {
    "Am9": (45, (59, 60, 64, 67), "Am9"), "Fmaj7": (41, (57, 60, 64, 65), "Fmaj7"), "Am": (45, (57, 60, 64), "Am"),
    "F": (41, (57, 60, 65), "F"), "C": (48, (55, 60, 64), "C"), "G": (43, (55, 59, 62), "G"),
    "Dm7": (38, (57, 60, 62, 65), "Dm7"), "Esus4": (40, (57, 59, 64), "Esus4"), "E": (40, (56, 59, 64), "E"),
    "Em7": (40, (55, 59, 62, 64), "Em7"), "Em": (40, (55, 59, 64), "Em"), "E7": (40, (56, 59, 62, 64), "E7"),
}
FORM = [  # (段落, 小節數, 和弦列, 歌詞段落)
    ("intro", 4, ["Am9", "Fmaj7", "Am9", "Fmaj7"], None),
    ("verse", 8, ["Am", "F", "C", "G", "Am", "F", "Dm7", "Esus4"], "verse"),
    ("pre", 4, ["F", "G", "Em7", "E"], "pre"),
    ("chorus", 9, ["F", "G", "Em", "Am", "F", "G", "E7", "Am", "Am"], "chorus"),
    ("inter", 2, ["Fmaj7", "Esus4"], None),
    ("chorus", 9, ["F", "G", "Em", "Am", "F", "G", "E7", "Am", "Am"], "chorus"),
    ("outro", 5, ["F", "Am9", "Fmaj7", "Am9", "Am9"], "outro"),
]


def build(tp=0):
    """tp：整首移調（半音）。"""
    s = cm.Song("sariyuku_hito", TITLE, BPM)
    vocal = []  # (拍, midi, 長度, 假名)
    bar = 0
    for name, nbars, chords, lyr in FORM:
        for i, cn in enumerate(chords):
            bass, pad, _ = C[cn]
            bass, pad = bass + tp, tuple(m + tp for m in pad)
            b0 = (bar + i) * 4
            for m in pad:
                s.n("pad", b0, m, 4, 0.2)
            s.n("cello", b0, bass, 4, 0.42)
            arp = [bass + 12, pad[0], pad[1], pad[-1], pad[1] + 12, pad[-1], pad[1], pad[0]]
            for k, m in enumerate(arp):
                s.n("harp" if name != "intro" else "box", b0 + k * 0.5, m, 0.5, 0.2 if name != "intro" else 0.3)
            if name in ("chorus",):
                s.n("bell", b0 + 3.5, pad[-1] + 24 if pad[-1] + 24 < 96 else pad[-1] + 12, 0.5, 0.08)
        if lyr:
            t = bar * 4
            for _jp, _kana, _zh, notes in LYRICS[lyr]:
                for kana, d, m in notes:
                    vocal.append((t, m + tp, d, kana))
                    t += d
        bar += nbars
    s.length = bar * 4 + 2
    return s, vocal, bar


# ---------------------------------------------------------------- MIDI（人聲軌帶歌詞）
def midi_bytes(s: cm.Song, vocal, with_band=True):
    tpq = 480
    tempo = int(60_000_000 / BPM)
    title = TITLE.encode()
    chunks = [b"\x00\xff\x51\x03" + tempo.to_bytes(3, "big") + b"\x00\xff\x58\x04\x04\x02\x18\x08"
              + b"\x00\xff\x03" + cm._vlq(len(title)) + title + b"\x00\xff\x2f\x00"]
    # 人聲軌：每個音符前一個 lyric 事件（UTF-8 平假名）
    msgs = []
    for beat, m, d, kana in vocal:
        on, off = int(round(beat * tpq)), int(round((beat + d) * tpq)) - 1
        lyr = kana.encode("utf-8")
        msgs.append((on, 0, b"\xff\x05" + cm._vlq(len(lyr)) + lyr))
        msgs.append((on, 1, bytes([0x90, m, 100])))
        msgs.append((off, -1, bytes([0x80, m, 0])))
    msgs.sort(key=lambda x: (x[0], x[1]))
    data = b"\x00\xff\x03" + cm._vlq(len("Vocal")) + b"Vocal" + b"\x00\xc0\x34"  # 音色 53 Voice Oohs
    last = 0
    for t, _o, msg in msgs:
        data += cm._vlq(t - last) + msg
        last = t
    chunks.append(data + b"\x00\xff\x2f\x00")
    if with_band:
        tmp = OUT / "_band.mid"
        cm.write_midi(s, tmp)
        raw = tmp.read_bytes()
        tmp.unlink()
        i = 14
        first = True
        while i < len(raw):
            ln = struct.unpack(">I", raw[i + 4:i + 8])[0]
            if not first:
                chunks.append(raw[i + 8:i + 8 + ln])
            first = False
            i += 8 + ln
    out = b"MThd" + struct.pack(">IHHH", 6, 1, len(chunks), tpq)
    for c in chunks:
        out += b"MTrk" + struct.pack(">I", len(c)) + c
    return out


# ---------------------------------------------------------------- 合成母音導唱（聽旋律用）
VOWEL_OF = {}
for v, row in (("a", "あかさたなはまやらわがざだばぱ"), ("i", "いきしちにひみりぎじぢびぴ"),
               ("u", "うくすつぬふむゆるぐずづぶぷ"), ("e", "えけせてねへめれげぜでべぺ"),
               ("o", "おこそとのほもよろをごぞどぼぽ")):
    for ch in row:
        VOWEL_OF[ch] = v
FORMANTS = {"a": ((1000, 120), (1700, 160), (3300, 250)), "i": ((380, 80), (3000, 200), (3800, 300)),
            "u": ((420, 90), (1500, 150), (2900, 250)), "e": ((620, 100), (2600, 180), (3500, 280)),
            "o": ((640, 100), (1050, 130), (3100, 250))}


def guide_voice(vocal, total_s):
    sr = cm.SR
    buf = np.zeros(int(sr * (total_s + 2)))
    beat_s = 60 / BPM
    for beat, m, d, kana in vocal:
        dur = d * beat_s
        n = int(sr * (dur + 0.12))
        t = np.arange(n) / sr
        f0 = cm._f(m) * (1 + 0.012 * np.sin(2 * np.pi * 5.2 * t) * np.clip((t - 0.35) / 0.3, 0, 1))
        ph = 2 * np.pi * np.cumsum(f0) / sr
        w = np.zeros(n)
        for k in range(1, 18):
            fk = cm._f(m) * k
            if fk > 6000:
                break
            amp = sum(1 / (1 + ((fk - F) / bw) ** 2) for F, bw in FORMANTS[VOWEL_OF.get(kana, "a")]) / k ** 0.6
            w += amp * np.sin(k * ph)
        env = np.minimum(1, t / 0.04) * np.clip((dur + 0.1 - t) / 0.12, 0, 1)
        st = int(sr * beat * beat_s)
        end = min(buf.size, st + n)
        buf[st:end] += (w * env * 0.18)[: end - st]
    return buf


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    s, vocal, bars = build()
    (OUT / "sariyuku_hito.mid").write_bytes(midi_bytes(s, vocal, True))
    (OUT / "sariyuku_hito_vocal.mid").write_bytes(midi_bytes(s, vocal, False))
    inst = cm.render(s, 0.6, loop=False, lowpass=4500)
    cm.write_wav(inst, OUT / "sariyuku_hito_inst.wav")
    total_s = s.length * 60 / BPM
    g = guide_voice(vocal, total_s)
    g = np.convolve(g, np.exp(-np.arange(int(cm.SR * 0.25)) / (cm.SR * 0.06)) * 0.02)[: g.size] + g * 0.8
    mix = inst.astype(np.float64) / 32768
    n = min(mix.shape[0], g.size)
    mix[:n] += g[:n, None] * 1.6
    mix = mix / np.abs(mix).max() * 0.85
    cm.write_wav((mix * 32767).astype(np.int16), OUT / "sariyuku_hito_guide.wav")
    # 歌詞＋簡譜
    import jianpu as jp

    md = [f"# {TITLE}（{TITLE_JP}）", "", "朵莉姆的原創日文歌。A 小調、76 BPM、4/4，約 2 分鐘。主題：夢境、離成為神只差一步、把自己關起來、那個離去的人。", "",
          "結構：前奏 4 小節 → 主歌 → 導歌 → 副歌 → 間奏 2 小節 → 副歌 → 尾聲", ""]
    for sec, title in (("verse", "主歌"), ("pre", "導歌"), ("chorus", "副歌"), ("outro", "尾聲")):
        md += [f"## {title}", "", "| 日文 | 假名 | 羅馬拼音 | 中文 |", "|---|---|---|---|"]
        for jpn, kana, zh, notes in LYRICS[sec]:
            md.append(f"| {jpn} | {kana} | {romaji(kana)} | {zh} |")
        md.append("")
    md += ["## 人聲簡譜（1=C，6＝A；一個音一個假名）", "", "```"]
    for sec in ("verse", "pre", "chorus", "outro"):
        for jpn, kana, zh, notes in LYRICS[sec]:
            parts = []
            for k, d, m in notes:
                parts.append(f"{jp.dur_text(jp.note_text(m, 72), d)}({k})")
            md.append(" ".join(parts))
        md.append("")
    md += ["```", "", "## 讓她唱", "",
           "1. 打開 OpenUtau（`D:\\OpenUtau\\OpenUtau.exe`），把歌聲聲庫裝好（把聲庫的 zip 拖進視窗）。",
           "2. 「檔案 → 匯入音軌」選 `sariyuku_hito_vocal.mid`，人聲軌的每個音符已經帶好平假名歌詞。",
           "3. 在軌道上選歌手（聲庫）、日文音素器，就會唱出來；再匯入 `sariyuku_hito_inst.wav` 當伴奏一起輸出。",
           "",
           f"> 由 `tools/compose_song.py` 產生。伴奏與旋律為原創；導唱是合成母音，只用來聽旋律。", ""]
    (OUT / "歌詞.md").write_text("\n".join(md), encoding="utf-8")
    print(f"{TITLE}：{bars} 小節、{total_s:.0f} 秒、人聲 {len(vocal)} 個音 -> {OUT}")


ROMA = {}
for row, cons in (("あいうえお", ""), ("かきくけこ", "k"), ("さしすせそ", "s"), ("たちつてと", "t"), ("なにぬねの", "n"),
                  ("はひふへほ", "h"), ("まみむめも", "m"), ("らりるれろ", "r"), ("がぎぐげご", "g"), ("ざじずぜぞ", "z"),
                  ("だぢづでど", "d"), ("ばびぶべぼ", "b"), ("ぱぴぷぺぽ", "p")):
    for ch, v in zip(row, "aiueo"):
        ROMA[ch] = cons + v
ROMA.update({"し": "shi", "ち": "chi", "つ": "tsu", "ふ": "fu", "じ": "ji", "や": "ya", "ゆ": "yu", "よ": "yo",
             "わ": "wa", "を": "o", "ん": "n", "っ": "t", "　": " "})


def romaji(kana):
    r = "".join(ROMA.get(ch, ch) for ch in kana)
    return r.replace("yumeha", "yume wa").replace("kagio", "kagi o")


if __name__ == "__main__":
    main()
