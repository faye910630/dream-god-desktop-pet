"""
朵莉姆的原創配樂（全部程式作曲＋合成）

曲目                     用途                          風格
valley   無夢之谷        Unity 月光花山谷              D 多利安、66 BPM，鋼片琴＋豎琴＋襯底＋大提琴，神秘夢境
cloud    雲端之夢        Unity 小遊戲「雲端之夢」      F 利地安、100 BPM，往上飄的琶音與明亮旋律
stars    星屑之詩        Unity 小遊戲「接星星」        D 大調 3/4、80 BPM，鋼片琴與豎琴，安靜往下落的旋律
dance_*  月下舞步三首    Unity 跳舞節奏遊戲            幽谷中的回聲／夢境之後／星星睡去的夜：安靜、憂傷、空洞
shooter  夢泡泡進行曲    Unity 小遊戲「夢泡泡射擊」    D 小調、150 BPM，十六分音符琶音＋鼓，緊湊但仍是夢的音色
harp_*   豎琴小品        桌面上的她彈豎琴時隨機選一首  星夜圓舞曲（3/4）、月光花夜曲（E 小調）

輸出
  assets/music/<曲名>.mid                          標準 MIDI（可用任何編曲軟體打開修改）
  unity/.../Resources/Audio/bgm_<曲名>.wav          合成＋殘響，尾音折回開頭可無縫循環
  assets/music/harp_pieces.json                      豎琴小品的音符（桌寵載入時用自己的豎琴音色合成，撥弦動畫跟著音符走）

python tools/compose_music.py
"""
from __future__ import annotations

import json
import random
import struct
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent.parent
SR = 22050
MUSIC = ROOT / "assets" / "music"
AUDIO = ROOT / "unity" / "DreamGodGames" / "Assets" / "Resources" / "Audio"

# 樂器：MIDI 通道與 General MIDI 音色
GM = {"celesta": (0, 8), "harp": (1, 46), "pad": (2, 89), "cello": (3, 42), "bell": (4, 14), "box": (5, 10),
      "pizz": (6, 45), "lead": (7, 81), "drum": (9, 0)}
GAIN = {"celesta": 0.55, "harp": 0.42, "pad": 0.22, "cello": 0.5, "bell": 0.4, "box": 0.45, "pizz": 0.5,
        "lead": 0.32, "drum": 0.6}


class Song:
    def __init__(self, name, title, bpm, beats_per_bar=4):
        self.name, self.title, self.bpm, self.bpb = name, title, bpm, beats_per_bar
        self.ev = {k: [] for k in GM}
        self.length = 0.0

    def n(self, kind, beat, m, dur, vel):
        self.ev[kind].append((beat, m, dur, vel))
        self.length = max(self.length, beat + dur)


# ---------------------------------------------------------------- 無夢之谷（山谷）
def song_valley():
    s = Song("valley", "無夢之谷", 66)
    A = [(38, (53, 57, 60, 64)), (34, (50, 53, 57, 64)), (43, (46, 50, 53, 57)), (45, (50, 52, 55, 57)),
         (41, (52, 57, 60, 64)), (40, (48, 55, 59, 64)), (34, (50, 53, 57, 64)), (45, (49, 52, 55, 57))]
    B = [(39, (50, 55, 58, 62)), (38, (53, 57, 60, 64)), (34, (49, 53, 55, 61)), (36, (53, 57, 60, 64)),
         (43, (46, 50, 53, 57)), (39, (50, 55, 58, 62)), (45, (50, 52, 55, 57)), (45, (49, 52, 55, 58))]
    mel = [
        [(0, 81, 1.5), (1.5, 88, 0.5), (2, 86, 2)], [(0, 77, 1), (1, 81, 1), (2, 88, 2)],
        [(0, 86, 1.5), (1.5, 84, 0.5), (2, 81, 1), (3, 82, 1)], [(0, 81, 2), (2, 79, 1), (3, 76, 1)],
        [(0, 84, 1), (1, 88, 1), (2, 91, 1.5), (3.5, 88, 0.5)], [(0, 86, 3), (3, 83, 1)],
        [(0, 81, 1), (1, 88, 1), (2, 86, 1), (3, 84, 1)], [(0, 85, 2), (2, 81, 2)],
        [(0, 79, 1), (1, 82, 1), (2, 86, 1), (3, 93, 1)], [(0, 89, 2), (2, 88, 2)],
        [(0, 85, 1.5), (1.5, 89, 0.5), (2, 91, 2)], [(0, 93, 2), (2, 89, 1), (3, 84, 1)],
        [(0, 82, 1), (1, 86, 1), (2, 89, 1), (3, 93, 1)], [(0, 91, 2), (2, 86, 2)],
        [(0, 88, 1), (1, 86, 1), (2, 81, 2)], [(0, 82, 1), (1, 85, 1), (2, 88, 1), (3, 91, 1)],
    ]
    rng = random.Random(20261130)
    for bar, (bass, pad) in enumerate((A + B) * 2):
        b0, second = bar * 4, bar >= 16
        for m in pad:
            s.n("pad", b0, m, 4, 0.32)
        s.n("cello", b0, bass, 2.0 if second else 4.0, 0.55)
        if second:
            s.n("cello", b0 + 2, bass + 7, 2.0, 0.45)
        if bar >= 8:
            for k, m in enumerate([bass + 12, pad[0], pad[1], pad[2], pad[3], pad[2], pad[1], pad[0]]):
                s.n("harp", b0 + k * 0.5, m, 0.5, 0.30 if k else 0.38)
        for beat, m, dur in mel[bar % 16]:  # 旋律整體降八度（原本太高、刺耳）
            if second and bar < 24:
                s.n("harp", b0 + beat, m - 12, dur, 0.62)
            else:
                s.n("celesta", b0 + beat, m - 12, dur, 0.5)
                if second:
                    s.n("celesta", b0 + beat + 0.75, m - 12, dur * 0.5, 0.12)  # 遠處的回聲
        if rng.random() < 0.45:
            s.n("bell", b0 + rng.choice([1.5, 2.5, 3.5]), rng.choice([74, 76, 81, 84, 86]), 1, 0.12)
    s.length = 32 * 4
    return s


