"""Shadow Garden local accompaniment preparation. Nothing uploads song audio.

The Windows setup pins Demucs 4.0.1. The model weights are downloaded from
Demucs' configured upstream on first use; the resulting pair is cached locally.
"""
import argparse
import contextlib
import json
import math
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import time
import uuid
from datetime import datetime, timezone

MAX_SECONDS = 1200
STATUS_PATH = None
CURRENT_STAGE = "starting"


class Cancelled(Exception):
    pass


def publish(message, stage=None, percent=-1, completed=False, success=False, error=""):
    global CURRENT_STAGE
    if stage is not None:
        CURRENT_STAGE = stage
    if STATUS_PATH:
        atomic_json(STATUS_PATH, {"Stage": CURRENT_STAGE, "Message": message, "Percent": percent,
                                  "Completed": completed, "Success": success, "Error": error,
                                  "UpdatedUtc": datetime.now(timezone.utc).isoformat()})
    print(json.dumps({"message": message}, ensure_ascii=True), flush=True)


def atomic_json(path, value):
    path = Path(path)
    temporary = path.with_name(path.name + "." + uuid.uuid4().hex + ".writing")
    try:
        with temporary.open("w", encoding="utf-8") as stream:
            json.dump(value, stream, ensure_ascii=True)
            stream.flush()
            os.fsync(stream.fileno())
        # Windows readers briefly deny replacement while opening a status file.
        # A progress poll must not abort an otherwise healthy separation job.
        for attempt in range(9):
            try:
                os.replace(temporary, path)
                break
            except PermissionError:
                if attempt == 8:
                    raise
                time.sleep(.025 * (attempt + 1))
    finally:
        temporary.unlink(missing_ok=True)


def check_cancel(path):
    if Path(path).exists():
        raise Cancelled("Instrumental preparation cancelled.")


class ProgressStream:
    def __init__(self, cancel):
        self.cancel = cancel
        self.last = 0

    def write(self, text):
        check_cancel(self.cancel)
        match = re.search(r"(\d{1,3})%", text)
        if match and time.monotonic() - self.last >= 1:
            publish("Separating audio — current model pass " + match.group(1) + "%", "separating", int(match.group(1)))
            self.last = time.monotonic()
        return len(text)

    def flush(self):
        check_cancel(self.cancel)

    def isatty(self):
        return False


def decode_audio(source, target, cancel, ffmpeg):
    import soundfile as sf
    # A PCM WAV avoids platform differences in torchaudio's MP3/FLAC decoders.
    # Decode at most one second beyond the supported length, then reject it.
    check_cancel(cancel)
    args = [ffmpeg, "-nostdin", "-hide_banner", "-loglevel", "error", "-xerror", "-y",
            "-i", str(source), "-vn", "-ac", "2", "-ar", "44100",
            "-t", str(MAX_SECONDS + 1), "-c:a", "pcm_f32le", str(target)]
    errors = Path(target).with_suffix(".ffmpeg.log")
    with errors.open("wb") as output:
        process = subprocess.Popen(args, stdout=subprocess.DEVNULL, stderr=output)
        try:
            while process.poll() is None:
                check_cancel(cancel)
                time.sleep(.1)
            if process.returncode:
                raise RuntimeError("The song could not be decoded: " + errors.read_text(encoding="utf-8", errors="replace")[-2000:])
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
    check_cancel(cancel)
    info = sf.info(str(target))
    if info.duration > MAX_SECONDS:
        raise ValueError("AI preparation supports local songs up to 20 minutes.")
    if info.frames < 2 or info.samplerate != 44100 or info.channels != 2:
        raise ValueError("The source audio is empty or has an invalid decoded format.")


