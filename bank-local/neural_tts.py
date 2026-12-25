"""Offline Marathi speech synthesis using the local Indic Tiny TTS ONNX model."""
from pathlib import Path
import sys

MODEL_DIR = Path(__file__).resolve().parent / ".models" / "indic-marathi"
MODEL_REVISION = "350f922dbd6b0b6d4f54cbc26e804ce7f24bca6d"
VOICE = "female"

def shorten_long_pauses(samples, rate):
    """Remove the middle of unusually long quiet gaps, preserving short pauses."""
    import numpy as np
    frame = max(1, int(rate * 0.02))
    count = len(samples) // frame
    if count < 2:
        return samples
    frames = samples[:count * frame].reshape(count, frame)
    quiet = np.sqrt(np.mean(frames * frames, axis=1)) < 0.004
    edges = np.diff(np.r_[False, quiet, False].astype(np.int8))
    starts, ends = np.flatnonzero(edges == 1), np.flatnonzero(edges == -1)
    pieces, cursor = [], 0
    for start, end in zip(starts, ends):
        if end - start < 40:
            continue
        # Keep about 300 ms of the gap, split across its two ends.
        left, right = (start + 8) * frame, (end - 7) * frame
        pieces.append(samples[cursor:left])
        cursor = right
    pieces.append(samples[cursor:])
    return np.concatenate(pieces)

class IndicMarathiTTS:
    def __init__(self):
        if not (MODEL_DIR / "onnx" / "vocoder.onnx").is_file():
            raise RuntimeError("Marathi model missing. Run download_model.py first.")
        sys.path.insert(0, str(MODEL_DIR))
        from indic_tiny_tts import TinyTTSOnnx
        self.model = TinyTTSOnnx.from_pretrained(str(MODEL_DIR), threads=2,
                                                providers=["CPUExecutionProvider"])

    def render(self, text):
        import numpy as np
        samples = self.model.synthesize(text, voice=VOICE, seed=0)
        samples = np.asarray(samples, dtype=np.float32).reshape(-1)
        rate = self.model.sample_rate
        if rate != 24000 or not len(samples) or not np.isfinite(samples).all():
            raise RuntimeError("Unexpected neural TTS output")
        samples = shorten_long_pauses(samples, rate)
        # Low-pass filter before downsampling to telephone PCM.
        x = np.arange(63, dtype=np.float32) - 31
        kernel = np.sinc(x * 0.30) * np.hamming(63)
        kernel /= kernel.sum()
        samples = np.convolve(samples, kernel, mode="same")[::3]
        peak = float(np.max(np.abs(samples)))
        if peak > 0:
            samples = samples * min(1.0, 0.90 / peak)
        return (np.clip(samples, -1, 1) * 32767).astype("<i2").tobytes()