# ---------------------------------------------------------------- 雲端之夢
def song_cloud():
    s = Song("cloud", "雲端之夢", 100)
    ch = [(41, (57, 60, 64, 67)), (41, (55, 59, 62, 67)), (40, (55, 59, 62, 64)), (45, (55, 60, 64, 67)),
          (38, (53, 57, 60, 65)), (43, (55, 60, 62, 67)), (46, (53, 57, 62, 65)), (48, (55, 60, 64, 67))]
    mel = [
        [(0, 72, 1), (1, 76, 1), (2, 79, 1.5), (3.5, 81, 0.5)], [(0, 83, 2), (2, 81, 1), (3, 79, 1)],
        [(0, 79, 1.5), (1.5, 76, 0.5), (2, 74, 2)], [(0, 76, 1), (1, 72, 1), (2, 69, 2)],
        [(0, 74, 1), (1, 77, 1), (2, 81, 1.5), (3.5, 79, 0.5)], [(0, 79, 3), (3, 74, 1)],
        [(0, 77, 1), (1, 81, 1), (2, 84, 1), (3, 86, 1)], [(0, 84, 4)],
    ]
    for bar in range(16):
        bass, pad = ch[bar % 8]
        b0, second = bar * 4, bar >= 8
        for m in pad:
            s.n("pad", b0, m, 4, 0.22)
        for k in (0, 2):
            s.n("pizz", b0 + k, bass if k == 0 else bass + 7, 0.5, 0.5)
        arp = [bass + 12, pad[0], pad[1], pad[2], pad[3], pad[2] + 12, pad[3] + 12, pad[1] + 12]
        for k, m in enumerate(arp):
            s.n("harp", b0 + k * 0.5, m, 0.5, 0.26)
        for beat, m, dur in mel[bar % 8]:
            s.n("celesta", b0 + beat, m + (12 if second and bar % 8 >= 4 else 0), dur, 0.55)
            if second:
                s.n("bell", b0 + beat + 0.5, m + 12, 0.5, 0.12)
    s.length = 64
    return s


# ---------------------------------------------------------------- 星屑之詩（接星星）
def song_stars():
    """星屑之詩：D 大調 3/4、80 BPM，鋼片琴與豎琴，安靜地往下落的旋律。"""
    s = Song("stars", "星屑之詩", 80, 3)
    ch = [(38, (54, 57, 62)), (47, (54, 59, 62)), (43, (55, 59, 62)), (45, (52, 57, 61)),
          (42, (54, 57, 61)), (47, (54, 59, 62)), (40, (55, 59, 64)), (45, (55, 57, 61))]
    mel = [
        [(0, 78, 2), (2, 76, 1)], [(0, 74, 1.5), (1.5, 73, 0.5), (2, 71, 1)], [(0, 71, 1), (1, 74, 1), (2, 79, 1)],
        [(0, 76, 3)], [(0, 81, 2), (2, 78, 1)], [(0, 78, 1), (1, 76, 1), (2, 74, 1)],
        [(0, 71, 1.5), (1.5, 74, 0.5), (2, 76, 1)], [(0, 73, 3)],
    ]
    rng = random.Random(7)
    for bar in range(16):
        bass, pad = ch[bar % 8]
        b0 = bar * 3
        for m in pad:
            s.n("pad", b0, m, 3, 0.18)
        s.n("harp", b0, bass, 1, 0.42)
        for k, m in enumerate((pad[0] + 12, pad[1] + 12, pad[2] + 12, pad[1] + 12)):
            s.n("harp", b0 + 1 + k * 0.5, m, 0.5, 0.2)
        for beat, m, dur in mel[bar % 8]:
            s.n("celesta", b0 + beat, m + (12 if bar >= 8 and bar % 8 < 4 else 0), dur, 0.55)
        if rng.random() < 0.6:
            s.n("bell", b0 + rng.choice([0.5, 1.5, 2.5]), rng.choice([90, 93, 95, 98, 102]), 0.5, 0.12)
    s.length = 48
    return s


