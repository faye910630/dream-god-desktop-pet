"""
產生聲優錄音台本：把朵莉姆會說的所有台詞（桌寵＋Unity 山谷）抓出來，加上語音模型用的發音覆蓋句。

輸出
  voice/錄音台本.md     給聲優看的台本（含錄音規格、語氣說明、每句的檔名）
  voice/lines.csv       檔名, 台詞, 類別（程式用這份對照：說的話跟某句台詞一模一樣，就直接播錄好的檔案）

錄好的檔案放進 voice/recorded/（檔名照台本，例如 L001.wav），桌寵會自動改用真人聲音。

python tools/voice_script.py
"""
from __future__ import annotations

import csv
import re
import sys
from importlib.machinery import SourceFileLoader
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
VOICE = ROOT / "voice"

# 語音模型（GPT-SoVITS 之類）需要的發音覆蓋句：原創、短、口語，涵蓋常見聲母韻母與四聲＋輕聲
COVERAGE = [
    "今天的風，有一點冷。", "我在這裡等你很久了。", "月亮出來的時候，花就會開。", "你的手，好溫暖。",
    "要不要一起去看星星？", "這裡很安靜，只有我們。", "我不太會說話，對不起。", "下雨了，雨聲很好聽。",
    "早安，昨天睡得好嗎？", "我想吃甜甜的東西。", "這首歌，是我自己寫的。", "外面的世界，很大嗎？",
    "請你不要忘記我。", "我們明天見。", "一、二、三、四、五、六、七、八、九、十。", "春天、夏天、秋天、冬天。",
    "雪落在屋頂上，沒有聲音。", "我會一直在山谷裡。", "牛奶、蘋果、草莓、餅乾。", "謝謝你陪我。",
    "鐘聲響了三次。", "你看，那顆星星在閃。", "我把花種在窗邊。", "如果醒來了，夢會去哪裡？",
    "小船慢慢地漂走了。", "燈熄了，晚安。", "我有一點點想你。", "書上說，月光花只在夜裡開。",
    "這條路好長，走不完。", "你在笑什麼？", "嗯，我知道了。", "不要，我不想睡。",
    "風鈴叮叮噹噹地響。", "我數到一百就去找你。", "天空變成紫色了。", "請把門關上，好嗎？",
    "我喜歡安靜的地方。", "你說的話，我都記得。", "水很涼，魚在游。", "這是秘密，不能說。",
    "星期一到星期日。", "我們的影子，被拉得好長。", "螢火蟲飛過草地。", "她輕輕地唱著歌。",
    "已經十二點了。", "沒關係，慢慢來。", "你的名字，很好聽。", "請多多指教。",
    "我好像聽見有人在叫我。", "山的那一邊，是海嗎？",
]


def collect():
    pet = SourceFileLoader("l2d", str(ROOT / "l2d_pet.pyw")).load_module()
    lines = []  # (台詞, 類別)

    def add(t, cat):
        t = t.strip()
        if t and "{" not in t and t not in {x for x, _ in lines}:
            lines.append((t, cat))

    for cat, arr in pet.LINES.items():
        for t in arr:
            add(t, f"桌寵：{cat}")
    for _keys, _act, reply in pet.CHAT_RULES:
        add(reply, "桌寵：對話回覆")
    for t in pet.DREAM_TALK:
        add(t, "對話：夢")
    src = (ROOT / "l2d_pet.pyw").read_text(encoding="utf-8")
    for m in re.finditer(r'(?:pet|self)\.say\("([^"{}]+)"', src):
        add(m.group(1), "桌寵：動作")
    for m in re.finditer(r'random\.choice\(\[([^\]]+)\]\)', src):
        for t in re.findall(r'"([^"]+)"', m.group(1)):
            add(t, "桌寵：動作")
    home = (ROOT / "unity" / "DreamGodGames" / "Assets" / "Scripts" / "Home.cs").read_text(encoding="utf-8")
    for m in re.finditer(r'"(……[^"]*)"', home):
        add(m.group(1), "山谷")
    return lines


