"""
從 compose_music.py 的作曲資料產生每首曲子主旋律的簡譜（含調號、拍號、速度、和弦）。
輸出：assets/music/簡譜.md

記號：1~7 唱名；高八度在數字上加「˙」、低八度加「̣」（點在下）；
      0 休止；「-」延長一拍；「·」附點；八分音符加底線「_」、十六分音符雙底線。
      #4、b7 為升降記號。

python tools/jianpu.py
"""
from __future__ import annotations

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import compose_music as cm  # noqa: E402

OUT = cm.ROOT / "assets" / "music" / "簡譜.md"
UP, DOWN = "̇", "̣"  # 上加點、下加點
U1, U2 = "̲", "̳"  # 底線（八分）、雙底線（十六分）

NAMES = ["C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B"]
# 大調音階的半音位置 → 唱名
DEGREE = {0: "1", 2: "2", 4: "3", 5: "4", 7: "5", 9: "6", 11: "7"}
ALTER = {1: "#1", 3: "#2", 6: "#4", 8: "#5", 10: "b7"}


def note_text(m, do):
    """midi 音高 → 簡譜唱名（含高低八度點）。do＝中音 1 的 midi。"""
    rel = m - do
    octave, pc = divmod(rel, 12)
    name = DEGREE.get(pc) or ALTER[pc]
    digit = name[-1]
    acc = name[:-1]
    mark = (UP * octave) if octave > 0 else (DOWN * -octave)
    return acc + digit + mark


def dur_text(txt, dur):
    """依時值加上底線／附點／延長線。"""
    if dur >= 1:
        whole = int(dur)
        frac = dur - whole
        s = txt + ("·" if abs(frac - 0.5) < 1e-6 else "")
        return s + " -" * (whole - 1)
    under = U1 if dur >= 0.5 - 1e-6 else U2
    dotted = abs(dur - 0.75) < 1e-6
    return "".join(ch + (under if ch not in UP + DOWN else "") for ch in txt) + ("·" if dotted else "")


def bars_text(notes, beats_per_bar, nbars, do):
    """notes：[(拍, midi, 長度)]（拍從 0 起算）。回傳每小節的簡譜字串。"""
    out = []
    for b in range(nbars):
        b0 = b * beats_per_bar
        inbar = sorted((t - b0, m, d) for t, m, d in notes if b0 <= t < b0 + beats_per_bar - 1e-6)
        items, cur = [], 0.0
        for t, m, d in inbar:
            if t > cur + 1e-6:  # 休止
                items.append(dur_text("0", t - cur))
            d = min(d, beats_per_bar - t)
            items.append(dur_text(note_text(m, do), d))
            cur = t + d
        if cur < beats_per_bar - 1e-6:
            items.append(dur_text("0", beats_per_bar - cur))
        out.append(" ".join(items))
    return out


