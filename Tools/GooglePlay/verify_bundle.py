"""Verify a Unity AAB before uploading it to the Google Play internal track."""
import argparse
import base64
import hashlib
import json
from pathlib import Path
import re
import struct
import subprocess
import xml.etree.ElementTree as ET
import zipfile


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("bundle", type=Path)
    parser.add_argument("--android-tools", type=Path, default=Path(
        "C:/Program Files/Unity/Hub/Editor/6000.0.58f2/Editor/Data/PlaybackEngines/AndroidPlayer"))
    parser.add_argument("--package", default="com.deprem.egitim")
    args = parser.parse_args()
    bundle = args.bundle.resolve(strict=True)
    directory = bundle.parent
    tools = args.android_tools
    java = tools / "OpenJDK/bin/java.exe"
    bundletool = tools / "Tools/bundletool-all-1.17.2.jar"

    def run(command, log):
        result = subprocess.run([str(part) for part in command], capture_output=True, text=True,
                                encoding="utf-8", errors="replace", check=False)
        (directory / log).write_text(result.stdout + result.stderr, encoding="utf-8")
        if result.returncode:
            raise RuntimeError(f"Verification failed: {log} (exit {result.returncode})")
        return result.stdout

    def bt(command, log, *options):
        return run([java, "-jar", bundletool, command, *options, f"--bundle={bundle}"], log)

    bt("validate", "bundletool-validation.txt")
    manifest = ET.fromstring(bt("dump", "base-manifest.xml", "manifest", "--module=base"))
    android = "{http://schemas.android.com/apk/res/android}"
    dist = "{http://schemas.android.com/apk/distribution}"
    uses_sdk = manifest.find("uses-sdk")
    application = manifest.find("application")
    assert manifest.get("package") == args.package, "Unexpected package name"
    assert int(uses_sdk.get(android + "minSdkVersion")) >= 24, "Play automatic protection requires minimum API 24"
    assert int(uses_sdk.get(android + "targetSdkVersion")) >= 36, "Target API must be at least 36"
    assert int(manifest.get(android + "versionCode")) >= 1, "Invalid version code"
    assert application.get(android + "debuggable", "false") == "false", "Debuggable application"

    config = json.loads(bt("dump", "bundle-config.json", "config"))
    signature = run([tools / "OpenJDK/bin/jarsigner.exe", "-verify", "-verbose", "-certs", bundle],
                    "aab-signature-verification.txt")
    assert "jar verified." in signature, "AAB signature did not verify"
    assert "unsigned entries" not in signature.lower(), "AAB has unsigned entries"
    signer = run([tools / "OpenJDK/bin/keytool.exe", "-printcert", "-rfc", "-jarfile", bundle],
                 "aab-signer-certificate.pem")

    def certificate_der(pem):
        match = re.search(r"-----BEGIN CERTIFICATE-----\s*(.*?)\s*-----END CERTIFICATE-----", pem, re.S)
        assert match, "Certificate missing"
        return base64.b64decode(match.group(1))

    expected_der = certificate_der((directory / "upload-certificate.pem").read_text())
    assert certificate_der(signer) == expected_der, "AAB signer differs from the upload certificate"
    assert "Android Debug" not in signature, "Debug signing certificate is forbidden"

    libraries = []
    packs = []
    with zipfile.ZipFile(bundle) as archive:
        assert archive.testzip() is None, "Corrupt AAB archive"
        entries = archive.infolist()
        modules = sorted({entry.filename.split("/")[0] for entry in entries
                          if entry.filename.endswith("/manifest/AndroidManifest.xml")})
        for module in modules:
            if module == "base":
                continue
            xml = ET.fromstring(bt("dump", f"{module}-manifest.xml", "manifest", f"--module={module}"))
            descriptor = xml.find(dist + "module")
            assert descriptor is not None and descriptor.get(dist + "type") == "asset-pack", "Unexpected module type"
            assert descriptor.find(f"{dist}delivery/{dist}install-time") is not None, "Assets require install-time delivery"
            packs.append(module)
        for entry in entries:
            if not entry.filename.endswith(".so"):
                continue
            assert "/arm64-v8a/" in entry.filename, "Unexpected native architecture"
            elf = archive.read(entry)
            assert elf[:6] == b"\x7fELF\x02\x01", "Expected a little-endian ELF64 binary"
            phoff = struct.unpack_from("<Q", elf, 32)[0]
            entsize, count = struct.unpack_from("<HH", elf, 54)
            alignments = []
            for index in range(count):
                header = phoff + entsize * index
                if struct.unpack_from("<I", elf, header)[0] == 1:
                    alignments.append(struct.unpack_from("<Q", elf, header + 48)[0])
            assert alignments and all(value >= 16384 for value in alignments), f"16 KB alignment failure: {entry.filename}"
            libraries.append({"path": entry.filename, "loadSegmentAlignments": alignments})
        assert libraries, "Native libraries missing"
        sizes = {module: {"compressedBytes": sum(e.compress_size for e in entries if e.filename.startswith(module + "/")),
                          "uncompressedBytes": sum(e.file_size for e in entries if e.filename.startswith(module + "/"))}
                 for module in modules}

    report = {
        "status": "passed",
        "bundle": str(bundle), "bytes": bundle.stat().st_size,
        "sha256": hashlib.file_digest(bundle.open("rb"), "sha256").hexdigest(),
        "package": manifest.get("package"), "versionName": manifest.get(android + "versionName"),
        "versionCode": int(manifest.get(android + "versionCode")),
        "minSdk": int(uses_sdk.get(android + "minSdkVersion")),
        "targetSdk": int(uses_sdk.get(android + "targetSdkVersion")), "debuggable": False,
        "uploadCertificateSha256": hashlib.sha256(expected_der).hexdigest(),
        "installTimeAssetPacks": packs, "moduleSizes": sizes,
        "nativeLibraries16Kb": libraries,
        "bundlePageAlignment": config.get("optimizations", {}).get("uncompressNativeLibraries", {}),
        "physicalDeviceTest": "pending", "playConsoleAcceptance": "pending",
    }
    (directory / "verification.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps({key: value for key, value in report.items() if key != "nativeLibraries16Kb"}, indent=2))


if __name__ == "__main__":
    main()