# ---------------------------------------------------------------- 夢泡泡進行曲（射擊）
def song_shooter():
    s = Song("shooter", "夢泡泡進行曲", 150)
    ch = [(38, (62, 65, 69)), (34, (58, 62, 65)), (36, (60, 64, 67)), (33, (57, 60, 64)),
          (38, (62, 65, 69)), (34, (58, 62, 65)), (31, (58, 62, 67)), (33, (57, 61, 64))]
    mel = [
        [(0, 74, 1.5), (1.5, 77, 0.5), (2, 81, 1), (3, 79, 0.5), (3.5, 77, 0.5)],
        [(0, 77, 1), (1, 74, 1), (2, 70, 2)],
        [(0, 72, 1.5), (1.5, 76, 0.5), (2, 79, 1), (3, 81, 0.5), (3.5, 79, 0.5)],
        [(0, 76, 3), (3, 72, 1)],
        [(0, 74, 1.5), (1.5, 77, 0.5), (2, 81, 1), (3, 86, 1)],
        [(0, 84, 1), (1, 82, 1), (2, 81, 2)],
        [(0, 79, 1), (1, 82, 1), (2, 86, 1), (3, 84, 1)],
        [(0, 85, 2), (2, 81, 1), (3, 76, 1)],
    ]
    for bar in range(16):
        bass, pad = ch[bar % 8]
        b0, second = bar * 4, bar >= 8
        for m in pad:
            s.n("pad", b0, m, 4, 0.2)
        for k in range(8):  # 低音八分音符
            s.n("cello", b0 + k * 0.5, bass + (12 if k % 2 else 0), 0.45, 0.5)
        pat = [0, 1, 2, 1]
        for k in range(16):  # 十六分音符琶音
            s.n("box", b0 + k * 0.25, pad[pat[k % 4]] + 12, 0.25, 0.22 if k % 4 else 0.3)
        for beat, m, dur in mel[bar % 8]:
            s.n("lead", b0 + beat, m, dur, 0.6)
            if second:
                s.n("lead", b0 + beat, m - 3 if m % 12 in (2, 9) else m - 4, dur, 0.3)
        for k in range(8):  # 鼓：大鼓 36、小鼓 38、腳踏鈸 42
            beat = b0 + k * 0.5
            if k in (0, 4, 7):
                s.n("drum", beat, 36, 0.25, 0.9)
            if k in (2, 6):
                s.n("drum", beat, 38, 0.25, 0.7)
            s.n("drum", beat, 42, 0.25, 0.35)
    s.length = 64
    return s


# ---------------------------------------------------------------- 豎琴小品（桌面上的她彈）
def harp_waltz():
    """星夜圓舞曲：A 小調 3/4、96 BPM。"""
    s = Song("harp_waltz", "星夜圓舞曲", 96, 3)
    ch = [(45, (57, 60, 64)), (41, (57, 60, 65)), (48, (55, 60, 64)), (43, (55, 59, 62)),
          (45, (57, 60, 64)), (38, (57, 62, 65)), (40, (56, 59, 64)), (40, (56, 59, 62))]
    mel = [
        [(0, 76, 2), (2, 79, 1)], [(0, 77, 1.5), (1.5, 76, 0.5), (2, 74, 1)], [(0, 72, 2), (2, 76, 1)],
        [(0, 74, 3)], [(0, 81, 2), (2, 84, 1)], [(0, 83, 1), (1, 81, 1), (2, 77, 1)],
        [(0, 80, 1.5), (1.5, 81, 0.5), (2, 83, 1)], [(0, 76, 3)],
    ]
    for rep in range(2):
        for i in range(8):
            bar = rep * 8 + i
            bass, pad = ch[i]
            b0 = bar * 3
            s.n("harp", b0, bass, 1, 0.5)
            for k in (1, 2):
                for m in pad:
                    s.n("harp", b0 + k, m, 1, 0.22)
            for beat, m, dur in mel[i]:
                s.n("harp", b0 + beat, m + (12 if rep and i < 4 else 0), dur, 0.8)
    s.n("harp", 48, 45, 3, 0.5)
    s.n("harp", 48, 69, 3, 0.7)
    return s


def harp_nocturne():
    """月光花夜曲：E 小調 4/4、72 BPM，分解和弦上的長旋律。"""
    s = Song("harp_nocturne", "月光花夜曲", 72)
    ch = [(40, (52, 55, 59, 64)), (36, (52, 55, 60, 64)), (43, (50, 55, 59, 62)), (47, (51, 54, 59, 63)),
          (40, (52, 55, 59, 64)), (45, (52, 57, 60, 64)), (47, (51, 54, 57, 63)), (40, (52, 55, 59, 64))]
    mel = [
        [(0, 79, 2), (2, 78, 1), (3, 76, 1)], [(0, 76, 3), (3, 79, 1)], [(0, 83, 2), (2, 81, 1), (3, 79, 1)],
        [(0, 78, 4)], [(0, 76, 1), (1, 79, 1), (2, 84, 2)], [(0, 83, 1.5), (1.5, 81, 0.5), (2, 79, 2)],
        [(0, 78, 1), (1, 79, 1), (2, 81, 1), (3, 75, 1)], [(0, 76, 4)],
    ]
    for i in range(8):
        bass, pad = ch[i]
        b0 = i * 4
        arp = [bass, pad[0], pad[1], pad[2], pad[3], pad[2], pad[1], pad[0]]
        for k, m in enumerate(arp):
            s.n("harp", b0 + k * 0.5, m, 0.5, 0.42 if k == 0 else 0.26)
        for beat, m, dur in mel[i]:
            s.n("harp", b0 + beat, m, dur, 0.82)
    return s


