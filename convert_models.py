import os
import shutil
import subprocess
from pathlib import Path
from huggingface_hub import snapshot_download

root = Path(__file__).resolve().parent
for lang in ("ar", "nl", "en"):
    src = root / "hf" / lang
    out = root / "direct" / lang
    snapshot_download(f"Helsinki-NLP/opus-mt-{lang}-fr", local_dir=str(src),
        allow_patterns=["pytorch_model.bin", "config.json", "generation_config.json",
                        "source.spm", "target.spm", "vocab.json", "tokenizer_config.json", "README.md"])
    out.mkdir(parents=True, exist_ok=True)
    subprocess.run([str(root / "converter/Scripts/ct2-transformers-converter.exe"),
        "--model", str(src), "--output_dir", str(out / "model"),
        "--quantization", "int8", "--force"], check=True)
    for name in ("source.spm", "target.spm", "README.md"):
        shutil.copy2(src / name, out / name)
    print(lang, "prêt", flush=True)
