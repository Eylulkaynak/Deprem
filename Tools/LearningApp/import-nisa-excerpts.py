"""Install the sentence edits from the project's original Nisa recordings, offline."""
import argparse
from functools import lru_cache
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import uuid


def install_joins(ffmpeg, resources, catalog, entries, by_text, directory):
    """Assemble the authored scenarios from the original Nisa readings."""
    sources = {text: e for text, e in by_text.items() if not e.get("joinedResources")}
    def audio_key(text):
        return text.translate(str.maketrans({"I": "ı", "İ": "i"})).lower()
    by_sound = {audio_key(text): entry for text, entry in sources.items()}
    questions = [e for c in catalog["courses"] for e in c["exercises"] if e["kind"] == "question"]
    questions.extend(q for level in catalog["levels"] for q in level.get("questions", []))
    questions.extend(catalog.get("choicePractice", []))
    lines = {q.get(field) for q in questions for field in
             ("situation", "reviewSituation", "prompt", "dailyPrompt", "text", "tip", "success")}
    for q in questions:
        for choice in q.get("choices", []) + q.get("dailyChoices", []):
            lines.update((choice["label"], choice.get("feedback")))
    lines.update(line for q in questions for line in q.get("dailySituations", []))
    lines.update(item["text"] for item in catalog["dailySummaryLines"])
    stems = sorted(sources, key=len, reverse=True)
    sound_stems = sorted(by_sound, key=len, reverse=True)

    @lru_cache(maxsize=None)
    def recorded_parts(line):
        """Resolve a longer scenario into existing Nisa clips at word boundaries."""
        whole = by_sound.get(line)
        if whole:
            return (whole,)
        for stem in sound_stems:
            if line.startswith(stem + " "):
                tail = recorded_parts(line[len(stem) + 1:])
                if tail:
                    return (by_sound[stem], *tail)
        return ()

    count = 0
    for text in sorted(filter(None, lines)):
        if text in sources:
            continue
        item_name = r"(el feneri|düdük|radyo|su|vazo|parfüm|oyuncak)"
        inventory = re.fullmatch(r"(.+?)( yanında)? " + item_name + " ve " + item_name + r" var\.", text)
        if inventory:
            place, beside, item, other = inventory.groups()
            opening = recorded_parts(audio_key(place))
            if not opening:
                raise ValueError(f"No recorded setting for: {place}")
            words = [*(["Yanında"] if beside else []), item, "ve", other, "var."]
            readings = [*opening, *(by_sound[audio_key(word)] for word in words)]
            version = "nisa-inventory-v1/"
        else:
            for first in stems:
                if not text.startswith(first + " "):
                    continue
                rest = text[len(first) + 1:]
                second = by_sound.get(audio_key(rest)) or by_sound.get(audio_key(rest.removesuffix(".")))
                if second:
                    readings = [sources[first], second]
                    break
            else:
                # The narrator speaks the quoted suggestion between its attribution and "dedi".
                readings = recorded_parts(audio_key(text).replace("“", "").replace("”", ""))
                if not readings:
                    raise ValueError(f"No faithful recording for: {text}")
            version = "nisa-join-v1/" if len(readings) == 2 else "nisa-sequence-v1/"
        parts = [entry["resource"] for entry in readings]
        digest = hashlib.sha256((version + "/".join(parts)).encode()).hexdigest()[:24]
        resource = "LearningApp/Narration/Clips/" + digest
        target = resources / (resource + ".mp3")
        if not target.exists():
            output = directory / (digest + ".mp3")
            inputs = [arg for part in parts for arg in ("-i", str(resources / (part + ".mp3")))]
            mix = "[0:a]apad=pad_dur=0.12[a];[a][1:a]concat=n=2:v=0:a=1"
            if len(parts) > 2:
                joins = [f"[{i}:a]apad=pad_dur=0.12[p{i}]" for i in range(len(parts) - 1)]
                mix = ";".join([*joins, "".join(f"[p{i}]" for i in range(len(parts) - 1)) +
                                f"[{len(parts)-1}:a]concat=n={len(parts)}:v=0:a=1"])
            if inventory:
                # Item labels were recorded as separate options. Remove their menu pauses inside the sentence.
                trim = "silenceremove=start_periods=1:start_threshold=-52dB:start_silence=0.012:window=0.008"
                fragments = [f"[{i}:a]apad=pad_dur=0.12[w{i}]" if i < len(opening) - 1 else
                             f"[{i}:a]{trim},areverse,{trim},areverse,apad=pad_dur=0.025[w{i}]" for i in range(len(parts))]
                mix = ";".join([*fragments, "".join(f"[w{i}]" for i in range(len(parts))) + f"concat=n={len(parts)}:v=0:a=1"])
            subprocess.run([ffmpeg, "-v", "error", *inputs, "-filter_complex", mix, "-map_metadata", "-1",
                            "-ac", "1", "-ar", "44100", "-b:a", "128k", str(output)], check=True)
            shutil.copyfile(output, target)
        write_meta(target, resources / (parts[0] + ".mp3"), resource)
        narrator = readings[-1]
        entry = dict(text=text, spoken=text, resource=resource, provider=narrator["provider"],
                     voice=narrator["voice"], model=narrator["model"], joinedResources=parts)
        if text not in by_text:
            entries.append(entry)
            by_text[text] = entry
        elif by_text[text] != entry:
            raise ValueError(f"Conflicting edit: {text}")
        count += 1
    return count


