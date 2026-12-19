"""Provision pinned BGE-reranker-v2-m3 context selection ONNX weights for the selected execution provider."""

import argparse
import hashlib
import os
from pathlib import Path
import stat
import subprocess
import urllib.request
import uuid


REPOSITORY = 'onnx-community/bge-reranker-v2-m3-ONNX'
REVISION = '6f5ff65298512715a1e669753bc754d2bc8f367b'
MODEL_NAME = 'BGE-reranker-v2-m3'
TOKENIZER_REPOSITORY = 'BAAI/bge-reranker-v2-m3'
TOKENIZER_REVISION = '953dc6f6f85a1b2dbfca4c34a2796e7dde08d41e'
COMMON_FILES = {
    "config.json": "13dcd6c31d9fec9d1d8e158702072f62d7fa7d312a64b9fe057bec9a08cfe41a",
    "tokenizer.json": "69564b696052886ed0ac63fa393e928384e0f8caada38c1f4864a9bfbf379c15",
    "tokenizer_config.json": "7e4c1cc848840aeccdd763458c18dd525eb0f795c992e00ebe9c28554e7db2d4",
    "special_tokens_map.json": "8c785abebea9ae3257b61681b4e6fd8365ceafde980c21970d001e834cf10835",
    "sentencepiece.bpe.model": "cfc8146abe2a0488e9e2a0c56de7952f7c11ab059eca145a0a727afce0db2865",
    "README.md": "c887aa6dd2598f908bf0582ca7068cc816585c7a1b6a07df305b631ede0cb174"
}
CPU_MODEL = ('onnx/model_int8.onnx', '912fc1215c2dbff6499700534bd8d31253af01573861abbfc43afd1fab6cce5d')
PORTABLE_MODEL = ('onnx/model_fp16.onnx', '9b26f9185d2d26051f724c9fc3565e5d9614a9dd459b784c806c246232a70fe3')
PORTABLE_SUPPORT_FILES = {}


def normalize_provider(value: str) -> str:
    value = value.strip().lower()
    return "cpu" if value == "default" else value


def digest(path: Path) -> str:
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def ensure_file(target: Path, relative: str, expected_hash: str) -> None:
    path = target / relative
    if path.is_file() and digest(path) == expected_hash:
        return
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(path.name + "." + uuid.uuid4().hex + ".part")
    repository, revision = (REPOSITORY, REVISION) if relative.startswith("onnx/") else (TOKENIZER_REPOSITORY, TOKENIZER_REVISION)
    url = f"https://huggingface.co/{repository}/resolve/{revision}/{relative}?download=true"
    print(f"Downloading selection model file: {relative}", flush=True)
    try:
        with urllib.request.urlopen(url, timeout=60) as response, temporary.open("wb") as stream:
            received = 0
            next_report = 16 * 1024 * 1024
            while block := response.read(64 * 1024):
                stream.write(block)
                received += len(block)
                if received >= next_report:
                    print(f"Downloaded {relative}: {received // (1024 * 1024)} MB", flush=True)
                    next_report += 16 * 1024 * 1024
        if digest(temporary) != expected_hash:
            raise RuntimeError(f"SHA-256 mismatch for {relative}; cached model was not replaced.")
        os.replace(temporary, path)
    finally:
        temporary.unlink(missing_ok=True)


def ensure_model_link(link: Path | None, target: Path) -> None:
    if link is None:
        return
    link = link.expanduser().absolute()
    if os.path.lexists(link):
        if link.exists() and os.path.samefile(link, target):
            return
        if link.is_symlink():
            link.unlink()
        elif os.name == "nt" and link.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            os.rmdir(link)  # Remove only the directory junction, never its target.
        else:
            raise RuntimeError(f"Model link path exists and is not a link: {link}")
    link.parent.mkdir(parents=True, exist_ok=True)
    if os.name == "nt":
        environment = os.environ.copy()
        environment["FLOWBLOX_SELECTION_LINK"] = str(link)
        environment["FLOWBLOX_SELECTION_TARGET"] = str(target)
        subprocess.check_call(
            'mklink /J "%FLOWBLOX_SELECTION_LINK%" "%FLOWBLOX_SELECTION_TARGET%"',
            shell=True,
            env=environment,
        )
    else:
        link.symlink_to(target, target_is_directory=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--provider", type=normalize_provider, choices=("cpu", "cuda", "directml", "openvino"), default="cpu")
    parser.add_argument("--model-root-directory", type=Path, default=Path.home() / ".flowblox" / "onnx" / "context-selection")
    parser.add_argument("--model-directory-link", type=Path)
    arguments = parser.parse_args()
    target = (arguments.model_root_directory / MODEL_NAME).expanduser().resolve()
    for relative, expected_hash in COMMON_FILES.items():
        ensure_file(target, relative, expected_hash)
    # GPU providers receive portable weights, never the CPU-only quantized graph.
    relative, expected_hash = CPU_MODEL if arguments.provider == "cpu" else PORTABLE_MODEL
    ensure_file(target, relative, expected_hash)
    if arguments.provider != "cpu":
        for support_file, support_hash in PORTABLE_SUPPORT_FILES.items():
            ensure_file(target, support_file, support_hash)
    ensure_model_link(arguments.model_directory_link, target)
    print(f"BGE-reranker-v2-m3 context selection ready ({arguments.provider}): {target / relative}", flush=True)


if __name__ == "__main__":
    main()
