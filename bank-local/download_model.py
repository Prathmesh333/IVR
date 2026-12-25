"""Download the pinned Marathi ONNX model and its Python frontend once."""
from huggingface_hub import snapshot_download
from neural_tts import MODEL_DIR, MODEL_REVISION

if __name__ == "__main__":
    snapshot_download(
        "sulabhkatiyar/indic-tiny-tts-marathi",
        revision=MODEL_REVISION,
        local_dir=str(MODEL_DIR),
        allow_patterns=["indic_tiny_tts/**", "onnx/*", "config.json", "LICENSE.md", "README.md", "MANIFEST.json"],
    )
    print("Marathi ONNX model ready:", MODEL_DIR)