def write_meta(target, original, resource):
    meta = target.with_suffix(".mp3.meta")
    if not meta.exists():
        preset = original.with_suffix(".mp3.meta").read_text(encoding="utf-8")
        guid = uuid.uuid5(uuid.NAMESPACE_URL, resource).hex
        meta.write_text(re.sub(r"(?m)^guid: [0-9a-f]+$", "guid: " + guid, preset), encoding="utf-8")


def install_phrase(ffmpeg, resources, originals, voice, edit, temporary):
    """Assemble a short spoken heading from marked fragments of the original narrator."""
    parts = edit["parts"]
    sources = [originals[part["source"]] for part in parts]
    words = " ".join(part["word"] for part in parts)
    if words != re.sub(r"[,\.]", "", edit["text"]):
        raise ValueError(f"Phrase does not match its fragments: {words}")
    digest = hashlib.sha256(("nisa-phrase-v1/" + json.dumps(parts, sort_keys=True)).encode()).hexdigest()[:24]
    resource = "LearningApp/Narration/Clips/" + digest
    target = resources / (resource + ".mp3")
    inputs, filters = [], []
    for i, (source, part) in enumerate(zip(sources, parts)):
        if source["voice"] != voice or part["word"].lower() not in source["spoken"].lower():
            raise ValueError(f"Unmatched Nisa fragment: {part['word']}")
        start, end = part["start"], part["end"]
        inputs.extend(["-i", str(resources / (source["resource"] + ".mp3"))])
        filters.append(f"[{i}:a]atrim=start={start}:end={end},asetpts=PTS-STARTPTS,"
                       f"afade=t=in:d=0.007,afade=t=out:st={end-start-.007:.4f}:d=0.007,"
                       f"apad=pad_dur={part['pause']}[w{i}]")
    if not target.exists():
        output = temporary / (digest + ".mp3")
        filters.append("".join(f"[w{i}]" for i in range(len(parts))) + f"concat=n={len(parts)}:v=0:a=1[phrase]")
        subprocess.run([ffmpeg, "-v", "error", *inputs, "-filter_complex", ";".join(filters),
                        "-map", "[phrase]", "-map_metadata", "-1", "-ac", "1", "-ar", "44100", "-b:a", "128k",
                        str(output)], check=True)
        shutil.copyfile(output, target)
    first = sources[0]
    write_meta(target, resources / (first["resource"] + ".mp3"), resource)
    return dict(text=edit["text"], spoken=edit["text"], resource=resource, provider=first["provider"],
                voice=voice, model=first["model"], joinedResources=[s["resource"] for s in sources])


