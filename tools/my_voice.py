"""
用你自己的聲音當朵莉姆的聲音：錄音小幫手＋把原聲加工成她的聲音。

  python tools/my_voice.py record          錄音小幫手（照 voice/lines.csv 一句一句錄）
  python tools/my_voice.py record --test   只錄測試句「晚上好，山谷的花開了，我很開心。」
  python tools/my_voice.py process         把 voice/raw/ 全部重新加工到 voice/recorded/（調參數後用）

加工（數值在 voice/my_voice.json，可以改）：
  年輕     音高與共振峰一起升高 semitones 個半音（重新取樣），先用 WSOLA 拉長，語速不會變快
  慢       slow：再額外放慢的倍率
  甜亮輕   2~4 kHz 提亮、250 Hz 以下減薄、約 1.1 kHz 一點鼻腔共鳴
  空洞     輕回聲＋空曠殘響，柔和低通

錄音用 Windows 內建的 MCI（winmm），不用安裝任何東西。原聲存在 voice/raw/，只留在這台電腦。
"""
from __future__ import annotations

import csv
import ctypes
import json
import sys
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent.parent
VOICE = ROOT / "voice"
RAW = VOICE / "raw"
REC = VOICE / "recorded"
CFG = VOICE / "my_voice.json"
TEST = ("T001", "晚上好，山谷的花開了，我很開心。")
DEFAULT = {"denoise": 1.6, "semitones": 4.0, "slow": 1.1, "presence": 1.0, "body_cut": 1.0, "nasal": 0.8, "echo": 0.55, "lowpass": 8000}
OUT_SR = 22050


def cfg():
    d = dict(DEFAULT)
    try:
        d.update(json.loads(CFG.read_text(encoding="utf-8")))
    except Exception:
        CFG.parent.mkdir(parents=True, exist_ok=True)
        CFG.write_text(json.dumps(DEFAULT, indent=2), encoding="utf-8")
    return d


# ---------------------------------------------------------------- 加工
def load(p):
    with wave.open(str(p), "rb") as wf:
        sr, ch, sw = wf.getframerate(), wf.getnchannels(), wf.getsampwidth()
        raw = wf.readframes(wf.getnframes())
    x = np.frombuffer(raw, {1: np.uint8, 2: np.int16, 4: np.int32}[sw]).astype(np.float64)
    x = (x - 128) / 128 if sw == 1 else x / (2 ** (8 * sw - 1))
    if ch > 1:
        x = x.reshape(-1, ch).mean(1)
    return x, sr


def trim(x, sr):
    e = np.convolve(x ** 2, np.ones(int(sr * 0.01)) / (sr * 0.01), "same")
    idx = np.nonzero(e > e.max() * 0.004)[0]
    return x[max(0, idx[0] - int(sr * 0.08)): idx[-1] + int(sr * 0.15)] if idx.size else x


def denoise(x, sr, strength=1.6):
    """頻譜減法降噪：用最安靜的音框估計背景雜訊，從每個頻率扣掉；再加雜訊閘（沒說話的地方靜音）。"""
    n, hop = 1024, 256
    if x.size < n * 4:
        return x
    pad = np.concatenate([np.zeros(n), x, np.zeros(n)])
    w = np.hanning(n)
    frames = np.lib.stride_tricks.sliding_window_view(pad, n)[::hop] * w
    X = np.fft.rfft(frames, axis=1)
    mag = np.abs(X)
    energy = mag.sum(1)
    quiet = mag[energy <= np.percentile(energy, 15)]
    noise = np.median(quiet, 0) if quiet.size else np.zeros(mag.shape[1])
    gain = np.clip(1 - strength * noise / np.maximum(mag, 1e-9), 0.05, 1)
    gain = np.apply_along_axis(lambda g: np.convolve(g, np.ones(3) / 3, "same"), 0, gain)  # 時間上平滑，避免「水聲」
    gate = (energy > np.percentile(energy, 15) * 3).astype(float)
    gate = np.convolve(gate, np.ones(9) / 9, "same")[:, None]
    Y = np.fft.irfft(X * gain * np.maximum(gate, 0.02), n, axis=1)
    out = np.zeros(pad.size)
    norm = np.zeros(pad.size)
    for i, fr in enumerate(Y):
        out[i * hop:i * hop + n] += fr * w
        norm[i * hop:i * hop + n] += w ** 2
    return (out / np.maximum(norm, 1e-6))[n:n + x.size]


