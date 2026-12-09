"""Export Yeniden Yaz from its jam commit and assemble a single offline phone page.

Use a checkout of https://github.com/barissahin06/civil-game-jam.
Install Python Brotli and provide Godot 4.6, its web_nothreads_release.zip and FFmpeg.
Use --prepared to repackage a previously exported mobile build named rewrite.html.
"""
import argparse
import base64
import hashlib
import html
import io
import json
from pathlib import Path
import re
import subprocess
import tarfile
import tempfile
from urllib.request import urlopen
import zipfile

import brotli

PIN = '19ad657288ac3d7d6f9b53abba77da931d562bac'
HERE = Path(__file__).resolve().parent
RESULT = HERE.parents[2] / 'Assets/JamGames/RewriteIt/Resources/JamGames/RewriteIt.html'
DECODER = 'https://registry.npmjs.org/brotli-dec-wasm/-/brotli-dec-wasm-2.3.2.tgz'
DECODER_SHA256 = '5006ea904407e2f44ad6616100de196c39af591b772f764ba66fdd720b5d2ab5'
LICENSES = 'https://raw.githubusercontent.com/godotengine/godot/4.6-stable/'


def replace_once(text, before, after):
    if text.count(before) != 1:
        raise ValueError(f'Unexpected source around {before!r}')
    return text.replace(before, after)


def localize_game(project):
    config = project / 'project.godot'
    text = replace_once(config.read_text(encoding='utf-8'), 'config/name="Rewrite it"', 'config/name="Yeniden Yaz"')
    config.write_text(text, encoding='utf-8')
    campaign = project / 'ui_preview/campaign/campaign_screens.gd'
    text = replace_once(campaign.read_text(encoding='utf-8'), '"REWRITE IT", Rect2(0, 0, 520, 90), 72',
                        '"YENİDEN YAZ", Rect2(0, 0, 520, 90), 66')
    campaign.write_text(text, encoding='utf-8')

    scene = project / 'core/scenes/main.tscn'
    text = replace_once(scene.read_text(encoding='utf-8'),
                        '[node name="Logo" type="TextureRect" parent="TitleSplash"]',
                        '[node name="Logo" type="Label" parent="TitleSplash"]')
    text = replace_once(text,
                        'texture = ExtResource("6_title")\nexpand_mode = 1\nstretch_mode = 5',
                        'theme_override_fonts/font = ExtResource("3_font")\n'
                        'theme_override_font_sizes/font_size = 112\n'
                        'text = "YENİDEN YAZ"\nhorizontal_alignment = 1\nvertical_alignment = 1')
    text = replace_once(text,
                        '[ext_resource type="Texture2D" path="res://assets/branding/rewrite_it.png" id="6_title"]\n',
                        '')
    scene.write_text(text, encoding='utf-8')
    opening = project / 'core/scripts/opening.gd'
    text = replace_once(opening.read_text(encoding='utf-8'),
                        'var title_logo: TextureRect =', 'var title_logo: Label =')
    opening.write_text(text, encoding='utf-8')


def export_game(args, project, output):
    archive = project.parent / 'source.zip'
    subprocess.run(['git', '-C', args.checkout, 'archive', PIN, '--format=zip', '-o', archive, 'our-game'], check=True)
    with zipfile.ZipFile(archive) as files:
        files.extractall(project.parent)
    localize_game(project)
    for metadata in (project / 'assets/events').glob('*.import'):
        if metadata.with_suffix('').suffix.lower() in {'.png', '.jpeg', '.jpg', '.webp'}:
            text = metadata.read_text(encoding='utf-8').replace('compress/mode=0', 'compress/mode=1')
            text = text.replace('compress/lossy_quality=0.7', 'compress/lossy_quality=0.68')
            metadata.write_text(text.replace('process/size_limit=0', 'process/size_limit=320'), encoding='utf-8')
    sound = project / 'assets/sounds/main_game_loop.wav'
    # The original WAV uses ping-pong looping. Preserve both traversals when changing codecs.
    converted = sound.with_suffix('.ogg')
    subprocess.run([
        args.ffmpeg, '-loglevel', 'error', '-y', '-i', sound, '-filter_complex',
        '[0:a]asplit[a][b];[b]areverse[back];[a][back]concat=n=2:v=0:a=1[out]',
        '-map', '[out]', '-ac', '1', '-ar', '22050', '-c:a', 'libvorbis', '-q:a', '1', converted,
    ], check=True)
    music = project / 'core/audio/game_audio.gd'
    text = replace_once(music.read_text(encoding='utf-8'), sound.name, converted.name)
    music.write_text(text, encoding='utf-8')
    opening = project / 'core/scripts/opening.gd'
    text = replace_once(opening.read_text(encoding='utf-8'), 'ATLAMAK İÇİN ESC BASILI TUT', 'ATLAMAK İÇİN EKRANI BASILI TUT')
    text = replace_once(
        text, 'if Input.is_key_pressed(KEY_ESCAPE) else',
        'if (Input.is_key_pressed(KEY_ESCAPE) or Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT)) else',
    )
    opening.write_text(text, encoding='utf-8')
    # Menu callbacks rebuild their controls. Let Godot finish dispatching the touch first.
    kit = project / 'ui_preview/shared/ui_kit.gd'
    text = replace_once(
        kit.read_text(encoding='utf-8'), 'result.pressed.connect(action)',
        'result.pressed.connect(action, CONNECT_DEFERRED)',
    )
    kit.write_text(text, encoding='utf-8')
    with (project / 'export_presets.cfg').open('a', encoding='utf-8') as preset:
        preset.write(f"""
[preset.1]
name="Phone Web"
platform="Web"
runnable=true
dedicated_server=false
export_filter="all_resources"
include_filter="*.json"
exclude_filter="tests/*,addons/*,events/historical/*,assets/sounds/main_game_loop.wav"
export_path=""
[preset.1.options]
custom_template/release="{args.template.resolve().as_posix()}"
variant/extensions_support=false
variant/thread_support=false
html/export_icon=false
progressive_web_app/enabled=false
""")
    cmd = [args.godot, '--headless', '--path', project]
    subprocess.run([*cmd, '--import'], check=True)
    metadata = sound.with_suffix('.ogg.import')
    metadata.write_text(replace_once(metadata.read_text(encoding='utf-8'), 'loop=false', 'loop=true'), encoding='utf-8')
    subprocess.run([*cmd, '--import'], check=True)
    subprocess.run([*cmd, '--export-release', 'Phone Web', output / 'rewrite.html'], check=True)


