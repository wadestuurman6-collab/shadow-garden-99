"""Offline guide analysis. The parent receives short-lived estimates only."""
import os
import runpy
import sys
import subprocess
from pathlib import Path

import numpy as np


def pitch_contour(signal):
    # One 96 ms frame every 50 ms, centred in the interval it describes.
    # Averages of 5 samples tame high-frequency energy before decimation.
    hop, length, rate = 441, 848, 8820
    x = signal[:len(signal)//5*5].reshape(-1, 5).mean(axis=1)
    if not len(x):
        return np.zeros(0, dtype=int)
    pad = (length-hop)//2
    frames = np.lib.stride_tricks.sliding_window_view(
        np.pad(x, (pad, length)), length)[::hop][:int(np.ceil(len(x)/hop))]
    frames = frames - frames.mean(axis=1, keepdims=True)
    power = np.mean(frames**2, axis=1)
    # Normalise by both overlapping windows, not the whole frame.
    spectrum = np.fft.rfft(frames, n=2048, axis=1)
    corr = np.fft.irfft(np.abs(spectrum)**2, axis=1)[:, :150]
    energies = np.pad(np.cumsum(frames.astype(float)**2, axis=1), ((0, 0), (1, 0)))
    lags = np.arange(corr.shape[1])
    normal = np.sqrt(np.maximum(1e-20, energies[:,length-lags] *
                        (energies[:,-1:] - energies[:,lags])))
    corr /= normal
    output = np.zeros(len(frames), dtype=int)
    floor = max(1e-6, np.percentile(power, 93)*.002)
    for i in np.flatnonzero(power >= floor):
        row = corr[i]
        peaks = np.flatnonzero((row[1:-1] > row[:-2]) & (row[1:-1] >= row[2:]))+1
        peaks = peaks[(peaks >= 9) & (peaks <= 147)]
        if not len(peaks):
            continue
        # Favour the shortest reliable period over its multiples.
        valid = peaks[row[peaks] >= max(.67, row[peaks].max()*.90)]
        if not len(valid):
            continue
        j = valid[0]
        a,b,c = row[j-1:j+2]
        lag = j + .5 * (c-a) / max(1e-9, 2*b-a-c)
        output[i] = round(6900 + 1200*np.log2(rate/lag/440.))
    return output


def analyse(path, engine, separated, duration):
    if not os.path.isfile(path) or duration <= 0 or duration > 1200000:
        raise ValueError("Choose a local track up to 20 minutes long.")
    # Reuse the same checked local Demucs expert as alignment.
    engine_api = runpy.run_path(str(Path(__file__).with_name("Alignment.py")))
    status = engine_api["status"]
    status("Reading saved vocals" if separated else "Opening the local vocal model")
    extract = (lambda data: data.mean(axis=1)) if separated else engine_api["load_separator"](engine)
    import imageio_ffmpeg
    command = [imageio_ffmpeg.get_ffmpeg_exe(), "-v", "error", "-nostdin",
               "-protocol_whitelist", "file,pipe", "-i", path, "-map", "0:a:0",
               "-t", str(duration/1000+2), "-vn", "-sn", "-dn", "-ac", "2",
               "-ar", "44100", "-f", "f32le", "pipe:1"]
    second = 44100*8
    samples, frames = 0, []
    with subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                          creationflags=getattr(subprocess, "CREATE_NO_WINDOW",0)) as proc:
        try:
            left = b""
            chunk = proc.stdout.read(21*second)
            while chunk:
                if len(chunk)%8:
                    raise ValueError("Unexpected end of audio stream.")
                middle = chunk[:20*second]
                if len(middle) < 441*8:
                    break
                data = np.frombuffer(left+chunk, dtype="<f4").reshape(-1,2)
                if not np.isfinite(data).all():
                    raise ValueError("Invalid sample data in this track.")
                status("Estimating the lead voice   ·   %d%%" % min(99,round(100*samples/44.1/duration)))
                voice = extract(data)
                start = len(left)//8
                frames.extend(pitch_contour(voice[start:start+len(middle)//8]))
                samples += len(middle)//8
                left = middle[-second:]
                chunk = chunk[len(middle):] + proc.stdout.read(20*second)
        finally:
            proc.stdout.close()
        if proc.wait() or not frames or abs(samples/44.1-duration)>1500:
            raise ValueError("Track duration differs from MusicBee or the decoder failed.")
    # Reject isolated spurious frames. Preserve gaps, rests and note transitions.
    a = np.array(frames)
    padded = np.pad(a,1)
    far = np.abs(np.diff(padded)) > 160
    a[far[1:] & far[:-1]] = 0
    return a


if __name__ == "__main__":
    try:
        result = analyse(sys.argv[1], sys.argv[2], sys.argv[3]=="stem", int(sys.argv[4]))
        if np.count_nonzero(result) < 10:
            raise ValueError("No stable vocal pitch detected. Try a single note exercise.")
        print("guide " + ",".join(map(str,result)),flush=True)
    except ValueError as error:
        print("problem " + str(error),flush=True)
        sys.exit(1)
    except Exception as error:
        print("problem Vocal analysis unavailable ("+type(error).__name__+").",flush=True)
        sys.exit(2)