def wsola(x, rate, sr):
    """WSOLA 時間伸縮：rate>1 變長（變慢），音高不變。"""
    win = int(sr * 0.04)
    hop_out = win // 2
    hop_in = hop_out / rate
    tol = int(sr * 0.01)
    w = np.hanning(win)
    n_out = int(x.size * rate) + win
    y = np.zeros(n_out)
    norm = np.zeros(n_out)
    prev = 0
    pos_out = 0
    k = 0
    while True:
        target = int(k * hop_in)
        if target + win + tol >= x.size or pos_out + win >= n_out:
            break
        if k == 0:
            best = target
        else:
            ref = x[prev + hop_out: prev + hop_out + win]
            lo, hi = max(0, target - tol), min(x.size - win, target + tol)
            cands = np.arange(lo, hi)
            if ref.size < win or cands.size == 0:
                best = target
            else:
                scores = [np.dot(ref, x[c:c + win]) for c in cands[::4]]
                best = int(cands[::4][int(np.argmax(scores))])
        y[pos_out:pos_out + win] += x[best:best + win] * w
        norm[pos_out:pos_out + win] += w
        prev = best
        pos_out += hop_out
        k += 1
    return y[:pos_out] / np.maximum(norm[:pos_out], 1e-3)


def eq(x, sr, presence, body_cut, nasal):
    n = 1 << (x.size - 1).bit_length()
    f = np.fft.rfftfreq(n, 1 / sr)
    g = (1 + 0.9 * presence * np.exp(-((f - 3000) / 1100) ** 2)) \
        * (1 + 0.35 * nasal * np.exp(-((f - 1100) / 250) ** 2)) \
        / (1 + 0.6 * body_cut * (250 / np.maximum(f, 20)) ** 2)
    return np.fft.irfft(np.fft.rfft(x, n) * g, n)[: x.size]


def her_voice(x, sr, c):
    """你的原聲 → 朵莉姆：拉長（保持慢）→ 重新取樣升調（音高＋共振峰）→ 甜亮輕 EQ → 空洞殘響。"""
    x = x / max(1e-6, np.abs(x).max()) * 0.9  # 先把音量拉起來
    x = denoise(x, sr, c.get("denoise", 1.6))
    x = trim(x, sr)
    ratio = 2 ** (c["semitones"] / 12)
    x = wsola(x, ratio * c["slow"], sr)  # 先拉長，升調後的長度＝原本 × slow
    x = np.interp(np.arange(0, x.size - 1, ratio * sr / OUT_SR), np.arange(x.size), x)
    x = eq(x, OUT_SR, c["presence"], c["body_cut"], c["nasal"])
    x = np.concatenate([np.zeros(int(OUT_SR * 0.05)), x, np.zeros(int(OUT_SR * 1.0))])
    out = x.copy()
    for delay, g in ((0.12, 0.24), (0.25, 0.12), (0.39, 0.05)):
        d = int(OUT_SR * delay)
        out[d:] += x[:-d] * g * c["echo"]
    L = int(OUT_SR * 0.9)
    tt = np.arange(L) / OUT_SR
    ir = np.random.default_rng(5).standard_normal(L) * np.exp(-tt * 5)
    ir[: int(OUT_SR * 0.02)] = 0
    n = 1 << (out.size + L - 1).bit_length()
    wet = np.fft.irfft(np.fft.rfft(out, n) * np.fft.rfft(ir / np.abs(ir).sum() * 7, n), n)[: out.size]
    y = out * 0.75 + wet * 0.45 * c["echo"]
    n2 = 1 << (y.size - 1).bit_length()
    fr = np.fft.rfftfreq(n2, 1 / OUT_SR)
    y = np.fft.irfft(np.fft.rfft(y, n2) / (1 + (fr / c["lowpass"]) ** 4), n2)[: y.size]
    y = y / max(1e-6, np.abs(y).max()) * 0.6
    return (y * 32767).astype(np.int16)


def save(p, pcm, sr=OUT_SR):
    p.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(p), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm.tobytes())


def process_one(name):
    x, sr = load(RAW / f"{name}.wav")
    out = REC / f"{name}.wav"
    save(out, her_voice(x, sr, cfg()))
    return out


def process_all():
    for p in sorted(RAW.glob("*.wav")):
        print(p.stem, process_one(p.stem))


