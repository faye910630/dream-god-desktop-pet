"""
用朵莉姆的 AI 說話聲（ChatTTS 選定的說話人）唱〈離去之人〉——簡易 UTAU 式試唱。

1. 讓她把歌詞用到的每個假名，用最接近的中文音念一次，做成音節庫（voice/sing_bank/，有快取）。
2. 每個音：子音照原樣、母音用 TD-PSOLA 變調（保留音色）並延長到音符長度，前後交叉淡入淡出。
3. 人聲降一個八度（配合她的說話音域），加空洞殘響，跟伴奏混音。

ChatTTS 不會日文，所以咬字會帶中文腔；這是試唱，正式版建議用歌聲合成＋音色轉換。

.venv-voice\\Scripts\\python.exe tools\\her_sing.py [種子]
"""
from __future__ import annotations

import json
import sys
import wave
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import ai_voice as av  # noqa: E402
import compose_song as song  # noqa: E402

SR = 24000
BANK = av.VOICE / "sing_bank"
OUT = song.OUT / "sariyuku_hito_her.wav"
TRANSPOSE = -7  # 整首移到 D 小調：人聲落在她舒服的高音區（伴奏一起移）

# 假名 → 最接近的中文發音
ZH = {"あ": "啊", "い": "衣", "う": "嗚", "え": "欸", "お": "喔", "か": "卡", "き": "七", "く": "酷", "け": "給", "こ": "扣",
      "さ": "撒", "し": "西", "す": "蘇", "せ": "塞", "そ": "嗦", "た": "他", "ち": "七", "つ": "次", "て": "特", "と": "拖",
      "な": "那", "に": "你", "ぬ": "奴", "ね": "內", "の": "諾", "は": "哈", "ひ": "希", "ふ": "夫", "へ": "嘿", "ほ": "火",
      "ま": "媽", "み": "米", "む": "木", "め": "美", "も": "末", "や": "呀", "ゆ": "由", "よ": "喲", "ら": "拉", "り": "里",
      "る": "露", "れ": "類", "ろ": "落", "わ": "哇", "を": "喔", "ん": "嗯", "が": "嘎", "ぎ": "吉", "ぐ": "古", "げ": "給",
      "ご": "果", "ざ": "雜", "じ": "吉", "ず": "祖", "ぜ": "賊", "ぞ": "做", "だ": "大", "で": "得", "ど": "多", "ば": "爸",
      "び": "比", "ぶ": "不", "べ": "貝", "ぼ": "波"}


def load_wav(p):
    with wave.open(str(p), "rb") as wf:
        return np.frombuffer(wf.readframes(wf.getnframes()), np.int16).astype(np.float64) / 32768


def save_wav(p, x, sr, ch=1):
    p.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(p), "wb") as wf:
        wf.setnchannels(ch)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes((np.clip(x, -1, 1) * 32767).astype(np.int16).tobytes())


def trim(x):
    e = np.convolve(x ** 2, np.ones(240) / 240, "same")
    idx = np.nonzero(e > e.max() * 0.01)[0]
    return x[max(0, idx[0] - 120): idx[-1] + 240] if idx.size else x


def build_bank(spk, kana_set):
    BANK.mkdir(parents=True, exist_ok=True)
    todo = [k for k in sorted(kana_set) if k in ZH and not (BANK / f"{ord(k)}.wav").exists()]
    for k in todo:
        w = np.asarray(av.synth([ZH[k] + "。"], spk, 7, speed=3, temperature=0.1)[0]).ravel()
        save_wav(BANK / f"{ord(k)}.wav", trim(w), SR)
        print("音節", k, ZH[k], flush=True)


