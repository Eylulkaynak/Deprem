"""Build the offline Unity TextAssets from the same documents served by Caddy."""
from html.parser import HTMLParser
from pathlib import Path
import argparse
import tempfile

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "Docs/Magaza/web"
TARGET = ROOT / "Assets/LearningApp/Resources/LearningApp/Legal"


class MainText(HTMLParser):
    def __init__(self):
        super().__init__()
        self.inside = False
        self.parts = []
        self.link = None

    def handle_starttag(self, tag, attrs):
        if tag == "main":
            self.inside = True
        if self.inside and tag == "a":
            self.link = dict(attrs).get("href", "")
        if self.inside and tag == "br":
            self.parts.append("\n")

    def handle_endtag(self, tag):
        if self.inside and tag == "a" and self.link and self.link.startswith("https://"):
            self.parts.append(" (" + self.link + ")")
        if self.inside and tag in ("p", "li", "h1", "h2"):
            self.parts.append("\n\n")
        if tag == "main":
            self.inside = False

    def handle_data(self, data):
        if self.inside and data.strip():
            self.parts.append(data)


def main():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--check", action="store_true")
    check = args.parse_args().check
    TARGET.mkdir(parents=True, exist_ok=True)
    for name in ("gizlilik", "eula", "hesap-silme", "destek", "atiflar"):
        target = TARGET / (name + ".txt")
        if name == "atiflar":
            source = (SOURCE / "atiflar.txt").read_text(encoding="utf-8")
        else:
            parser = MainText()
            parser.feed((SOURCE / (name + ".html")).read_text(encoding="utf-8"))
            source = "".join(parser.parts).strip() + "\n"
        if check:
            if not target.exists() or target.read_text(encoding="utf-8") != source:
                raise SystemExit("Outdated Unity legal text: " + name)
        elif not target.exists() or target.read_text(encoding="utf-8") != source:
            # Unity can keep an imported TextAsset memory-mapped on Windows.
            with tempfile.NamedTemporaryFile(dir=target.parent, suffix=".tmp", delete=False) as output:
                output.write(source.encode("utf-8"))
            pending = Path(output.name)
            try:
                pending.replace(target)
            finally:
                pending.unlink(missing_ok=True)


if __name__ == "__main__":
    main()
