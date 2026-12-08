"""Create the deployment archive without Unity source, credentials, databases or user data."""
import argparse
from pathlib import Path
import tarfile
from zipfile import ZIP_DEFLATED, ZipFile

ROOT = Path(__file__).resolve().parents[2]
FILES = (
    "Services/Mobile/README.md", "Services/Mobile/Caddyfile", "Services/Mobile/compose.yaml",
    "Services/Mobile/Dockerfile", "Services/Mobile/Dockerfile.dockerignore", "Services/Mobile/server.py", "Services/Mobile/quiz.py",
    "Services/Family/server.py", "Services/Family/consents.py", "Services/Family/consent_mail.py",
    "Services/Family/requirements.txt", "Tools/LearningApp/Online/server.py",
    "Assets/LearningApp/Resources/LearningApp/catalog.json",
) + tuple("Docs/Magaza/web/" + name for name in (
    "belgeler.css", "gizlilik.html", "eula.html", "hesap-silme.html", "destek.html", "veli-dogrulama.html", "atiflar.txt"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--deplexo", choices=("test", "live"),
                        help="Create a source ZIP for the selected deployment environment")
    args = parser.parse_args()
    dest = args.output
    dest.parent.mkdir(parents=True, exist_ok=True)
    if args.deplexo:
        names = FILES + (("Tools/LearningApp/check_mobile_pilot.py",) if args.deplexo == "test" else ())
        database = "mobile-test.sqlite3" if args.deplexo == "test" else "mobile.sqlite3"
        config = ("version: 1\ntype: web\nbuild:\n  framework: dockerfile\n"
                  "  dockerfile: Services/Mobile/Dockerfile\nrun:\n  port: 8787\n"
                  f"  command: python -m Services.Mobile.server --stage {args.deplexo} --database /data/{database}\n")
        with ZipFile(dest, "w", ZIP_DEFLATED) as archive:
            for name in names:
                archive.write(ROOT / name, name)
            archive.writestr("deplexo.yaml", config)
        with ZipFile(dest) as archive:
            assert archive.testzip() is None
            assert archive.read("deplexo.yaml") == config.encode()
            for name in names:
                assert archive.read(name) == (ROOT / name).read_bytes()
        print(f"{dest} ({args.deplexo}, {len(names) + 1} verified files)")
        return
    with tarfile.open(dest, "w:gz") as archive:
        for name in FILES:
            archive.add(ROOT / name, arcname=name, recursive=False)
    with tarfile.open(dest, "r:gz") as archive:
        for name in FILES:
            assert archive.extractfile(name).read() == (ROOT / name).read_bytes()
    print(f"{dest} ({len(FILES)} verified files)")


if __name__ == "__main__":
    main()