# ---------------------------------------------------------------- 月下舞步（跳舞節奏遊戲）：安靜、憂傷、空洞
DANCE_SONGS = [
    ("empty_room", "幽谷中的回聲", 88, "……山谷很深，回聲走得很遠。",
     [(40, (52, 55, 59, 64)), (36, (52, 55, 59, 64)), (45, (52, 55, 60, 64)), (47, (52, 54, 59, 64)),
      (40, (52, 55, 59, 64)), (38, (50, 55, 59, 62)), (36, (52, 55, 59, 64)), (47, (51, 54, 59, 63))],
     [[(0, 71, 1), (1, 74, 1), (2, 76, 2)], [(0, 79, 1), (1, 76, 1), (2, 74, 1), (3, 71, 1)],
      [(0, 72, 1.5), (1.5, 74, 0.5), (2, 76, 1), (3, 79, 1)], [(0, 78, 2), (2, 76, 1), (3, 74, 1)],
      [(0, 71, 1), (1, 71, 1), (2, 76, 1), (3, 79, 1)], [(0, 81, 2), (2, 79, 1), (3, 78, 1)],
      [(0, 76, 1), (1, 72, 1), (2, 71, 1), (3, 69, 1)], [(0, 71, 3), (3, 75, 1)]]),
    ("platform", "夢境之後", 100, "……醒來以後，夢還留著一點光。",
     [(35, (54, 59, 62, 66)), (43, (55, 59, 62, 67)), (38, (54, 57, 62, 66)), (45, (52, 57, 61, 64)),
      (35, (54, 59, 62, 66)), (40, (55, 59, 64, 67)), (42, (54, 59, 61, 66)), (42, (54, 58, 61, 66))],
     [[(0, 74, 0.5), (0.5, 73, 0.5), (1, 71, 1), (2, 66, 1), (3, 71, 1)], [(0, 74, 1), (1, 76, 1), (2, 78, 2)],
      [(0, 78, 0.5), (0.5, 76, 0.5), (1, 74, 1), (2, 73, 1), (3, 69, 1)], [(0, 73, 2), (2, 71, 1), (3, 73, 1)],
      [(0, 74, 1), (1, 78, 1), (2, 83, 1), (3, 81, 1)], [(0, 79, 2), (2, 78, 1), (3, 76, 1)],
      [(0, 74, 1), (1, 73, 1), (2, 71, 1), (3, 73, 1)], [(0, 70, 3), (3, 73, 1)]]),
    ("sleeping_star", "星星睡去的夜", 80, "……星星睡著了，所以天這麼暗。",
     [(42, (57, 61, 64, 69)), (38, (57, 61, 62, 66)), (35, (57, 59, 62, 66)), (37, (56, 59, 61, 66)),
      (45, (57, 61, 64, 69)), (40, (56, 59, 64, 68)), (38, (57, 61, 62, 66)), (37, (56, 61, 65, 68))],
     [[(0, 73, 2), (2, 76, 1), (3, 78, 1)], [(0, 81, 1.5), (1.5, 78, 0.5), (2, 76, 2)],
      [(0, 74, 1), (1, 76, 1), (2, 78, 1), (3, 81, 1)], [(0, 80, 3), (3, 76, 1)],
      [(0, 76, 1), (1, 78, 1), (2, 81, 1), (3, 85, 1)], [(0, 83, 2), (2, 80, 1), (3, 76, 1)],
      [(0, 78, 1), (1, 76, 1), (2, 74, 1), (3, 73, 1)], [(0, 73, 3), (3, 77, 1)]]),
]


