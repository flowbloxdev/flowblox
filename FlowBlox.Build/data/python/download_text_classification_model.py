"""Provision pinned multilingual MiniLMv2 NLI weights for the selected execution provider."""

import argparse
import hashlib
import os
from pathlib import Path
import stat
import subprocess
import urllib.request
import uuid


REPOSITORY = "onnx-community/multilingual-MiniLMv2-L6-mnli-xnli-ONNX"
REVISION = "ca5daf3d11b6c4b3143b1f4602a2edfb64c3ad7e"
MODEL_NAME = "multilingual-MiniLMv2-L6-NLI"
COMMON_FILES = {
    "config.json": "3ebbbdf3c3803649b49715fd169207c0f42c4250dfea5dd304b1d8b8f745852a",
    "tokenizer_config.json": "329b7d21f02c6c6c9d358733b03a34a89cd8e4fe36998869a6ab824b98e9bf9d",
    "special_tokens_map.json": "8c785abebea9ae3257b61681b4e6fd8365ceafde980c21970d001e834cf10835",
    "tokenizer.json": "d0091a328b3441d754e481db5a390d7f3b8dabc6016869fd13ba350d23ddc4cd",
    "README.md": "bbf530d28bb3e0f10305414a21fc13c651ec2939582d3e147aed7d8c098e19a5",
    "sentencepiece.bpe.model": "cfc8146abe2a0488e9e2a0c56de7952f7c11ab059eca145a0a727afce0db2865"
}
CPU_MODEL = ("onnx/model_int8.onnx", "55614f3c7da74184742eaa0006b978744437aa91de9ba4913db42f94d7844a8f")
PORTABLE_MODEL = ("onnx/model.onnx", "95743cad9148e16eac551a13ddccd5cef2bd1e3a56e325451a5e9212fea30cc9")
SENTENCEPIECE_REPOSITORY = "MoritzLaurer/multilingual-MiniLMv2-L6-mnli-xnli"
SENTENCEPIECE_REVISION = "0a71e92a985b6e1ad1828cf67ce9c459639c1dca"


def normalize_provider(value: str) -> str:
    value = value.strip().lower()
    return "cpu" if value == "default" else value


def digest(path: Path) -> str:
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def ensure_file(target: Path, relative: str, expected_hash: str, repository: str = REPOSITORY, revision: str = REVISION) -> None:
    path = target / relative
    if path.is_file() and digest(path) == expected_hash:
        return
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(path.name + "." + uuid.uuid4().hex + ".part")
    print(f"Downloading classification model file: {relative}", flush=True)
    try:
        url = f"https://huggingface.co/{repository}/resolve/{revision}/{relative}"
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
        environment["FLOWBLOX_CLASSIFICATION_LINK"] = str(link)
        environment["FLOWBLOX_CLASSIFICATION_TARGET"] = str(target)
        subprocess.check_call(
            'mklink /J "%FLOWBLOX_CLASSIFICATION_LINK%" "%FLOWBLOX_CLASSIFICATION_TARGET%"',
            shell=True,
            env=environment,
        )
    else:
        link.symlink_to(target, target_is_directory=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--provider", type=normalize_provider, choices=("cpu", "cuda", "directml", "openvino"), default="cpu")
    parser.add_argument("--model-root-directory", type=Path, default=Path.home() / ".flowblox" / "onnx" / "text-classification")
    parser.add_argument("--model-directory-link", type=Path)
    arguments = parser.parse_args()
    target = (arguments.model_root_directory / MODEL_NAME).expanduser().resolve()
    for relative, expected_hash in COMMON_FILES.items():
        if relative == "sentencepiece.bpe.model":
            ensure_file(target, relative, expected_hash, SENTENCEPIECE_REPOSITORY, SENTENCEPIECE_REVISION)
        else:
            ensure_file(target, relative, expected_hash)
    relative, expected_hash = CPU_MODEL if arguments.provider == "cpu" else PORTABLE_MODEL
    ensure_file(target, relative, expected_hash, REPOSITORY, REVISION)
    ensure_model_link(arguments.model_directory_link, target)
    print(f"Multilingual MiniLMv2 classification ready ({arguments.provider}): {target / relative}", flush=True)


if __name__ == "__main__":
    main()
