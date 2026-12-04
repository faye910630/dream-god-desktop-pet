"""
朵莉姆的 AI 聲庫（ChatTTS，本機執行，不屬於任何真人的合成聲音）

用獨立環境執行：.venv-voice\\Scripts\\python.exe tools\\ai_voice.py <指令>

  sample [N]        隨機產生 N 個說話人（預設 60），挑音高最高的 8 個，輸出試聽到 voice/candidates/
  build <種子>      用選定的說話人把 voice/lines.csv 的台詞全部生成到 voice/recorded/（L001.wav…）
  serve             本機語音服務 http://127.0.0.1:9881/tts?text=...（桌寵念沒錄到的句子時用）
  say <文字>        用選定的說話人念一句，存成 voice/say.wav

聲音處理：稍微升調（更年輕）、一點氣音、回聲＋空曠殘響、柔和低通 →「甜美但空洞」。
模型授權：ChatTTS 模型為 CC BY-NC 4.0（非商業用途）。
"""
from __future__ import annotations

import csv
import json
import re
import sys
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent.parent
VOICE = ROOT / "voice"
MODELS = VOICE / "models"
SPEAKER = MODELS / "dorimu_speaker.json"
OUT_SR = 22050
TEST_LINE = "晚上好。山谷的花，開了。你來了，我很開心。"
REFINE_PROMPT = "[oral_0][laugh_0][break_4]"  # 不加口語贅詞、不笑、多一點停頓（安靜、無口）

_chat = None


def chat():
    global _chat
    if _chat is None:
        import ChatTTS

        _chat = ChatTTS.Chat()
        # 預設的下載器（rvcmd）在沒有主控台時會當掉 → 改從 Hugging Face 下載（存在 HF 快取）
        if not _chat.load(source="huggingface", compile=False):
            raise SystemExit("ChatTTS 模型載入失敗")
    return _chat


def synth(texts, spk, seed=0, speed=3, temperature=0.25):
    import ChatTTS
    import torch

    torch.manual_seed(seed)
    c = chat()
    # speed 0~9（預設 5）：調慢一點，小孩子說話比較慢、比較輕
    p_code = ChatTTS.Chat.InferCodeParams(spk_emb=spk, temperature=temperature, top_P=0.7, top_K=20, prompt=f"[speed_{speed}]")
    p_text = ChatTTS.Chat.RefineTextParams(prompt=REFINE_PROMPT)
    return c.infer(texts, skip_refine_text=True, params_refine_text=p_text, params_infer_code=p_code)