def dance_song(name, title, bpm, chords, mel):
    """前奏 2 小節＋旋律三遍（第一遍鋼片琴、第二遍豎琴、第三遍高八度）＋尾聲 2 小節。回傳 (Song, 譜面)。"""
    s = Song(name, title, bpm)
    rng = random.Random(name)
    chart = []
    prev, side = None, 0
    bars = 2 + 24 + 2
    for bar in range(bars):
        b0 = bar * 4
        bass, pad = chords[(bar - 2) % 8] if 2 <= bar < 26 else chords[0]
        for m in pad:
            s.n("pad", b0, m, 4, 0.2 if 2 <= bar < 26 else 0.26)
        s.n("cello", b0, bass, 4, 0.4)
        for k, m in enumerate([pad[0], pad[1], pad[2], pad[3]] * 2):
            s.n("harp", b0 + k * 0.5, m + (12 if k >= 4 else 0), 0.5, 0.16)
        if 2 <= bar < 26:  # 很輕的脈動，讓人跟得上拍子
            s.n("drum", b0, 36, 0.25, 0.4)
            s.n("drum", b0 + 2, 36, 0.25, 0.32)
            for k in range(4):
                s.n("drum", b0 + k + 0.5, 42, 0.25, 0.12)
            rep = (bar - 2) // 8
            for beat, m, dur in mel[(bar - 2) % 8]:
                mm = m + (12 if rep == 2 else 0)
                if rep == 0:
                    s.n("celesta", b0 + beat, mm, dur, 0.55)
                else:
                    s.n("harp", b0 + beat, mm, dur, 0.6)
                    s.n("bell", b0 + beat, mm + 12, dur, 0.1)
                # 譜面：旋律往上跳＝↑、往下＝↓，小幅度移動＝←→
                if prev is None or m == prev:
                    d = 3 if side else 0
                    side ^= 1
                elif m - prev >= 3:
                    d = 2
                elif m - prev <= -3:
                    d = 1
                else:
                    d = 3 if m > prev else 0
                prev = m
                chart.append([round((b0 + beat) * 60 / bpm, 4), d])
                if rep >= 1 and dur >= 2:  # 長音中間補一拍
                    chart.append([round((b0 + beat + 1) * 60 / bpm, 4), rng.randrange(4)])
        elif bar >= 26:
            if rng.random() < 0.8:
                s.n("bell", b0 + 1.5, rng.choice([86, 88, 93]), 1, 0.12)
    s.length = bars * 4
    chart.sort()
    return s, chart


# ---------------------------------------------------------------- MIDI 輸出
# ---------------------------------------------------------------- 綿羊搖籃曲（數綿羊・入夢）
def song_sheep():
    """綿羊搖籃曲：F 大調 3/4、60 BPM，音樂盒＋鋼片琴＋柔和襯底，慢慢往下沉的搖籃曲。"""
    s = Song("sheep", "綿羊搖籃曲", 60, 3)
    ch = [(41, (53, 57, 60)), (40, (52, 55, 60)), (38, (53, 57, 62)), (34, (50, 53, 58)),
          (41, (53, 57, 60)), (43, (50, 55, 58)), (36, (52, 55, 60)), (41, (53, 57, 60))]
    mel = [
        [(0, 72, 1), (1, 69, 1), (2, 65, 1)], [(0, 67, 2), (2, 64, 1)], [(0, 69, 1), (1, 74, 1), (2, 72, 1)],
        [(0, 70, 3)], [(0, 72, 1), (1, 77, 1), (2, 76, 1)], [(0, 74, 2), (2, 70, 1)],
        [(0, 72, 1), (1, 67, 1), (2, 64, 1)], [(0, 65, 3)],
    ]
    for bar in range(16):
        bass, pad = ch[bar % 8]
        b0 = bar * 3
        for m in pad:
            s.n("pad", b0, m, 3, 0.16)
        s.n("cello", b0, bass, 3, 0.25)
        for k, m in enumerate(pad[1:] + (pad[0] + 12,)):
            s.n("celesta", b0 + 1 + k * 0.66, m + 12, 0.6, 0.18)
        for beat, m, dur in mel[bar % 8]:
            s.n("box", b0 + beat, m + (12 if bar >= 8 and bar % 8 in (0, 4) else 0), dur, 0.5)
    s.length = 48
    return s


# ---------------------------------------------------------------- 月光導流（解謎）
def song_light():
    """月光導流：A 利地安、76 BPM，鋼片琴琶音＋襯底＋零星鈴聲，神秘、安靜、讓人專心。"""
    s = Song("light", "月光導流", 76)
    ch = [(45, (56, 61, 64, 68)), (45, (59, 63, 66, 68)), (42, (57, 61, 64, 66)), (38, (57, 61, 62, 66)),
          (45, (56, 61, 64, 68)), (47, (59, 63, 66, 71)), (40, (56, 59, 64, 68)), (45, (57, 61, 63, 68))]
    mel = [
        [(0, 80, 2), (2, 83, 2)], [(0, 87, 3), (3, 85, 1)], [(0, 81, 2), (2, 78, 2)], [(0, 81, 4)],
        [(0, 80, 1), (1, 83, 1), (2, 85, 2)], [(0, 87, 2), (2, 90, 2)], [(0, 88, 2), (2, 83, 2)], [(0, 85, 4)],
    ]
    rng = random.Random(11)
    for bar in range(16):
        bass, pad = ch[bar % 8]
        b0 = bar * 4
        for m in pad:
            s.n("pad", b0, m, 4, 0.17)
        s.n("cello", b0, bass, 4, 0.22)
        for k in range(8):
            m = pad[[0, 1, 2, 3, 2, 1, 2, 3][k]] + 12
            s.n("celesta", b0 + k * 0.5, m, 0.5, 0.16 + (0.06 if k % 4 == 0 else 0))
        if bar >= 4:
            for beat, m, dur in mel[bar % 8]:
                s.n("bell", b0 + beat, m, dur, 0.3)
        if rng.random() < 0.5:
            s.n("bell", b0 + rng.choice([1.5, 2.5, 3.5]), rng.choice([93, 95, 97, 100]), 0.5, 0.1)
    s.length = 64
    return s


