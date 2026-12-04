"""打包「單一 exe」版的朵莉姆桌寵：Unity 小遊戲也壓在 exe 裡，不需要旁邊的 unity 資料夾。

用法：python tools/build_onefile.py [輸出檔名，預設 朵莉姆2]
輸出：dist/onefile/<名稱>.exe
第一次啟動時，exe 會在背景把小遊戲解壓到 %LOCALAPPDATA%/DreamGodL2D/unity/（之後直接沿用）。
"""

import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
NAME = sys.argv[1] if len(sys.argv) > 1 else "朵莉姆2"
UNITY_BUILD = ROOT / "unity" / "Build"
ZIP = ROOT / "build" / "unity_build.zip"
SKIP = ("DoNotShip", ".log", ".pdb")


def make_unity_zip():
    if not (UNITY_BUILD / "DreamGodGames.exe").exists():
        print("找不到 unity/Build/DreamGodGames.exe，請先建置 Unity 小遊戲。")
        sys.exit(1)
    ZIP.parent.mkdir(parents=True, exist_ok=True)
    n = 0
    with zipfile.ZipFile(ZIP, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for f in sorted(UNITY_BUILD.rglob("*")):
            rel = f.relative_to(UNITY_BUILD)
            if f.is_dir() or any(k in str(rel) for k in SKIP):
                continue
            z.write(f, rel.as_posix())
            n += 1
    print(f"Unity 小遊戲壓縮完成：{n} 個檔案，{ZIP.stat().st_size / 1e6:.1f} MB")


def build_exe():
    datas = [
        ("assets/pixel64", "assets/pixel64"),
        ("assets/icons", "assets/icons"),
        ("fonts/Cubic_11.ttf", "fonts"),
        ("fonts/OFL.txt", "fonts"),
        ("assets/music/harp_pieces.json", "assets/music"),
        (str(ZIP.relative_to(ROOT)), "."),
    ]
    # 角色 8 個角度只需要預覽 PNG（原始 PSD 不打包，檔案小、也不外流原稿）
    datas += [(f"assets/six_views/l2d_psd/{p.name}", "assets/six_views/l2d_psd")
              for p in sorted((ROOT / "assets/six_views/l2d_psd").glob("*_import_preview.png"))]
    cmd = [sys.executable, "-m", "PyInstaller", "--noconfirm", "--clean", "--windowed", "--onefile",
           "--name", NAME, "--icon", str(ROOT / "assets/icons/moonflower.ico"),
           "--distpath", "dist/onefile", "--workpath", "build/onefile", "--specpath", "build/onefile"]
    for src, dst in datas:
        if (ROOT / src).exists():
            cmd += ["--add-data", f"{(ROOT / src).as_posix()};{dst}"]
    cmd.append(str(ROOT / "l2d_pet.pyw"))
    print("PyInstaller 打包中……")
    subprocess.run(cmd, cwd=ROOT, check=True)
    out = ROOT / "dist" / "onefile" / f"{NAME}.exe"
    print(f"完成：{out}（{out.stat().st_size / 1e6:.1f} MB）")


if __name__ == "__main__":
    make_unity_zip()
    build_exe()