def package(checkout, exported, target):
    def asset(name):
        return (exported / ('rewrite.' + name)).read_bytes()

    def b64(data):
        return base64.b64encode(data).decode('ascii')

    def script_safe(text):
        return re.sub('</script', r'<\\/script', text, flags=re.I)

    with urlopen(DECODER, timeout=45) as result:
        tar_bytes = result.read()
    if hashlib.sha256(tar_bytes).hexdigest() != DECODER_SHA256:
        raise ValueError('Brotli decoder checksum mismatch')
    with tarfile.open(fileobj=io.BytesIO(tar_bytes), mode='r:gz') as pkg:
        wasm = pkg.extractfile('package/pkg/brotli_dec_wasm_bg.wasm').read()
        module = pkg.extractfile('package/pkg/brotli_dec_wasm.js').read().decode()
        codec_license = pkg.extractfile('package/LICENSE-MIT.txt').read().decode()
    module = re.sub(r'\bexport (?=class |const |function )', '', module)
    module = replace_once(module, 'export{h as initSync,N as default};', 'const initSync=h;')
    module = module.replace('import.meta.url', 'document.baseURI')

    engine = replace_once(asset('js').decode(), 'return fetch(file).then(function (response) {',
                          'return readGameFile(file).then(function (response) {')
    # Android WebView sends both Version/4.0 and Mobile Safari in its Chromium user agent.
    engine = replace_once(
        engine, 'var currentSafariVersion=userAgent.includes("Safari/")&&',
        'var currentSafariVersion=!userAgent.includes("Chrome/")&&userAgent.includes("Safari/")&&',
    )
    for suffix in ('audio.worklet.js', 'audio.position.worklet.js'):
        filename = '`${loadPath}.' + suffix + '`'
        engine = replace_once(engine, 'return ' + filename + ';', 'return soundURL(' + filename + ');')
    source_license = subprocess.check_output(['git', '-C', checkout, 'show', PIN + ':LICENSE']).decode()
    notices = [('Rewrite it · Apache 2.0', source_license), ('Brotli decoder · MIT', codec_license)]
    for title, filename in [('Godot · MIT', 'LICENSE.txt'), ('Godot bileşenleri', 'COPYRIGHT.txt')]:
        with urlopen(LICENSES + filename, timeout=45) as result:
            notices.append((title, result.read().decode()))
    fields = {
        'LICENSES': ''.join(
            f'<details><summary>{html.escape(title)}</summary><pre>{html.escape(notice)}</pre></details>'
            for title, notice in notices
        ),
        'DECODER_JS': script_safe(module),
        'DECODER_WASM': b64(wasm),
        'ENGINE_JS': script_safe(engine),
        'WORKLET': script_safe(json.dumps(asset('audio.worklet.js').decode())),
        'POSITION_WORKLET': script_safe(json.dumps(asset('audio.position.worklet.js').decode())),
    }
    for field, ext in [('WASM', 'wasm'), ('PACK', 'pck')]:
        data = asset(ext)
        encoded = brotli.compress(data, quality=11)
        fields[field] = b64(encoded)
        fields[field + '_SIZE'] = str(len(data))
        print(f'{ext}: {len(data)} bytes, Brotli {len(encoded)} bytes')
    page = (HERE / 'rewrite-phone.html').read_text(encoding='utf-8')
    fields['PHONE_LAYOUT'] = (HERE / 'phone-layout.css').read_text(encoding='utf-8').rstrip()
    page = re.sub(r'@@([A-Z_]+)@@', lambda m: fields[m[1]], page)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(page, encoding='utf-8', newline='\n')
    print(target, target.stat().st_size)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('checkout', type=Path, help='source checkout containing the pinned jam commit')
    parser.add_argument('--godot', default='godot', help='Godot 4.6 executable')
    parser.add_argument('--ffmpeg', default='ffmpeg', help='FFmpeg executable with libvorbis')
    parser.add_argument('--template', type=Path, help='Godot 4.6 web_nothreads_release.zip')
    parser.add_argument('--prepared', type=Path, help='directory with an existing mobile web export')
    parser.add_argument('--out', type=Path, default=RESULT, help='destination HTML')
    args = parser.parse_args()
    subprocess.run(['git', '-C', args.checkout, 'cat-file', '-e', PIN + '^{commit}'], check=True)
    if args.prepared:
        package(args.checkout, args.prepared, args.out)
        return
    if not args.template:
        parser.error('--template is required for a fresh export')
    with tempfile.TemporaryDirectory(prefix='rewrite-phone-') as temp:
        root = Path(temp)
        output = root / 'web'
        output.mkdir()
        export_game(args, root / 'our-game', output)
        package(args.checkout, output, args.out)


if __name__ == '__main__':
    main()