def install(ffmpeg):
    here = Path(__file__).resolve().parent
    resources = here.parents[1] / "Assets/LearningApp/Resources"
    manifest_path = resources / "LearningApp/Narration/manifest.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    entries = manifest["entries"]
    originals = {Path(e["resource"]).name: e for e in entries if not e.get("sourceResource") and not e.get("joinedResources")}
    by_text = {e["text"]: e for e in entries}
    edits = json.loads((here / "nisa-excerpts.json").read_text(encoding="utf-8"))
    turkish_case = str.maketrans({"I": "ı", "İ": "i"})
    def recording_text(line):
        return line.translate(turkish_case).lower().replace("112", "yüz on iki").replace("’", "'").replace(";", ".")
    with tempfile.TemporaryDirectory() as temporary:
        for edit in edits:
            if "parts" in edit:
                entry = install_phrase(ffmpeg, resources, originals, manifest["voice"], edit, Path(temporary))
                if entry["text"] not in by_text:
                    entries.append(entry)
                    by_text[entry["text"]] = entry
                elif entry != by_text[entry["text"]]:
                    raise ValueError(f"Conflicting phrase: {entry['text']}")
                continue
            source = originals[edit["source"]]
            text, start, end = edit["text"], edit["start"], edit["end"]
            if source["voice"] != manifest["voice"] or recording_text(text).rstrip(".") not in recording_text(source["spoken"]):
                raise ValueError(f"Excerpt does not match the recording: {text}")
            digest = hashlib.sha256(f"nisa-edit-v1/{edit['source']}/{start}/{end}".encode()).hexdigest()[:24]
            resource = "LearningApp/Narration/Clips/" + digest
            target = resources / (resource + ".mp3")
            original = resources / (source["resource"] + ".mp3")
            if not target.exists():
                output = Path(temporary) / (digest + ".mp3")
                trim = f"atrim=start={start}" + (f":end={end}" if end is not None else "")
                subprocess.run([ffmpeg, "-v", "error", "-i", str(original), "-af",
                                trim + ",asetpts=PTS-STARTPTS,apad=pad_dur=0.10",
                                "-map_metadata", "-1", "-ac", "1", "-ar", "44100", "-b:a", "128k", str(output)], check=True)
                shutil.copyfile(output, target)
            write_meta(target, original, resource)
            entry = dict(text=text, spoken=text, resource=resource, provider=source["provider"],
                         voice=source["voice"], model=source["model"], sourceResource=source["resource"])
            if text in by_text:
                if by_text[text] != entry:
                    raise ValueError(f"An existing recording already owns this line: {text}")
            else:
                entries.append(entry)
                by_text[text] = entry
        catalog = json.loads((resources / "LearningApp/catalog.json").read_text(encoding="utf-8"))
        joined = install_joins(ffmpeg, resources, catalog, entries, by_text, Path(temporary))
        for q in catalog.get("choicePractice", []):
            for line in (q["prompt"], q["text"], *(c["label"] for c in q["choices"])):
                if line not in by_text or by_text[line]["voice"] != manifest["voice"]:
                    raise ValueError(f"Missing Nisa recording for {q['id']}: {line}")
    manifest["elevenLabsEntries"] = sum(e["provider"] == "ElevenLabs" for e in entries)
    temporary = manifest_path.with_suffix(".json.tmp")
    temporary.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    temporary.replace(manifest_path)
    phrases = sum("parts" in edit for edit in edits)
    print(f"{len(edits) - phrases} excerpts, {joined} scenario and question joins and {phrases} composed headings from original Nisa recordings.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--ffmpeg", default="ffmpeg")
    install(parser.parse_args().ffmpeg)
