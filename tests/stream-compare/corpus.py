"""Build 16 kHz mono inputs: public human speech and synthetic commands.
The phrase list was fixed before either model was run."""
import hashlib, json, pathlib, subprocess, sys, tarfile
import numpy as np, sherpa_onnx, soundfile as sf

root = pathlib.Path(sys.argv[1]); root.mkdir(parents=True)
rows, rng = [], np.random.default_rng(20261230)

def add(name, audio, text, kind):
    audio = np.clip(np.asarray(audio, np.float32), -1, 1)
    sf.write(root / f"{name}.wav", audio, 16000, subtype="PCM_16")
    rows.append({"file": f"{name}.wav", "text": text, "kind": kind})

def resample(audio, rate):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-f", "f32le", "-ar", str(rate), "-ac", "1", "-i", "-",
                          "-f", "f32le", "-ar", "16000", "-"], input=np.asarray(audio, np.float32).tobytes(),
                         stdout=subprocess.PIPE, check=True).stdout
    return np.frombuffer(raw, np.float32)

speech = pathlib.Path("LibriSpeech/test-clean")
clips = []
for speaker in sorted(p for p in speech.iterdir() if p.is_dir()):
    kept = 0
    for listing in sorted(speaker.rglob("*.trans.txt")):
        for line in listing.read_text().splitlines():
            name, text = line.split(" ", 1)
            audio, rate = sf.read(listing.parent / f"{name}.flac", dtype="float32")
            assert rate == 16000
            if kept < 4 and 2 <= len(audio) / rate <= 12:
                clips.append(audio); add("human-" + name, audio, text, "human"); kept += 1
assert len(rows) >= 150, len(rows)

m = "kokoro/"
tts = sherpa_onnx.OfflineTts(sherpa_onnx.OfflineTtsConfig(model=sherpa_onnx.OfflineTtsModelConfig(
    kokoro=sherpa_onnx.OfflineTtsKokoroModelConfig(model=m + "model.int8.onnx", voices=m + "voices.bin", tokens=m + "tokens.txt",
        data_dir=m + "espeak-ng-data", dict_dir=m + "dict", lexicon=m + "lexicon-us-en.txt"), num_threads=4)))
babble = np.concatenate(clips)
for i, phrase in enumerate(pathlib.Path(sys.argv[2]).read_text().splitlines()):
    for voice in (0, 5, 11, 16, 21, 26):
        made = tts.generate(phrase, sid=voice, speed=1.0)
        audio = resample(made.samples, made.sample_rate)
        add(f"command-{i:02}-{voice}", audio, phrase, "command")
        # Other people talking 10 dB below the speaker.
        start = int(rng.integers(0, len(babble) - len(audio)))
        noise = babble[start:start + len(audio)]
        gain = np.sqrt(np.mean(audio ** 2) / max(np.mean(noise ** 2), 1e-9) / 10)
        mixed = audio + noise * gain
        add(f"babble-{i:02}-{voice}", mixed / max(1, np.abs(mixed).max()), phrase, "babble")
(root / "inputs.json").write_text(json.dumps(rows))
print(len(rows), "inputs", hashlib.sha256(b"".join((root / r["file"]).read_bytes() for r in rows)).hexdigest())