@contextlib.contextmanager
def cache_lock(folder, name="preparing.lock"):
    # OS locks release on process exit, including cancellation and crashes.
    # Keep the lock file: unlinking a locked inode can admit a second process.
    lock = Path(folder) / name
    with lock.open("a+b") as stream:
        if stream.tell() == 0:
            stream.write(b"0")
            stream.flush()
        stream.seek(0)
        try:
            if os.name == "nt":
                import msvcrt
                msvcrt.locking(stream.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                import fcntl
                fcntl.lockf(stream.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB, 1)
        except OSError as error:
            raise RuntimeError("This song is already being prepared in another instance.") from error
        try:
            yield
        finally:
            stream.seek(0)
            if os.name == "nt":
                msvcrt.locking(stream.fileno(), msvcrt.LK_UNLCK, 1)
            else:
                fcntl.lockf(stream.fileno(), fcntl.LOCK_UN, 1)


def choose_device(torch, requested):
    if requested not in ("auto", "cpu", "cuda"):
        raise ValueError("Unknown processing device.")
    if requested == "cuda" and not torch.cuda.is_available():
        raise RuntimeError("CUDA is unavailable. Run GPU setup or choose Auto / CPU.")
    return "cuda" if requested != "cpu" and torch.cuda.is_available() else "cpu"


def pair_gain(instrumental, vocals, np):
    # Preserve relative stem loudness. Every guide mix from 0 to 100% is a
    # convex combination of instrumental and instrumental+vocals.
    peaks = (float(np.max(np.abs(instrumental))), float(np.max(np.abs(vocals))),
             float(np.max(np.abs(instrumental + vocals))))
    if not all(math.isfinite(peak) for peak in peaks):
        raise RuntimeError("The separation engine produced non-finite audio.")
    peak = max(peaks)
    return min(1.0, .98 / max(peak, .000001))


def validate_request(request):
    if not isinstance(request, dict):
        raise ValueError("The preparation job must be a JSON object.")
    for field in ("Source", "Folder", "CancelFile"):
        if not isinstance(request.get(field), str) or not request[field].strip():
            raise ValueError("The preparation job is missing " + field + ". Start it again from Singing Room.")
    if request.get("Device", "auto") not in ("auto", "cpu", "cuda"):
        raise ValueError("Unknown processing device.")
    if request.get("Profile", "studio") not in ("studio", "fast"):
        raise ValueError("Unknown instrumental quality.")


def validate_original(request):
    # The worker processes a safe snapshot. Check the actual library song before
    # publishing, so a tag editor/replacement cannot poison its previous cache.
    if "OriginalSource" not in request:
        return
    try:
        info = Path(request["OriginalSource"]).stat()
        ticks = info.st_mtime_ns // 100 + 621355968000000000
        matches = info.st_size == int(request["OriginalLength"]) and ticks == int(request["OriginalModifiedUtcTicks"])
    except (OSError, KeyError, TypeError, ValueError):
        matches = False
    if not matches:
        raise RuntimeError("The original song changed while preparing. Prepare it again.")


def validate_pair(pair, expected_frames, sample_rate, sf):
    for name in ("instrumental.wav", "vocals.wav"):
        info = sf.info(str(Path(pair) / name))
        if (info.frames != expected_frames or info.samplerate != sample_rate or
                info.channels != 2 or info.subtype != "PCM_24"):
            raise RuntimeError("The saved audio pair is incomplete or has an unexpected format. Prepare it again.")


def retire_generations(folder, current, previous):
    # Keep the new pair and the pair it replaced. Earlier generations are safe
    # to retire after publication; Windows may keep an in-use pair locked.
    folder = Path(folder)
    root = folder.resolve()
    try:
        published = json.loads((folder / "backing.json").read_text(encoding="utf-8-sig")).get("Generation", "")
    except (OSError, ValueError, AttributeError):
        return
    for candidate in folder.glob("prepared-*"):
        if (candidate.name in (current, previous, published) or
                not re.fullmatch(r"prepared-[a-f0-9]{32}", candidate.name) or
                candidate.is_symlink() or candidate.resolve().parent != root):
            continue
        if candidate.is_dir():
            try:
                shutil.rmtree(candidate)
            except OSError:
                pass


def commit_pair(pair, folder, request, metadata):
    # Preparation already holds preparing.lock. A separate publication lock
    # also makes this helper safe for a future cache/import-only caller.
    with cache_lock(folder, "publishing.lock"):
        return _commit_pair_locked(pair, folder, request, metadata)


def _commit_pair_locked(pair, folder, request, metadata):
    folder = Path(folder)
    manifest = folder / "backing.json"
    previous = ""
    if manifest.is_file() and manifest.stat().st_size <= 32768:
        try:
            previous = json.loads(manifest.read_text(encoding="utf-8-sig")).get("Generation", "")
        except (OSError, ValueError, AttributeError):
            pass
    check_cancel(request["CancelFile"])
    validate_original(request)
    generation = "prepared-" + uuid.uuid4().hex
    destination = folder / generation
    committed = False
    try:
        os.replace(pair, destination)
        check_cancel(request["CancelFile"])
        validate_original(request)
        atomic_json(manifest, dict(metadata, Generation=generation))
        committed = True
    finally:
        if not committed and destination.is_dir():
            shutil.rmtree(destination, ignore_errors=True)
    retire_generations(folder, generation, previous)
    return generation


def reuse_pair(folder, request, sf):
    if not request.get("ReuseExisting", False):
        return False
    try:
        manifest = Path(folder) / "backing.json"
        if manifest.stat().st_size > 32768:
            return False
        value = json.loads(manifest.read_text(encoding="utf-8-sig"))
        generation = value.get("Generation", "")
        if value.get("Version") != 1 or not value.get("HasVocals") or not re.fullmatch(r"prepared-[a-f0-9]{32}", generation):
            return False
        model = value.get("Model", "")
        expected = "studio" if "htdemucs_ft" in model else "fast" if "htdemucs" in model else ""
        if value.get("Profile", expected) != request.get("Profile", "studio"):
            return False
        pair = Path(folder) / generation
        if pair.is_symlink() or pair.resolve().parent != Path(folder).resolve():
            return False
        info = sf.info(str(pair / "instrumental.wav"))
        if info.frames < 2:
            return False
        validate_pair(pair, info.frames, 44100, sf)
    except (OSError, ValueError, TypeError, AttributeError, RuntimeError):
        return False
    check_cancel(request["CancelFile"])
    validate_original(request)
    publish("Using the completed local instrumental already cached for this song and quality.", "ready", 100, True, True)
    return True


def prepare(request):
    validate_request(request)
    check_cancel(request["CancelFile"])
    validate_original(request)
    import numpy as np
    import torch
    import soundfile as sf
    import imageio_ffmpeg
    from demucs.pretrained import get_model
    from demucs.apply import apply_model

    source = Path(request["Source"])
    folder = Path(request["Folder"])
    cancel = Path(request["CancelFile"])
    if not source.is_file():
        raise ValueError("Choose an existing local audio file.")
    before = source.stat()
    folder.mkdir(parents=True, exist_ok=True)
    with cache_lock(folder):
        if reuse_pair(folder, request, sf):
            return
        for stale in folder.glob("prepare-*"):
            if stale.is_dir():
                shutil.rmtree(stale)
        with tempfile.TemporaryDirectory(prefix="prepare-", dir=folder) as temporary:
            temporary = Path(temporary)
            check_cancel(cancel)
            publish("Decoding the local song…", "decoding")
            decoded = temporary / "source.wav"
            decode_audio(source, decoded, cancel, imageio_ffmpeg.get_ffmpeg_exe())
            frames, sample_rate = sf.read(str(decoded), dtype="float32", always_2d=True)
            if len(frames) < 2 or not np.isfinite(frames).all():
                raise ValueError("The source audio is empty or invalid.")
            check_cancel(cancel)
            torch.set_num_threads(2)
            torch.manual_seed(0)
            device = choose_device(torch, request.get("Device", "auto"))
            profile = request.get("Profile", "studio")
            if profile not in ("studio", "fast"):
                raise ValueError("Unknown instrumental quality.")
            model_name = "htdemucs_ft" if profile == "studio" else "htdemucs"
            shifts, overlap = (2, .5) if profile == "studio" else (1, .25)
            publish("Loading " + model_name + " (first use downloads weights)…", "loading")
            model = get_model(model_name)
            model.eval()
            if model.samplerate != sample_rate or model.audio_channels != 2:
                raise RuntimeError("The installed model has an unexpected audio format.")
            waveform = torch.from_numpy(frames.T.copy())
            expected_frames = len(frames)
            del frames
            reference = waveform.mean(0)
            mean, std = reference.mean(), reference.std()
            if std.item() < .00001:
                raise ValueError("The source is silent; there are no vocals to separate.")
            normalised = (waveform - mean) / std
            progress = ProgressStream(cancel)

            def separate(on_device):
                publish("Separating locally on " + on_device.upper() + (" — four fine-tuned models, two shifts each…" if profile == "studio" else " — faster single-model preparation…"), "separating")
                check_cancel(cancel)
                with torch.no_grad(), contextlib.redirect_stderr(progress):
                    return apply_model(model, normalised[None], device=on_device,
                                       shifts=shifts, split=True, overlap=overlap, segment=7,
                                       progress=True, num_workers=0)[0]

            try:
                separated = separate(device)
            except torch.cuda.OutOfMemoryError:
                if device != "cuda":
                    raise
                model.to("cpu")
                torch.cuda.empty_cache()
                device = "cpu"
                publish("GPU memory was exhausted; retrying on CPU…", "separating")
                separated = separate(device)
            check_cancel(cancel)
            separated = separated * std + mean
            voice_index = model.sources.index("vocals")
            vocals = separated[voice_index].cpu().numpy().T.copy()
            instrumental = separated[[i for i in range(len(model.sources)) if i != voice_index]].sum(0).cpu().numpy().T.copy()
            del separated, normalised, waveform, reference
            if instrumental.shape != (expected_frames, 2) or vocals.shape != instrumental.shape:
                raise RuntimeError("The separation engine produced an incomplete audio pair.")
            gain = pair_gain(instrumental, vocals, np)
            publish("Saving matching 24-bit instrumental and guide vocals…", "saving")
            pair = temporary / "pair"
            pair.mkdir()
            sf.write(str(pair / "instrumental.wav"), instrumental * gain, sample_rate, subtype="PCM_24")
            check_cancel(cancel)
            sf.write(str(pair / "vocals.wav"), vocals * gain, sample_rate, subtype="PCM_24")
            validate_pair(pair, expected_frames, sample_rate, sf)
            after = source.stat()
            if before.st_size != after.st_size or before.st_mtime_ns != after.st_mtime_ns:
                raise RuntimeError("The source song changed during preparation. Prepare it again.")
            check_cancel(cancel)
            # Publish one new pair, then its manifest. Cancellation preserves the
            # prior completed pair even between file writes or during a re-prepare.
            commit_pair(pair, folder, request, {"Version": 1, "Model": ("Studio · htdemucs_ft · 2 shifts · 50% overlap" if profile == "studio" else "Faster · htdemucs · 1 shift · 25% overlap"),
                                   "Device": device, "Profile": profile, "HasVocals": True})
            publish("Instrumental ready. Artist guide vocals are off for instrumental-only playback.", "ready", 100, True, True)


def check_engine(download_model=False, profile="studio", device="auto"):
    publish("Checking the 64-bit AI libraries…", "checking")
    import torch
    import demucs
    import torchaudio
    import soundfile
    import imageio_ffmpeg
    from importlib.metadata import version
    if version("demucs") != "4.0.1" or not torch.__version__.startswith("2.5.1") or not torchaudio.__version__.startswith("2.5.1"):
        raise RuntimeError("The AI environment differs from the supported versions. Run setup again.")
    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    if not Path(ffmpeg).is_file() and shutil.which(ffmpeg) is None:
        raise RuntimeError("The audio decoder is unavailable.")
    import struct
    if struct.calcsize("P") != 8:
        raise RuntimeError("The AI engine needs 64-bit Python. Run repair setup.")
    choose_device(torch, device)
    if download_model:
        from demucs.pretrained import get_model
        name = "htdemucs_ft" if profile == "studio" else "htdemucs"
        publish("Downloading / checking " + name + " model weights…", "loading")
        model = get_model(name)
        if model.samplerate != 44100 or model.audio_channels != 2 or "vocals" not in model.sources:
            raise RuntimeError("The downloaded model has an unexpected format.")
        del model
    publish("Local AI engine ready; " + ("CUDA available." if torch.cuda.is_available() else "CPU available."), "ready", 100, True, True)


def main(argv=None):
    global STATUS_PATH, CURRENT_STAGE
    STATUS_PATH = None
    CURRENT_STAGE = "starting"
    parser = argparse.ArgumentParser()
    parser.add_argument("--job")
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--download-model", action="store_true")
    parser.add_argument("--profile", choices=("studio", "fast"), default="studio")
    parser.add_argument("--device", choices=("auto", "cpu", "cuda"), default="auto")
    parser.add_argument("--status")
    args = parser.parse_args(argv)
    try:
        STATUS_PATH = args.status
        if args.check:
            check_engine(args.download_model, args.profile, args.device)
        elif args.job:
            with open(args.job, encoding="utf-8-sig") as stream:
                request = json.load(stream)
            if isinstance(request, dict):
                STATUS_PATH = request.get("StatusFile", args.status)
            publish("AI worker started; checking the local song…", "starting")
            prepare(request)
        else:
            parser.error("Pass --job or --check.")
        return 0
    except Cancelled as error:
        try:
            publish(str(error), "cancelled", completed=True, error=str(error))
        except OSError as status_error:
            print("Cancelled; status file unavailable: " + str(status_error), file=sys.stderr, flush=True)
        return 130
    except Exception as error:
        detail = type(error).__name__ + ": " + str(error)
        try:
            publish("Preparation failed: " + detail, "failed", completed=True, error=detail)
        except OSError as status_error:
            print("Preparation failed: " + detail + "; status file unavailable: " + str(status_error), file=sys.stderr, flush=True)
        return 1


if __name__ == "__main__":
    sys.exit(main())