# ---------------------------------------------------------------- TD-PSOLA
def pitch_marks(x):
    """有聲段的音高標記（每個週期一個，對齊局部峰值）；回傳 (marks, 每個 mark 的週期, 有聲開始位置)。"""
    n = int(SR * 0.03)
    lo, hi = int(SR / 600), int(SR / 120)
    per = np.zeros(x.size)
    voiced = np.zeros(x.size, bool)
    for i in range(0, x.size - n, n // 3):
        fr = x[i:i + n] - x[i:i + n].mean()
        if np.sqrt((fr ** 2).mean()) < 0.01:
            continue
        ac = np.correlate(fr, fr, "full")[n - 1:]
        k = lo + int(np.argmax(ac[lo:hi]))
        if ac[k] > 0.35 * ac[0]:
            per[i:i + n // 3] = k
            voiced[i:i + n // 3] = True
    if not voiced.any():
        return np.array([], int), np.array([]), x.size
    start = int(np.argmax(voiced))
    marks, pers = [], []
    t = start
    while t < x.size and voiced[min(t, x.size - 1)]:
        p = int(per[t]) or 200
        lo_, hi_ = max(0, t - p // 4), min(x.size, t + p // 4)
        m = lo_ + int(np.argmax(np.abs(x[lo_:hi_]))) if hi_ > lo_ else t
        marks.append(m)
        pers.append(p)
        t = m + p
    return np.array(marks), np.array(pers, float), start


def sing_note(x, f_target, dur, f_from=None):
    """子音原樣保留；母音以 PSOLA 變到 f_target（從上一個音滑過來、長音加顫音），中段循環延長到 dur 秒。"""
    marks, pers, vstart = pitch_marks(x)
    out_n = int(SR * dur)
    if marks.size < 4:
        y = np.zeros(out_n)
        y[: min(out_n, x.size)] = x[:out_n]
        return y
    cons = x[:vstart]
    T = SR / f_target
    body_n = max(out_n - cons.size, int(T * 3))
    y = np.zeros(cons.size + body_n + int(T * 4))
    y[: cons.size] = cons
    # 母音穩定段（中間 30%~80%）拿來循環
    a, b = int(marks.size * 0.3), max(int(marks.size * 0.8), int(marks.size * 0.3) + 2)
    t, k = float(cons.size), 0
    while t < cons.size + body_n:
        frac = (t - cons.size) / body_n
        el = (t - cons.size) / SR
        f = f_target
        if f_from and el < 0.07:  # 滑音
            f = f_from * (f_target / f_from) ** (el / 0.07)
        if el > 0.28:  # 顫音（長音才明顯）
            f *= 1 + 0.011 * np.sin(2 * np.pi * 5.3 * el) * min(1, (el - 0.28) / 0.25)
        T = SR / f
        if frac < 0.3:
            j = int(frac / 0.3 * a)
        else:
            span = b - a
            j = a + (k % (2 * span) if (k // span) % 2 == 0 else span - 1 - k % span) % span
            k += 1
        j = min(max(j, 0), marks.size - 1)
        m, p = int(marks[j]), int(pers[j])
        L = min(p, int(T * 1.2))
        lo_, hi_ = m - L, m + L
        if lo_ < 0 or hi_ > x.size:
            t += T
            continue
        g = x[lo_:hi_] * np.hanning(2 * L)
        c = int(t)
        y[c - L: c + L] += g if c - L >= 0 else 0
        t += T
    env = np.ones(y.size)
    r = int(SR * 0.04)
    env[-r:] = np.linspace(1, 0, r)
    return (y * env)[: cons.size + body_n]


def main():
    seed = int(sys.argv[1]) if len(sys.argv) > 1 else json.loads(av.SPEAKER.read_text(encoding="utf-8"))["seed"] \
        if av.SPEAKER.exists() else 131
    cands = json.loads((av.MODELS / "candidates.json").read_text(encoding="utf-8"))
    spk = cands[str(seed)]["spk"]
    s, vocal, _bars = song.build(TRANSPOSE)
    build_bank(spk, {k for _b, _m, _d, k in vocal})
    beat = 60 / song.BPM
    total = int(SR * (s.length * beat + 2))
    vox = np.zeros(total)
    prev_f, prev_end = None, -1.0
    for b0, m, d, k in vocal:
        if k == "っ" or k not in ZH:
            continue
        x = load_wav(BANK / f"{ord(k)}.wav")
        f = 440 * 2 ** ((m - 69) / 12)
        legato = abs(b0 - prev_end) < 0.05
        y = sing_note(x, f, d * beat + 0.06, prev_f if legato else None)  # 稍微重疊，接得比較連
        prev_f, prev_end = f, b0 + d
        st = int(SR * b0 * beat) - min(int(SR * 0.04), y.size // 4)  # 子音稍微提前，母音對在拍子上
        st = max(st, 0)
        fade = np.minimum(1, np.arange(y.size) / (SR * 0.02))
        end = min(total, st + y.size)
        vox[st:end] += (y * fade)[: end - st]
    # 甜、亮、輕＋空洞（跟選定的說話聲同一套處理）
    vox = av.sweeten(vox, SR, presence=1.0, body_cut=1.0, nasal=1.0)
    pcm = av.hollow(vox, sr=SR, semitones=0.0, lp=8000, echo=0.55).astype(np.float64) / 32768
    import compose_music as cm

    inst_pcm = cm.render(s, 0.6, loop=False, lowpass=4500)  # 伴奏也移到 D 小調
    cm.write_wav(inst_pcm, song.OUT / "sariyuku_hito_inst_Dm.wav")
    inst = inst_pcm.astype(np.float64) / 32768
    n = min(inst.shape[0], pcm.size)
    mix = inst[:n] * 0.55 + pcm[:n, None] * 0.9
    mix /= max(1e-6, np.abs(mix).max()) / 0.85
    save_wav(OUT, mix.ravel(), av.OUT_SR, 2)
    save_wav(song.OUT / "sariyuku_hito_her_vocal.wav", pcm, av.OUT_SR)
    print(f"試唱完成：{OUT}")


if __name__ == "__main__":
    main()