# ---------------------------------------------------------------- 夜湖（釣星星）
def song_fish():
    """夜湖：E 小調、84 BPM，豎琴的水波琶音＋大提琴長音＋鋼片琴，靜靜等星星上鉤。"""
    s = Song("fish", "夜湖", 84)
    ch = [(40, (52, 55, 59)), (36, (52, 55, 59)), (43, (55, 59, 62)), (38, (54, 57, 62)),
          (40, (52, 55, 59)), (45, (52, 57, 60)), (36, (55, 60, 64)), (35, (54, 59, 63))]
    mel = [
        [(0, 76, 3), (3, 74, 1)], [(0, 71, 2), (2, 72, 2)], [(0, 74, 1.5), (1.5, 71, 0.5), (2, 67, 2)], [(0, 69, 4)],
        [(0, 76, 2), (2, 79, 2)], [(0, 81, 3), (3, 79, 1)], [(0, 76, 2), (2, 74, 2)], [(0, 75, 4)],
    ]
    for bar in range(16):
        bass, tri = ch[bar % 8]
        b0 = bar * 4
        s.n("cello", b0, bass, 4, 0.32)
        s.n("pad", b0, tri[0], 4, 0.12)
        s.n("pad", b0, tri[2], 4, 0.12)
        for k in range(8):  # 水波：上行再下行的琶音
            m = (tri[0], tri[1], tri[2], tri[0] + 12, tri[2] + 12, tri[0] + 12, tri[2], tri[1])[k]
            s.n("harp", b0 + k * 0.5, m, 0.5, 0.2)
        if bar >= 2:
            for beat, m, dur in mel[bar % 8]:
                s.n("celesta", b0 + beat, m, dur, 0.42)
    s.length = 64
    return s


# ---------------------------------------------------------------- 星星糖工坊（打包）
def song_candy():
    """星星糖工坊：C 大調、126 BPM，撥奏低音＋音樂盒旋律＋鋼片琴點綴＋輕快的鼓，工坊裡叮叮咚咚的忙碌感。"""
    s = Song("candy", "星星糖工坊", 126)
    ch = [(48, (60, 64, 67)), (45, (57, 60, 64)), (41, (57, 60, 65)), (43, (55, 59, 62)),
          (48, (60, 64, 67)), (40, (55, 59, 64)), (41, (57, 60, 65)), (43, (55, 59, 62))]
    mel = [
        [(0, 76, 0.5), (0.5, 79, 0.5), (1, 84, 1), (2, 83, 0.5), (2.5, 81, 0.5), (3, 79, 1)],
        [(0, 81, 1), (1, 76, 0.5), (1.5, 77, 0.5), (2, 79, 2)],
        [(0, 77, 0.5), (0.5, 81, 0.5), (1, 84, 1), (2, 86, 0.5), (2.5, 84, 0.5), (3, 81, 1)],
        [(0, 79, 1.5), (1.5, 77, 0.5), (2, 74, 2)],
        [(0, 76, 0.5), (0.5, 79, 0.5), (1, 84, 1), (2, 88, 1), (3, 86, 1)],
        [(0, 84, 1), (1, 83, 0.5), (1.5, 81, 0.5), (2, 79, 2)],
        [(0, 77, 0.5), (0.5, 79, 0.5), (1, 81, 1), (2, 83, 1), (3, 86, 1)],
        [(0, 84, 3)],
    ]
    for bar in range(16):
        bass, tri = ch[bar % 8]
        b0 = bar * 4
        for k in range(4):  # 撥奏低音：根音、五度交替
            s.n("pizz", b0 + k, bass + (7 if k % 2 else 0), 0.5, 0.5)
        for k in (0.5, 1.5, 2.5, 3.5):  # 反拍的和弦
            for m in tri:
                s.n("pizz", b0 + k, m, 0.25, 0.15)
        for beat, m, dur in mel[bar % 8]:
            s.n("box", b0 + beat, m + (12 if bar >= 8 and bar % 2 == 0 else 0), dur, 0.48)
        s.n("celesta", b0 + 3.5, tri[2] + 24, 0.5, 0.18)  # 糖掉進罐子的「叮」
        if bar >= 2:
            for k in range(4):
                s.n("drum", b0 + k, 36 if k % 2 == 0 else 38, 0.25, 0.55 if k % 2 == 0 else 0.38)
                s.n("drum", b0 + k + 0.5, 42, 0.25, 0.25)
    s.length = 64
    return s


NEW_SONGS = {"sheep": (song_sheep, 0.6, 3500), "light": (song_light, 0.65, 4000),
             "fish": (song_fish, 0.6, 4000), "candy": (song_candy, 0.35, 6500)}


def _vlq(n):
    out = [n & 0x7F]
    n >>= 7
    while n:
        out.append((n & 0x7F) | 0x80)
        n >>= 7
    return bytes(reversed(out))


