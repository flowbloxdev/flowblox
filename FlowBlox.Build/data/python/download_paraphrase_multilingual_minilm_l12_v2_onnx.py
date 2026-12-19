"""Provision CPU INT8 or portable GPU FP32 embeddings from one pinned model revision.

Pass the resolved AI.Onnx.Provider option through --provider. CPU and GPU exports use
different filenames in the same stable output directory; switching never deletes the
other export. CUDA and DirectML share FP32 weights, but use their own native provider.
Every managed file is checked against the pinned revision before cached data is reused.
"""

from __future__ import annotations

import argparse
import hashlib
import os
from pathlib import Path
import shutil
import sys
import tempfile
from urllib.request import urlopen


REPOSITORY = "sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2"
REVISION = "e8f8c211226b894fcb81acc59f3b34ba3efd5f42"
CPU_MODEL = "onnx/model_quint8_avx2.onnx"
GPU_MODEL = "onnx/model.onnx"
TOKENIZER_FILES = (
    "config.json",
    "tokenizer.json",
    "tokenizer_config.json",
    "special_tokens_map.json",
    "sentencepiece.bpe.model",
    "sentence_bert_config.json",
)
CHECKSUMS = {
    CPU_MODEL: "98a01d88b7de996cdea58c32ca71208c09968d143798814b2ea09d3439dc334f",
    GPU_MODEL: "10f7a088420252b26caf819236ca2c9d2987afd0fc06fec7553b542a5655a05a",
    "config.json": "6300193cb75e01cf80c96decef7187dfb33094d97cc1490b7ead6ff134476e4e",
    "tokenizer.json": "2c3387be76557bd40970cec13153b3bbf80407865484b209e655e5e4729076b8",
    "tokenizer_config.json": "5036ea374ffedd706e3bef33e2e0d6953cb868ef8a490e76e32ba0faa37a6b9b",
    "special_tokens_map.json": "378eb3bf733eb16e65792d7e3fda5b8a4631387ca04d2015199c4d4f22ae554d",
    "sentencepiece.bpe.model": "cfc8146abe2a0488e9e2a0c56de7952f7c11ab059eca145a0a727afce0db2865",
    "sentence_bert_config.json": "70f4448f31320443fe3557cacea5abf2dcc4915dda8c80646bec9f3bb0aa5a1f",
}


def normalize_provider(value: str) -> str:
    value = value.strip().lower()
    return "cpu" if value == "default" else value


def file_hash(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as content:
        while chunk := content.read(1024 * 1024):
            digest.update(chunk)
    return digest.hexdigest()


def ensure_file(target: Path, relative_path: str) -> None:
    destination = target / relative_path
    expected_hash = CHECKSUMS[relative_path]
    if destination.is_file() and file_hash(destination) == expected_hash:
        return

    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(prefix=destination.name + ".", suffix=".download",
                                     dir=destination.parent, delete=False) as staging:
        temporary = Path(staging.name)
    try:
        print(f"Downloading {relative_path}...", flush=True)
        url = f"https://huggingface.co/{REPOSITORY}/resolve/{REVISION}/{relative_path}"
        with urlopen(url, timeout=30) as response, temporary.open("wb") as output:
            shutil.copyfileobj(response, output, length=1024 * 1024)
        if file_hash(temporary) != expected_hash:
            raise RuntimeError(f"Checksum mismatch for {relative_path}; existing model files were preserved.")
        os.replace(temporary, destination)
    finally:
        temporary.unlink(missing_ok=True)


def main() -> None:
    parser = argparse.ArgumentParser(description="Provision the embedding model for FlowBlox's global ONNX provider.")
    parser.add_argument("--provider", type=normalize_provider, required=True,
                        choices=("cpu", "cuda", "directml", "openvino"))
    parser.add_argument("--output-directory", type=Path)
    args = parser.parse_args()
    if args.provider == "directml" and sys.platform != "win32":
        raise RuntimeError("DirectML requires Windows and a compatible GPU driver.")

    target = (args.output_directory or Path(__file__).resolve().parent / "embedding-model").expanduser().resolve()
    model = CPU_MODEL if args.provider == "cpu" else GPU_MODEL
    for relative_path in (*TOKENIZER_FILES, model):
        ensure_file(target, relative_path)

    print(f"Local ONNX embeddings ready ({args.provider}): {target / model}", flush=True)


if __name__ == "__main__":
    main()
