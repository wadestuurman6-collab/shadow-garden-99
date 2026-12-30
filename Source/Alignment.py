"""Shadow Garden offline vocal onset analysis. Audio stays in memory, results are timestamps only."""
import hashlib
import os
from pathlib import Path
import subprocess
import sys
import time
import numpy as np


def status(text):
    print("stage " + text, flush=True)


def load_separator(root):
    # The fourth fine-tuned htdemucs_ft expert is the one selected for vocals.
    # Require the exact cached checkpoint. There is no remote model fallback.
    file = Path(root) / "models" / "hub" / "checkpoints" / "04573f0d-f3cf25b2.th"
    if not file.is_file():
        raise ValueError("First prepare a Studio instrumental in the Singing Room.")
    with file.open("rb") as stream:
        digest = hashlib.file_digest(stream, "sha256").hexdigest()
    if digest != "f3cf25b222c4eed7cd49dd8b2c9597d50c18bd154090f7b919cfa5f93cf22c49":
        raise ValueError("The local vocal model does not match the installed Studio version.")
    import torch
    from demucs.repo import LocalRepo
    from demucs.apply import apply_model
    torch.set_num_threads(2)
    model = LocalRepo(file.parent).get_model("04573f0d").eval()
    if model.samplerate != 44100 or model.audio_channels != 2 or "vocals" not in model.sources:
        raise ValueError("Incompatible local vocal model.")
    device = "cuda" if torch.cuda.is_available() else "cpu"
    index = model.sources.index("vocals")

    def extract(data):
        nonlocal device
        signal = torch.from_numpy(data.T.copy())
        mean = signal.mean()
        scale = signal.std()
        if scale.item() < .000001:
            return np.zeros(len(data), np.float32)
        normal = (signal - mean) / scale
        with torch.inference_mode():
            def run():
                return apply_model(model, normal[None], device=device, shifts=0, split=True,
                                   segment=7, overlap=.25, num_workers=0)[0, index].mean(0).cpu()
            try:
                vocals = run()
            except torch.cuda.OutOfMemoryError:
                model.to("cpu")
                torch.cuda.empty_cache()
                device = "cpu"
                vocals = run()
        return (vocals * scale).numpy()
    return extract


def features(mono):
    # Per-frame loudness and high-frequency energy, with a 10 ms hop.
    frames = mono[:len(mono)//441*441].reshape(-1, 441)
    return np.sqrt(np.mean(frames**2, axis=1) + 1e-13) + .6 * np.sqrt(
        np.mean(np.diff(frames, axis=1)**2, axis=1) + 1e-13)


def find_attacks(level):
    if len(level) < 15 or not np.isfinite(level).all() or level.max() < .00002:
        return []
    # A local rise must be audible relative to the foreground, not just to a quiet gap.
    floor = max(.00001, np.percentile(level, 95)*.065)
    smoothed = np.convolve(level, [.2, .3, .3, .2], mode="same")
    before = np.maximum(.25*floor, np.convolve(smoothed, np.ones(5)/5, "full")[:len(level)])
    after = np.convolve(smoothed, np.ones(5)/5, "full")[5:]
    ratio = after / before[:-1]
    scores = np.minimum(6., ratio) * np.minimum(1., after/(floor*2))
    chosen = []
    for i in np.where((ratio > 1.62) & (after > floor))[0]:
        if scores[i] < np.max(scores[max(0,i-4):i+5]):
            continue
        if chosen and i-chosen[-1] < 8:
            if scores[i] > scores[chosen[-1]]:
                chosen[-1] = i
        else:
            chosen.append(i)
    return [int(i*10) for i in chosen]


def analyse(filename, root, isolated, duration):
    if not os.path.isfile(filename) or not 0 < duration <= 1200000:
        raise ValueError("Choose a local song under 20 minutes.")
    status("Loading local AI vocal model" if not isolated else "Reading cached Studio vocals")
    extract = (lambda x: x.mean(axis=1)) if isolated else load_separator(root)
    import imageio_ffmpeg
    # No network protocols, playlists, metadata or output files.
    command = [imageio_ffmpeg.get_ffmpeg_exe(), "-v", "error", "-nostdin", "-protocol_whitelist",
               "file,pipe", "-i", filename, "-map", "0:a:0", "-t", str(duration/1000 + 2),
               "-vn", "-sn", "-dn", "-ac", "2", "-ar", "44100", "-f", "f32le", "pipe:1"]
    size = 44100*8
    samples = 0
    energy = []
    with subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                          creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0)) as proc:
        try:
            # Share 1 second of context across successive windows, cropping both margins.
            left = b""
            chunk = proc.stdout.read(21*size)
            while chunk:
                if len(chunk) % 8:
                    raise ValueError("The audio stream ended unexpectedly.")
                middle = chunk[:20*size]
                if len(middle) < 8*441:
                    break
                data = np.frombuffer(left + chunk, dtype="<f4").reshape(-1,2)
                if not np.isfinite(data).all():
                    raise ValueError("The source contains invalid samples.")
                status("Measuring vocal entrances  ·  %d%%" % min(99, round(100000 * samples/44100/duration)))
                voice = extract(data)
                start = len(left)//8
                energy.append(features(voice[start:start+len(middle)//8]))
                samples += len(middle)//8
                left = middle[-size:]
                chunk = chunk[len(middle):] + proc.stdout.read(20*size)
        finally:
            proc.stdout.close()
        if proc.wait() or not energy or abs(samples/44.1-duration)>1500:
            raise ValueError("Audio duration differs from MusicBee or the decoder failed.")
    return find_attacks(np.concatenate(energy))


if __name__ == "__main__":
    try:
        result = analyse(sys.argv[1], sys.argv[2], sys.argv[3]=="stem", int(sys.argv[4]))
        print("hits " + ",".join(map(str,result)),flush=True)
    except ValueError as error:
        print("problem " + str(error),flush=True)
        sys.exit(1)
    except Exception as error:
        print("problem Local vocal analysis failed (" + type(error).__name__ + ").",flush=True)
        sys.exit(2)