def speakable(t):
    """純粹「……」或只有括號動作的句子不用錄（程式不會念）。"""
    s = re.sub(r"（[^）]*）", "", t)
    return re.sub(r"[…。，、！？♪〈〉 ]", "", s) != ""


def main():
    VOICE.mkdir(exist_ok=True)
    (VOICE / "recorded").mkdir(exist_ok=True)
    lines = [(t, c) for t, c in collect() if speakable(t)]
    rows = [(f"L{i + 1:03d}", t, c) for i, (t, c) in enumerate(lines)]
    rows += [(f"C{i + 1:03d}", t, "發音覆蓋") for i, t in enumerate(COVERAGE)]
    with open(VOICE / "lines.csv", "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f)
        w.writerow(["file", "text", "category"])
        w.writerows(rows)
    md = [
        "# 朵莉姆　錄音台本",
        "",
        "## 角色",
        "朵莉姆：花仙之中、夢境裡的神明。外表是小女孩。**不善言辭、無口、面癱**——話很少、很短，"
        "大多以「……」開頭。聲音輕、偏高、帶一點氣音；語氣平淡、有點空洞、像剛睡醒或在很大的空房間裡小聲說話。"
        "不撒嬌、不誇張，情緒只從很細微的停頓和尾音透出來。",
        "",
        "**聲線參考**：像《魔法少女奈葉》高町奈葉那種清亮、有少女感的聲線，但語氣要更平淡、更安靜（無口），"
        "不用模仿原聲優，用您自己的聲音演出這個角色就好。",
        "",
        "## 錄音規格",
        "- WAV、48 kHz（或 44.1 kHz）、24-bit（或 16-bit）、**單聲道**",
        "- 安靜的房間，關掉冷氣風扇；麥克風距離固定（約 15～20 cm），不要加任何效果（殘響、壓縮、EQ 都不要）",
        "- **一句一個檔案**，檔名照下表（例如 `L001.wav`），前後各留約 0.3 秒空白",
        "- 「……」代表開口前的停頓（約半秒的沉默或很輕的吸氣），不用念出來",
        "- 「（嚼嚼）」「（閉上眼睛）」這類括號是動作說明，不用念",
        "- 〈 〉裡是曲名，照字念就好",
        "- 同一句可以多錄一兩種語氣，檔名後面加 `_b`、`_c`（例如 `L001_b.wav`）",
        f"- 全部約 {len(rows)} 句，正常語速大約 15～25 分鐘",
        "",
        "## 授權（錄音前請確認並留下書面紀錄）",
        "- 用途：朵莉姆桌寵（以及相關 Unity 小遊戲）的角色語音",
        "- 是否同意用錄音**訓練語音模型**（讓角色能念台本以外的句子）",
        "- 使用範圍：個人使用／分享給朋友／公開發佈／商業用途（逐項確認）",
        "- 模型與錄音檔是否可以隨程式一起發佈，或只能留在作者電腦上",
        "- 署名方式、期限、終止授權時錄音與模型的刪除方式",
        "- 報酬（如有）",
        "",
        "## 台詞",
        "",
        "| 檔名 | 台詞 | 用在哪裡 |",
        "|---|---|---|",
    ]
    md += [f"| {f} | {t} | {c} |" for f, t, c in rows]
    md += ["", "> 由 `tools/voice_script.py` 自動產生；程式新增台詞後重新執行會補上新的句子（舊的檔名不變的話請保留原本的順序）。", ""]
    (VOICE / "錄音台本.md").write_text("\n".join(md), encoding="utf-8")
    print(f"{len(rows)} 句（台詞 {len(lines)}＋發音 {len(COVERAGE)}） -> {VOICE / '錄音台本.md'}")


if __name__ == "__main__":
    main()
