"""Build the mobile edition from a checkout of the team's pinned game-jam source."""
import os
import html
from pathlib import Path
import subprocess
import sys

PIN = "5ff1b7f3dd2337918eb4268b73ec555921a70721"
tools = Path(__file__).resolve().parent
source = Path(sys.argv[1]).resolve()
if subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=source, text=True).strip() != PIN:
    raise SystemExit("Expected tombikdoner10/civil-game-jam at " + PIN)
npm = "npm.cmd" if os.name == "nt" else "npm"
subprocess.run([npm, "ci", "--ignore-scripts", "--no-audit", "--no-fund"], cwd=source, check=True)
subprocess.run([npm, "run", "build:single"], cwd=source, env={**os.environ, "GITHUB_SHA": PIN}, check=True)
page = (source / "dist-single" / "index.html").read_text(encoding="utf-8")
slot = '<div id="game"></div>'
if page.count(slot) != 1:
    raise SystemExit("Game mount point missing")
controls = (tools / "kagit-controls.html").read_text(encoding="utf-8")
layout = (tools / "phone-layout.css").read_text(encoding="utf-8").rstrip()
page = page.replace(slot, controls.replace("@@PHONE_LAYOUT@@", layout))
viewport = 'width=device-width, initial-scale=1.0'
if page.count(viewport) != 1:
    raise SystemExit("Expected a single mobile viewport")
page = page.replace(viewport, viewport + ', viewport-fit=cover')
page = page.replace("Başlamak için tıkla", "Başlamak için dokun").replace("ya da bir tuşa bas", "")
licenses = [
    ("Phaser", source / "node_modules/phaser/LICENSE.md"),
    ("Pixelify Sans", source / "node_modules/@fontsource/pixelify-sans/LICENSE"),
    ("VT323", source / "node_modules/@fontsource/vt323/LICENSE"),
]
notices = "\n".join(name + "\n" + path.read_text(encoding="utf-8") for name, path in licenses)
body, end, suffix = page.rpartition("</body>")
if not end:
    raise SystemExit("Missing document body")
page = body + '<template id="licenses"><pre>' + html.escape(notices) + "</pre></template>" + end + suffix
target = tools.parents[2] / "Assets/JamGames/KagitUstunde/Resources/JamGames/KagitUstunde.html"
target.parent.mkdir(parents=True, exist_ok=True)
target.write_text(page, encoding="utf-8", newline="\n")
print(target, target.stat().st_size)