def choose_do(notes, tonic_pc):
    """選中音 1 的八度：讓大部分旋律落在中音區。"""
    ms = sorted(m for _, m, _ in notes)
    med = ms[len(ms) // 2]
    best = None
    for do in range(36, 96):
        if do % 12 != tonic_pc:
            continue
        score = abs(med - (do + 6))
        if best is None or score < best[0]:
            best = (score, do)
    return best[1]


def section(title, use, key_name, mode, bpm, meter, chords, notes, nbars, note=""):
    tonic_pc = NAMES.index(key_name)
    do = choose_do(notes, tonic_pc)
    bars = bars_text(notes, meter, nbars, do)
    lines = [f"## {title}", "", f"**1={key_name}**　{meter}/4　♩={bpm}　{mode}　｜　{use}", ""]
    if note:
        lines += [note, ""]
    lines.append("```")
    for i in range(0, nbars, 4):
        ch = "".join(f"| {c:<14}" for c in chords[i:i + 4]) + "|"
        mel = "".join(f"| {b:<14}" for b in bars[i:i + 4]) + "|"
        lines += [ch, mel, ""]
    lines[-1:] = ["```", ""]
    return lines


def pick(song, kind, bar0, nbars, bpb, vel_min=0.0, shift=0):
    """取出某個樂器、某段小節的旋律，拍點平移到從 0 開始。"""
    lo, hi = bar0 * bpb, (bar0 + nbars) * bpb
    seen = set()
    out = []
    for t, m, d, v in sorted(song.ev[kind]):
        if lo <= t < hi and v >= vel_min and t not in seen:
            seen.add(t)
            out.append((t - lo, m + shift, d))
    return out


def main():
    doc = ["# 朵莉姆的原創配樂・簡譜", "",
           "由 `tools/jianpu.py` 從作曲資料自動產生（改了 `tools/compose_music.py` 之後重新執行即可更新）。", "",
           "記號：1~7 唱名，數字上加點＝高八度、下加點＝低八度；0 休止；「-」延長一拍；「·」附點；"
           "加底線＝八分音符、雙底線＝十六分音符；#／b 為升降記號。每行上方是和弦。", ""]

    v = cm.song_valley()
    doc += section("無夢之谷", "Unity 月光花山谷", "F", "D 多利安（以 1=F 記譜，6＝D）", 66, 4,
                   ["Dm9", "B♭maj7(#11)", "Gm9", "A7sus4", "Fmaj7", "Cmaj7/E", "B♭maj7(#11)", "A7",
                    "E♭maj7(#11)", "Dm9", "B♭m6", "F/C", "Gm9", "E♭maj7", "Asus4", "A7(♭9)"],
                   pick(v, "celesta", 0, 16, 4), 16,
                   "主旋律（鋼片琴）。全曲 32 小節：第二遍前半改由豎琴唱，後半回到鋼片琴並加遠處回聲；第 9 小節起加入豎琴琶音。")
    c = cm.song_cloud()
    doc += section("雲端之夢", "小遊戲「雲端之夢」", "F", "F 利地安（#4＝B 還原）", 100, 4,
                   ["Fmaj7", "G/F", "Em7", "Am7", "Dm7", "Gsus4", "B♭maj7", "C"],
                   pick(c, "celesta", 0, 8, 4), 8, "主旋律（鋼片琴）。第二遍後半升高八度，並加鈴聲回聲。")
    s = cm.song_stars()
    doc += section("星屑之詩", "小遊戲「星屑之詩」", "D", "D 大調", 80, 3,
                   ["D", "Bm", "G", "A", "F#m", "Bm", "Em", "A7"],
                   pick(s, "celesta", 0, 8, 3), 8, "主旋律（鋼片琴），3/4 拍。第二遍前半升高八度。")
    sh = cm.song_shooter()
    doc += section("夢泡泡進行曲", "小遊戲「泡影夜航」", "F", "D 小調（以 1=F 記譜，6＝D）", 150, 4,
                   ["Dm", "B♭", "C", "Am", "Dm", "B♭", "Gm", "A"],
                   pick(sh, "lead", 0, 8, 4, vel_min=0.5), 8, "主旋律（方波）。第二遍加三度和聲。")
    keys = {"empty_room": ("G", "E 小調（以 1=G 記譜，6＝E）", ["Em", "Cmaj7", "Am7", "B7sus4", "Em", "G/D", "Cmaj7", "B"]),
            "platform": ("D", "B 小調（以 1=D 記譜，6＝B）", ["Bm", "G", "D", "A", "Bm", "Em", "F#sus4", "F#"]),
            "sleeping_star": ("A", "升 F 小調（以 1=A 記譜，6＝F#）", ["F#m", "Dmaj7", "Bm7", "C#7sus4", "A", "E", "Dmaj7", "C#"])}
    for name, title, bpm, desc, chords, mel in cm.DANCE_SONGS:
        song, _chart = cm.dance_song(name, title, bpm, chords, mel)
        k, mode, names = keys[name]
        doc += section(f"{title}", "跳舞遊戲「月下舞步」", k, mode, bpm, 4, names, pick(song, "celesta", 2, 8, 4), 8,
                       f"{desc}　主旋律（鋼片琴）；全曲前奏 2 小節＋旋律三遍（鋼片琴→豎琴→高八度）＋尾聲 2 小節。")
    w = cm.harp_waltz()
    doc += section("星夜圓舞曲", "桌面上的她彈豎琴", "C", "A 小調（以 1=C 記譜，6＝A）", 96, 3,
                   ["Am", "F", "C", "G", "Am", "Dm", "E", "E7"], pick(w, "harp", 0, 8, 3, vel_min=0.8), 8,
                   "豎琴旋律；第二遍前四小節升高八度。")
    n = cm.harp_nocturne()
    doc += section("月光花夜曲", "桌面上的她彈豎琴", "G", "E 小調（以 1=G 記譜，6＝E）", 72, 4,
                   ["Em", "C", "G/D", "B", "Em", "Am", "B7", "Em"], pick(n, "harp", 0, 8, 4, vel_min=0.8), 8,
                   "豎琴旋律，底下是八分音符的分解和弦。")
    # 桌寵程式裡的兩首（l2d_pet.pyw）
    lull = [("D", (69, 78, 81)), ("Bm", (71, 74, 78)), ("G", (67, 71, 74)), ("A", (76, 73, 69)),
            ("D", (78, 81, 86)), ("Bm", (86, 83, 78)), ("G", (79, 76, 74)), ("D", (74, None, None))]
    notes = []
    for i, (_c, mel) in enumerate(lull):
        for k, m in enumerate(mel):
            if m:
                notes.append((i * 3 + k, m, 1 if k < 2 or mel[2] else 3))
    doc += section("月光搖籃曲", "桌面上的她彈豎琴", "D", "D 大調", 84, 3, [c for c, _ in lull], notes, 8, "豎琴旋律，伴奏是六個八分音符的分解和弦。")
    solo = [[(0, 74, 1), (1, 73, 1), (2, 71, 2)], [(0, 71, 1), (1, 74, 1), (2, 79, 1.5), (3.5, 78, 0.5)],
            [(0, 76, 2), (2, 74, 1), (3, 73, 1)], [(0, 73, 3), (3, 70, 1)],
            [(0, 71, 1), (1, 78, 1), (2, 76, 1), (3, 74, 1)], [(0, 73, 1.5), (1.5, 74, 0.5), (2, 76, 2)],
            [(0, 79, 1), (1, 78, 1), (2, 76, 1), (3, 73, 1)], [(0, 71, 4)]]
    notes = [(i * 4 + b, m, d) for i, bar in enumerate(solo) for b, m, d in bar]
    doc += section("月下獨舞", "桌面上的她跳舞", "D", "B 小調（以 1=D 記譜，6＝B）", 96, 4,
                   ["Bm", "G", "Em", "F#", "Bm", "D/A", "Em", "F#"], notes, 8, "音樂盒旋律，底下是豎琴分解和弦與低音。")
    OUT.write_text("\n".join(doc), encoding="utf-8")
    print(f"簡譜：{OUT}")


if __name__ == "__main__":
    main()