def write_midi(s: Song, path: Path):
    tpq = 480
    tempo = int(60_000_000 / s.bpm)
    title = s.title.encode()
    chunks = [b"\x00\xff\x51\x03" + tempo.to_bytes(3, "big")
              + b"\x00\xff\x58\x04" + bytes([s.bpb, 2, 24, 8])
              + b"\x00\xff\x03" + _vlq(len(title)) + title + b"\x00\xff\x2f\x00"]
    for name, (ch, prog) in GM.items():
        notes = s.ev[name]
        if not notes:
            continue
        msgs = []
        for beat, m, dur, vel in notes:
            on, off = int(round(beat * tpq)), max(int(round((beat + dur) * tpq)) - 1, int(round(beat * tpq)) + 1)
            v = max(1, min(127, int(vel * 127)))
            msgs.append((on, 1, bytes([0x90 | ch, m, v])))
            msgs.append((off, 0, bytes([0x80 | ch, m, 0])))
        msgs.sort(key=lambda x: (x[0], x[1]))
        data = b"\x00\xff\x03" + _vlq(len(name)) + name.encode()
        if ch != 9:
            data += b"\x00" + bytes([0xC0 | ch, prog])
        data += b"\x00" + bytes([0xB0 | ch, 91, 90])
        last = 0
        for t, _o, msg in msgs:
            data += _vlq(t - last) + msg
            last = t
        chunks.append(data + b"\x00\xff\x2f\x00")
    out = b"MThd" + struct.pack(">IHHH", 6, 1, len(chunks), tpq)
    for c in chunks:
        out += b"MTrk" + struct.pack(">I", len(c)) + c
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(out)


# ---------------------------------------------------------------- 合成
def _f(m):
    return 440.0 * 2 ** ((m - 69) / 12)


def tone(kind, m, dur):
    f = _f(m)
    if kind == "drum":
        n = int(SR * 0.4)
        t = np.arange(n) / SR
        rng = np.random.default_rng(m)
        if m == 36:  # 大鼓：音高快速下滑的正弦
            return np.sin(2 * np.pi * (55 + 90 * np.exp(-t * 30)) * t) * np.exp(-t * 9) * 1.2
        if m == 38:  # 小鼓：噪音＋短音
            return (rng.standard_normal(n) * 0.5 + np.sin(2 * np.pi * 190 * t)) * np.exp(-t * 18) * 0.7
        return rng.standard_normal(n) * np.exp(-t * 60) * 0.35  # 腳踏鈸
    if kind == "pad":
        n = int(SR * (dur + 2.0))
        t = np.arange(n) / SR
        w = sum(np.sin(2 * np.pi * f * d * t + ph) for d, ph in ((0.996, 0), (1.0, 1.3), (1.004, 2.1)))
        w += 0.25 * np.sin(4 * np.pi * f * t)
        env = np.minimum(1, t / 1.0) * np.where(t < dur, 1.0, np.exp(-(t - dur) * 2.2))
        return w / 3 * env * (0.82 + 0.18 * np.sin(2 * np.pi * 0.23 * t))
    n = int(SR * (max(dur, 0.4) + 2.0))
    t = np.arange(n) / SR
    if kind in ("celesta", "bell"):
        w = np.sin(2 * np.pi * f * t) + 0.22 * np.sin(4 * np.pi * f * t) * np.exp(-t * 3) \
            + 0.05 * np.sin(2 * np.pi * f * 2.76 * t) * np.exp(-t * 8)
        env = np.exp(-t * (1.6 if kind == "celesta" else 1.1)) * np.minimum(1, t / 0.012)  # 起音放軟
    elif kind == "box":  # 音樂盒：清脆、短
        w = np.sin(2 * np.pi * f * t) + 0.35 * np.sin(2 * np.pi * f * 4 * t) * np.exp(-t * 8)
        env = np.exp(-t * 4.0)
    elif kind == "harp":
        w = np.sin(2 * np.pi * f * t) + 0.45 * np.sin(4 * np.pi * f * t) * np.exp(-t * 2) \
            + 0.15 * np.sin(6 * np.pi * f * t) * np.exp(-t * 4)
        env = np.exp(-t * 2.2)
    elif kind == "pizz":  # 撥奏低音
        w = np.sin(2 * np.pi * f * t) + 0.4 * np.sin(4 * np.pi * f * t) * np.exp(-t * 6)
        env = np.exp(-t * 7)
    elif kind == "lead":  # 柔和的方波主旋律（帶顫音）
        vib = 1 + 0.006 * np.sin(2 * np.pi * 5.5 * t) * np.minimum(1, t / 0.3)
        ph = 2 * np.pi * f * np.cumsum(vib) / SR
        w = np.sin(ph) + np.sin(3 * ph) / 3 * 0.6 + np.sin(5 * ph) / 5 * 0.4
        env = np.minimum(1, t / 0.02) * np.where(t < dur, 1.0, np.exp(-(t - dur) * 10))
    else:  # cello：慢起音、溫暖
        w = np.sin(2 * np.pi * f * t) + 0.3 * np.sin(4 * np.pi * f * t) + 0.12 * np.sin(6 * np.pi * f * t)
        env = np.minimum(1, t / 0.05) * np.where(t < dur, 1.0, np.exp(-(t - dur) * 6))
    return w * env * np.minimum(1, t / 0.004)


