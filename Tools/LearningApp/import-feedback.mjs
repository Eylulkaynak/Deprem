import { readFile, writeFile } from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';

// Bake the source app's Web Audio cues so the mobile player only plays audio clips.
export async function importFeedback(source, destination) {
  const script = await readFile(path.join(source, 'src/systems/audio.js'), 'utf8');
  const cueLiteral = script.match(/const SFX_CUES = (\{[\s\S]*?\n\});/);
  if (!cueLiteral) throw new Error('Missing SFX_CUES in source audio manager');
  const cues = vm.runInNewContext('(' + cueLiteral[1] + ')', {}, { timeout: 1000 });
  const rate = 44100;
  for (const [name, notes] of Object.entries(cues)) {
    const samples = new Float32Array(Math.ceil(Math.max(...notes.map(n => n.time + n.duration)) * rate));
    for (const note of notes) {
      let phase = 0;
      const start = Math.round(note.time * rate);
      for (let i = 0; i < Math.floor(note.duration * rate) && start + i < samples.length; i++) {
        const t = i / rate;
        const freq = note.frequency * ((note.frequencyEnd ?? note.frequency) / note.frequency) ** (t / note.duration);
        const wave = note.type === 'triangle' ? 2 * Math.asin(Math.sin(phase)) / Math.PI :
          note.type === 'sawtooth' ? 2 * (phase / (2 * Math.PI) % 1) - 1 :
          note.type === 'square' ? Math.sign(Math.sin(phase)) : Math.sin(phase);
        const gain = t < .012 ? note.gain * t / .012 :
          note.gain * (.0001 / note.gain) ** ((t - .012) / (note.duration - .012));
        samples[start + i] += wave * gain;
        phase += 2 * Math.PI * freq / rate;
      }
    }
    const wav = Buffer.alloc(44 + samples.length * 2);
    wav.write('RIFF'); wav.writeUInt32LE(wav.length - 8, 4); wav.write('WAVEfmt ', 8);
    wav.writeUInt32LE(16, 16); wav.writeUInt16LE(1, 20); wav.writeUInt16LE(1, 22);
    wav.writeUInt32LE(rate, 24); wav.writeUInt32LE(rate * 2, 28); wav.writeUInt16LE(2, 32);
    wav.writeUInt16LE(16, 34); wav.write('data', 36); wav.writeUInt32LE(samples.length * 2, 40);
    samples.forEach((v, i) => wav.writeInt16LE(Math.round(Math.max(-1, Math.min(1, v)) * 32767), 44 + i * 2));
    await writeFile(path.join(destination, name + '.wav'), wav);
  }
}