# ---------------------------------------------------------------- 聲音處理
def median_f0(x, sr=24000):
    """粗略估計基頻（自相關）：拿來挑出比較高、比較年輕的聲音。"""
    n = int(sr * 0.04)
    f0s = []
    lo, hi = int(sr / 500), int(sr / 90)
    for i in range(0, x.size - n, n // 2):
        fr = x[i:i + n] - x[i:i + n].mean()
        if np.sqrt((fr ** 2).mean()) < 0.02:
            continue
        ac = np.correlate(fr, fr, "full")[n - 1:]
        k = lo + int(np.argmax(ac[lo:hi]))
        if ac[k] > 0.3 * ac[0]:
            f0s.append(sr / k)
    return float(np.median(f0s)) if f0s else 0.0


def clarity(x, sr=24000):
    """聲音乾淨程度 0~1：有聲音的音框裡，自相關峰值相對能量的平均（沙啞、氣音多會比較低）。"""
    n = int(sr * 0.04)
    lo, hi = int(sr / 500), int(sr / 90)
    vals = []
    for i in range(0, x.size - n, n // 2):
        fr = x[i:i + n] - x[i:i + n].mean()
        if np.sqrt((fr ** 2).mean()) < 0.02:
            continue
        ac = np.correlate(fr, fr, "full")[n - 1:]
        vals.append(ac[lo:hi].max() / max(ac[0], 1e-9))
    return float(np.mean(vals)) if vals else 0.0


def _lowpass(x, fc, sr):
    n = 1 << (x.size - 1).bit_length()
    fr = np.fft.rfftfreq(n, 1 / sr)
    return np.fft.irfft(np.fft.rfft(x, n) / (1 + (fr / fc) ** 4), n)[: x.size]


def hollow(x, sr=24000, semitones=2.0, lead=0.0, breath_amt=0.0, lp=4200, echo=1.0):
    """甜美但空洞：升調（共振峰一起升，更年輕）、氣音、回聲＋殘響、低通，輸出 22050 Hz。"""
    x = np.asarray(x, np.float64).ravel()
    ratio = 2 ** (semitones / 12) * sr / OUT_SR
    x = np.interp(np.arange(0, x.size - 1, ratio), np.arange(x.size), x)
    x = np.concatenate([np.zeros(int(OUT_SR * (0.03 + lead))), x, np.zeros(int(OUT_SR * 1.0))])
    out = x.copy()
    for delay, g in ((0.12, 0.24), (0.25, 0.12), (0.39, 0.05)):
        d = int(OUT_SR * delay)
        out[d:] += x[:-d] * g * echo
    L = int(OUT_SR * 0.9)
    tt = np.arange(L) / OUT_SR
    ir = np.random.default_rng(5).standard_normal(L) * np.exp(-tt * 5)
    ir[: int(OUT_SR * 0.02)] = 0
    n = 1 << (out.size + L - 1).bit_length()
    wet = np.fft.irfft(np.fft.rfft(out, n) * np.fft.rfft(ir / np.abs(ir).sum() * 7, n), n)[: out.size]
    breath = np.random.default_rng(9).standard_normal(out.size) * breath_amt  # 預設不加（會讓聲音變粗）
    y = _lowpass(out * 0.74 + wet * 0.45 * echo + breath, lp, OUT_SR)
    y = y / max(1e-6, np.abs(y).max()) * 0.6
    return (y * 32767).astype(np.int16)


def save(path: Path, pcm):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(OUT_SR)
        wf.writeframes(pcm.tobytes())


def clean(text):
    """要念的字（去掉「……」、♪、括號動作、書名號）；開頭的「……」變成停頓秒數。"""
    lead = 0.45 if text.startswith("…") else 0.0
    t = re.sub(r"（[^）]*）", "", text)
    t = re.sub(r"[…♪〈〉「」『』—]+", "", t).strip(" ，。、")
    return t, lead


def load_speaker():
    d = json.loads(SPEAKER.read_text(encoding="utf-8"))
    return d["spk"], d.get("semitones", 2.0)


# ---------------------------------------------------------------- 指令
def cmd_sample(n=60):
    import torch

    c = chat()
    cand = []
    for seed in range(1, n + 1):
        torch.manual_seed(seed)
        spk = c.sample_random_speaker()
        wav = synth([TEST_LINE], spk, seed)[0]
        f0 = median_f0(np.asarray(wav).ravel())
        cand.append((f0, seed, spk, wav))
        print(f"seed {seed:3d}  F0 {f0:5.0f} Hz", flush=True)
    cand.sort(key=lambda c_: -c_[0])
    out = VOICE / "candidates"
    for old in out.glob("*.wav"):
        old.unlink()
    keep = {}
    for rank, (f0, seed, spk, wav) in enumerate(cand[:8], 1):
        save(out / f"{rank}_seed{seed}.wav", hollow(wav))
        keep[str(seed)] = {"spk": spk, "f0": f0}
    MODELS.mkdir(parents=True, exist_ok=True)
    (MODELS / "candidates.json").write_text(json.dumps(keep), encoding="utf-8")
    print("候選：", ", ".join(f"{r}=seed{s}" for r, (_f, s, _sp, _w) in enumerate(cand[:8], 1)))


def cmd_search(n=200, keep=8):
    """大範圍搜尋：每個說話人念一句短句，挑「天生音高高＋聲音乾淨」的，輸出 voice/candidates/sweet_*.wav。"""
    import torch

    c = chat()
    short = "晚上好。花開了。"
    found = []
    for seed in range(1, n + 1):
        torch.manual_seed(seed)
        spk = c.sample_random_speaker()
        wav = np.asarray(synth([short], spk, seed, speed=3, temperature=0.12)[0]).ravel()
        f0, cl = median_f0(wav), clarity(wav)
        found.append((f0, cl, seed, spk))
        print(f"seed {seed:3d}  F0 {f0:5.0f} Hz  clarity {cl:.2f}", flush=True)
    high = [f for f in found if f[0] >= 220] or sorted(found, key=lambda f: -f[0])[:keep * 2]
    best = sorted(high, key=lambda f: -(f[1] * 2 + f[0] / 400))[:keep]
    out = VOICE / "candidates"
    for old in out.glob("sweet_*.wav"):
        old.unlink()
    saved = json.loads((MODELS / "candidates.json").read_text(encoding="utf-8")) if (MODELS / "candidates.json").exists() else {}
    for rank, (f0, cl, seed, spk) in enumerate(best, 1):
        wav = synth([TEST_LINE], spk, seed, speed=2, temperature=0.12)[0]
        semi = max(0.0, min(3.0, (300 - f0) / 30))  # 天生越高、升得越少
        save(out / f"sweet_{rank}_seed{seed}.wav", hollow(wav, semitones=semi))
        saved[str(seed)] = {"spk": spk, "f0": f0, "clarity": cl, "semitones": semi}
        print(f"sweet_{rank}: seed {seed}  F0 {f0:.0f}  clarity {cl:.2f}  +{semi:.1f} 半音", flush=True)
    MODELS.mkdir(parents=True, exist_ok=True)
    (MODELS / "candidates.json").write_text(json.dumps(saved), encoding="utf-8")


def sweeten(x, sr, presence=1.0, body_cut=1.0, nasal=1.0):
    """一般性的「甜、亮、輕」音色調整（EQ）：
    提高 2~4 kHz 的清晰感、削弱 250 Hz 以下的厚度、在約 1.1 kHz 加一點鼻腔共鳴。"""
    n = 1 << (x.size - 1).bit_length()
    X = np.fft.rfft(x, n)
    f = np.fft.rfftfreq(n, 1 / sr)
    g = np.ones_like(f)
    g *= 1 + 0.9 * presence * np.exp(-((f - 3000) / 1100) ** 2)  # 亮、甜
    g *= 1 + 0.35 * nasal * np.exp(-((f - 1100) / 250) ** 2)  # 一點鼻腔共鳴
    g *= 1 / (1 + 0.6 * body_cut * (250 / np.maximum(f, 20)) ** 2)  # 輕盈：少一點胸腔厚度
    return np.fft.irfft(X * g, n)[: x.size]


def cmd_sweet(seed=131):
    """同一個說話人、三種強度的「甜亮輕」調整（保留空洞感、慢、平淡）。"""
    cands = json.loads((MODELS / "candidates.json").read_text(encoding="utf-8"))
    c = cands[str(seed)]
    wav = np.asarray(synth([TEST_LINE], c["spk"], seed, speed=1, temperature=0.1)[0], np.float64).ravel()
    out = VOICE / "candidates"
    for old in out.glob("tone_*.wav"):
        old.unlink()
    for i, (amt, semi) in enumerate(((0.6, 2.0), (1.0, 2.5), (1.5, 3.0)), 1):
        y = sweeten(wav, 24000, presence=amt, body_cut=amt, nasal=amt)
        save(out / f"tone_{i}_seed{seed}.wav", hollow(y, semitones=semi, lp=8000, echo=0.55))
        print(f"tone_{i}: 強度 {amt}  +{semi} 半音", flush=True)


def cmd_bright(seeds=(131, 161, 29, 167)):
    """清亮、明亮的少女聲線（風格方向，不模仿任何真人）：更慢、更平淡、高頻清楚、回聲輕一點。"""
    cands = json.loads((MODELS / "candidates.json").read_text(encoding="utf-8"))
    out = VOICE / "candidates"
    for old in out.glob("bright_*.wav"):
        old.unlink()
    for i, seed in enumerate(seeds, 1):
        c = cands[str(seed)]
        wav = synth([TEST_LINE], c["spk"], seed, speed=1, temperature=0.1)[0]
        semi = max(1.5, min(3.0, (320 - c["f0"]) / 25))
        save(out / f"bright_{i}_seed{seed}.wav", hollow(wav, semitones=semi, lp=7500, echo=0.6))
        print(f"bright_{i}: seed {seed}  +{semi:.1f} 半音", flush=True)


def cmd_variants(seed, steps=(3.5, 4.5, 5.5)):
    """同一個說話人、不同的年輕程度（升調幅度），輸出到 voice/candidates/age_*.wav。"""
    cands = json.loads((MODELS / "candidates.json").read_text(encoding="utf-8"))
    spk = cands[str(seed)]["spk"]
    wav = synth([TEST_LINE], spk, seed, speed=3)[0]
    out = VOICE / "candidates"
    for old in out.glob("age_*.wav"):
        old.unlink()
    for i, st in enumerate(steps, 1):
        save(out / f"age_{i}_+{st}.wav", hollow(wav, semitones=st))
        print(f"age_{i}: +{st} 半音", flush=True)


def cmd_build(seed, semitones=2.0):
    cands = json.loads((MODELS / "candidates.json").read_text(encoding="utf-8"))
    spk = cands[str(seed)]["spk"]
    SPEAKER.write_text(json.dumps({"seed": seed, "spk": spk, "semitones": semitones}), encoding="utf-8")
    rows = list(csv.DictReader(open(VOICE / "lines.csv", encoding="utf-8-sig")))
    todo = [(r["file"], *clean(r["text"])) for r in rows if r["file"].startswith("L")]
    todo = [(f, t, lead) for f, t, lead in todo if t]
    rec = VOICE / "recorded"
    rec.mkdir(parents=True, exist_ok=True)
    for i in range(0, len(todo), 8):
        batch = todo[i:i + 8]
        wavs = synth([t for _f, t, _l in batch], spk, seed)
        for (f, t, lead), w in zip(batch, wavs):
            save(rec / f"{f}.wav", hollow(w, semitones=semitones, lead=lead))
            print(f"{f}  {t}", flush=True)
    print(f"完成：{len(todo)} 句 -> {rec}")


def cmd_say(text):
    spk, semi = load_speaker()
    t, lead = clean(text)
    w = synth([t or text], spk)[0]
    save(VOICE / "say.wav", hollow(w, semitones=semi, lead=lead))
    print(VOICE / "say.wav")


def cmd_serve(port=9881):
    import http.server
    import io
    import urllib.parse

    spk, semi = load_speaker()
    chat()

    class H(http.server.BaseHTTPRequestHandler):
        def do_GET(self):
            q = urllib.parse.parse_qs(urllib.parse.urlparse(self.path).query)
            t, lead = clean(q.get("text", [""])[0])
            if not t:
                self.send_response(204)
                self.end_headers()
                return
            pcm = hollow(synth([t], spk)[0], semitones=semi, lead=lead)
            buf = io.BytesIO()
            with wave.open(buf, "wb") as wf:
                wf.setnchannels(1)
                wf.setsampwidth(2)
                wf.setframerate(OUT_SR)
                wf.writeframes(pcm.tobytes())
            self.send_response(200)
            self.send_header("Content-Type", "audio/wav")
            self.end_headers()
            self.wfile.write(buf.getvalue())

        def log_message(self, *_a):
            pass

    print(f"朵莉姆語音服務：http://127.0.0.1:{port}/tts?text=...", flush=True)
    http.server.HTTPServer(("127.0.0.1", port), H).serve_forever()


if __name__ == "__main__":
    a = sys.argv[1:]
    if not a or a[0] == "sample":
        cmd_sample(int(a[1]) if len(a) > 1 else 60)
    elif a[0] == "search":
        cmd_search(int(a[1]) if len(a) > 1 else 200)
    elif a[0] == "sweet":
        cmd_sweet(int(a[1]) if len(a) > 1 else 131)
    elif a[0] == "bright":
        cmd_bright()
    elif a[0] == "variants":
        cmd_variants(int(a[1]))
    elif a[0] == "build":
        cmd_build(int(a[1]), float(a[2]) if len(a) > 2 else 2.0)
    elif a[0] == "say":
        cmd_say(" ".join(a[1:]))
    elif a[0] == "serve":
        cmd_serve()