def render(s: Song, reverb=0.55, loop=True, lowpass=None):
    beat_s = 60.0 / s.bpm
    total = int(SR * s.length * beat_s)
    buf = np.zeros(total + SR * 6)
    for name, notes in s.ev.items():
        for beat, m, dur, vel in notes:
            st = int(SR * beat * beat_s)
            w = tone(name, m, dur * beat_s) * vel * GAIN[name]
            end = min(buf.size, st + w.size)
            buf[st:end] += w[:end - st]
    if lowpass:  # 柔和的低通（去掉刺耳的高頻）
        n0 = 1 << (buf.size - 1).bit_length()
        spec = np.fft.rfft(buf, n0)
        fr = np.fft.rfftfreq(n0, 1 / SR)
        buf = np.fft.irfft(spec / (1 + (fr / lowpass) ** 4), n0)[: buf.size]
    rng = np.random.default_rng(7)
    L = int(SR * 2.8)
    tt = np.arange(L) / SR
    out = []
    for _ch in range(2):  # 左右聲道用不同的殘響，空間感
        ir = rng.standard_normal(L) * np.exp(-tt * 2.3)
        ir[: int(SR * 0.02)] = 0
        ir /= np.abs(ir).sum() ** 0.5 * 9
        n = buf.size + L
        nfft = 1 << (n - 1).bit_length()
        wet = np.fft.irfft(np.fft.rfft(buf, nfft) * np.fft.rfft(ir, nfft), nfft)[:n]
        mix = np.concatenate([buf, np.zeros(L)]) * 0.8 + wet * reverb
        if loop:
            body = mix[:total].copy()
            tail = mix[total:]
            body[: min(tail.size, total)] += tail[:total]  # 無縫循環：尾音折回開頭
        else:
            body = mix[: total + SR * 3]
        out.append(body)
    st = np.stack(out, 1)
    st = st / max(1e-6, np.abs(st).max()) * 0.8
    return (st * 32767).astype(np.int16)


def write_wav(pcm, path: Path):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())


def main():
    import sys

    only = [a for a in sys.argv[1:] if not a.startswith("-")]
    if "--only" in sys.argv:  # 只輸出指定的曲子：python tools/compose_music.py --only sheep light fish candy
        for name in only:
            fn, reverb, lp = NEW_SONGS[name]
            s = fn()
            write_midi(s, MUSIC / f"{s.name}.mid")
            pcm = render(s, reverb, lowpass=lp)
            write_wav(pcm, AUDIO / f"bgm_{s.name}.wav")
            print(f"{s.title:<8} {pcm.shape[0] / SR:6.1f} 秒  -> bgm_{s.name}.wav / {s.name}.mid")
        return
    for fn, reverb, lp in ((song_valley, 0.7, 3000), (song_cloud, 0.45, 6000), (song_stars, 0.45, 4500),
                           (song_shooter, 0.3, 7000)):
        s = fn()
        write_midi(s, MUSIC / f"{s.name}.mid")
        pcm = render(s, reverb, lowpass=lp)
        write_wav(pcm, AUDIO / f"bgm_{s.name}.wav")
        print(f"{s.title:<8} {pcm.shape[0] / SR:6.1f} 秒  -> bgm_{s.name}.wav / {s.name}.mid")
    md = ROOT / "unity" / "MoonDance" / "Assets" / "Resources"   # 月下舞步是獨立的 Unity 專案
    dd = md / "Dance"
    dd.mkdir(parents=True, exist_ok=True)
    songs = []
    for name, title, bpm, desc, chords, mel in DANCE_SONGS:
        s, chart = dance_song(name, title, bpm, chords, mel)
        write_midi(s, MUSIC / f"dance_{name}.mid")
        pcm = render(s, 0.6, loop=False, lowpass=4000)
        write_wav(pcm, md / "Audio" / f"rhythm_{name}.wav")
        songs.append({"name": name, "title": title, "bpm": bpm, "desc": desc, "notes": chart})
        print(f"{title:<8} {pcm.shape[0] / SR:6.1f} 秒  {len(chart)} 個音符 -> rhythm_{name}.wav")
    (dd / "songs.json").write_text(json.dumps({"songs": songs}, ensure_ascii=False), encoding="utf-8")
    pieces = []
    for fn in (harp_waltz, harp_nocturne):
        s = fn()
        write_midi(s, MUSIC / f"{s.name}.mid")
        pieces.append({"name": s.name, "title": s.title, "bpm": s.bpm, "beats": s.length,
                       "events": [[b, m, d, "harp", v] for b, m, d, v in sorted(s.ev["harp"])]})
        print(f"{s.title:<8} 豎琴小品 -> {s.name}.mid")
    (MUSIC / "harp_pieces.json").write_text(json.dumps(pieces, ensure_ascii=False), encoding="utf-8")
    old = AUDIO / "valley_bgm.wav"
    if old.exists():
        old.unlink()
        Path(str(old) + ".meta").unlink(missing_ok=True)
    (MUSIC / "valley_bgm.mid").unlink(missing_ok=True)


if __name__ == "__main__":
    main()
