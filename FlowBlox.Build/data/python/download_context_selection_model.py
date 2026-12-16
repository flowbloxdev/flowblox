"""Provision pinned mMARCO MiniLMv2 context selection ONNX weights for the selected execution provider."""

import argparse
import hashlib
import os
from pathlib import Path
import stat
import subprocess
import urllib.request
import uuid


REPOSITORY = 'cross-encoder/mmarco-mMiniLMv2-L12-H384-v1'
REVISION = '1427fd652930e4ba29e8149678df786c240d8825'
MODEL_NAME = "mMARCO-MiniLMv2-context-selection"
COMMON_FILES = {
    "config.json": "cc2cfe51aa3fd759d21d21acf5dfd6994aa67a3c9210636d22e143699d336c77",
    "tokenizer.json": "62c24cdc13d4c9952d63718d6c9fa4c287974249e16b7ade6d5a85e7bbb75626",
    "tokenizer_config.json": "e7fbfbfa6347b4e414c1cee50d142e2c2f9a895dad68b068ae83a8b564c3837e",
    "special_tokens_map.json": "378eb3bf733eb16e65792d7e3fda5b8a4631387ca04d2015199c4d4f22ae554d",
    "sentencepiece.bpe.model": "cfc8146abe2a0488e9e2a0c56de7952f7c11ab059eca145a0a727afce0db2865",
    "README.md": "474736a65d6393a060119a8dc304563af67af4d8d86ccfee4a05dd0df107fc11"
}
CPU_MODEL = ('onnx/model_quint8_avx2.onnx', '6c2513767fb63d008a4377bef7a7a3555433d9436342bb53e35a3a72ffc52d4b')
PORTABLE_MODEL = ('onnx/model.onnx', '3e9a03ed1e966f7c5288dd4230e3d6a9bf5e3a170a06f1f4241c5bca12c6487c')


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
    url = f"https://huggingface.co/{REPOSITORY}/resolve/{REVISION}/{relative}"
    print(f"Downloading selection model file: {relative}", flush=True)
    try:
        with urllib.request.urlopen(url, timeout=60) as response, temporary.open("wb") as stream:
            while block := response.read(1024 * 1024):
                stream.write(block)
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
    # GPU providers receive portable FP32 weights, never the CPU-only INT8 graph.
    relative, expected_hash = CPU_MODEL if arguments.provider == "cpu" else PORTABLE_MODEL
    ensure_file(target, relative, expected_hash)
    ensure_model_link(arguments.model_directory_link, target)
    print(f"mMARCO MiniLMv2 context selection ready ({arguments.provider}): {target / relative}", flush=True)


if __name__ == "__main__":
    main()