# ---------------------------------------------------------------- 錄音小幫手（Tk＋MCI）
def recorder(test_only=False):
    import tkinter as tk

    winmm = ctypes.WinDLL("winmm")
    winmm.mciSendStringW.argtypes = [ctypes.c_wchar_p, ctypes.c_wchar_p, ctypes.c_uint, ctypes.c_void_p]

    def mci(cmd):
        return winmm.mciSendStringW(cmd, None, 0, None)

    lines = [TEST]
    if not test_only:
        with open(VOICE / "lines.csv", encoding="utf-8-sig") as f:
            lines += [(r["file"], r["text"]) for r in csv.DictReader(f)]
    st = {"i": 0, "rec": False}
    RAW.mkdir(parents=True, exist_ok=True)

    root = tk.Tk()
    root.title("朵莉姆 錄音小幫手")
    root.configure(bg="#0c0b14")
    root.attributes("-topmost", True)
    fnt = ("Microsoft JhengHei UI", 11)
    head = tk.Label(root, bg="#0c0b14", fg="#a8a2d0", font=fnt)
    head.pack(padx=16, pady=(12, 0), anchor="w")
    text = tk.Label(root, bg="#0c0b14", fg="#fff8ce", font=("Microsoft JhengHei UI", 20), wraplength=640, justify="left")
    text.pack(padx=16, pady=10, anchor="w")
    tip = tk.Label(root, bg="#0c0b14", fg="#eeeaff", font=fnt, justify="left",
                   text="「……」是開口前的停頓，括號裡的動作不用念。請慢慢地、平淡地、小聲一點說。")
    tip.pack(padx=16, anchor="w")
    status = tk.Label(root, bg="#0c0b14", fg="#d2beff", font=fnt)
    status.pack(padx=16, pady=8, anchor="w")
    row = tk.Frame(root, bg="#0c0b14")
    row.pack(padx=16, pady=(0, 14), anchor="w")

    def show():
        name, t = lines[st["i"]]
        done = (RAW / f"{name}.wav").exists()
        head.config(text=f"第 {st['i'] + 1} / {len(lines)} 句　{name}　" + ("（已錄）" if done else ""))
        text.config(text=t)
        status.config(text="空白鍵：開始／停止錄音　P：聽她的聲音　O：聽原聲　Enter／→：下一句　←：上一句")

    def toggle(_e=None):
        name, _t = lines[st["i"]]
        if not st["rec"]:
            mci("close rec")
            mci("open new type waveaudio alias rec")
            # 格式參數要一次給齊（只給一部分會被忽略，退回 11025 Hz 8-bit，雜訊很多）
            mci("set rec time format ms bitspersample 16 channels 1 samplespersec 44100 bytespersec 88200 alignment 2")
            mci("record rec")
            st["rec"] = True
            status.config(text="● 錄音中……（再按空白鍵停止）", fg="#ff9ab4")
            btn.config(text="■ 停止")
        else:
            mci("stop rec")
            path = RAW / f"{name}.wav"
            mci(f'save rec "{path}"')
            mci("close rec")
            st["rec"] = False
            btn.config(text="● 錄音")
            try:
                process_one(name)
                status.config(text="✓ 錄好了，正在播放她的聲音（P 再聽一次，O 聽原聲）", fg="#d2beff")
                play(REC / f"{name}.wav")
            except Exception as ex:
                status.config(text=f"加工失敗：{ex}", fg="#ff9ab4")
            show_done = head.cget("text")
            head.config(text=show_done.replace("（已錄）", "") + "（已錄）")

    def play(p):
        import winsound

        if p.exists():
            winsound.PlaySound(str(p), winsound.SND_FILENAME | winsound.SND_ASYNC)

    def move(d):
        if st["rec"]:
            toggle()
        st["i"] = max(0, min(len(lines) - 1, st["i"] + d))
        show()

    btn = tk.Button(row, text="● 錄音", command=toggle, bg="#2a2540", fg="#eeeaff", relief="flat", padx=14, font=fnt)
    btn.pack(side="left", padx=(0, 6))
    for label, fn in (("▶ 她的聲音", lambda: play(REC / f"{lines[st['i']][0]}.wav")),
                      ("▶ 原聲", lambda: play(RAW / f"{lines[st['i']][0]}.wav")),
                      ("← 上一句", lambda: move(-1)), ("下一句 →", lambda: move(1))):
        tk.Button(row, text=label, command=fn, bg="#17142a", fg="#eeeaff", relief="flat", padx=10, font=fnt).pack(side="left", padx=3)
    root.bind("<space>", toggle)
    root.bind("<Return>", lambda _e: move(1))
    root.bind("<Right>", lambda _e: move(1))
    root.bind("<Left>", lambda _e: move(-1))
    root.bind("p", lambda _e: play(REC / f"{lines[st['i']][0]}.wav"))
    root.bind("o", lambda _e: play(RAW / f"{lines[st['i']][0]}.wav"))
    show()
    root.mainloop()


if __name__ == "__main__":
    a = sys.argv[1:]
    if not a or a[0] == "record":
        recorder("--test" in a)
    elif a[0] == "process":
        process_all()
