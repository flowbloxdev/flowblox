"""Provision pinned LLMLingua-2-small ONNX weights for the selected execution provider."""

import argparse
import hashlib
import os
from pathlib import Path
import stat
import subprocess
import urllib.request
import uuid


REPOSITORY = "atjsh/llmlingua-2-js-bert-base-multilingual-cased-meetingbank-onnx-v4"
REVISION = "db67b6283d60e7190b32a6b8a8a87c87a6c1375a"
MODEL_NAME = "LLMLingua2-small-onnx"
COMMON_FILES = {
    "config.json": "4f2bb37d041c8595ec24952241a5d27decb3fff03ae048233eebdc2d1b5b68b4",
    "tokenizer.json": "bf1b59b7b11c95f194f51708d918eea378e09d05f84c0e1656dc5180e8117088",
    "tokenizer_config.json": "a532a4e4b860e3d1fcebada29f5a24ea8d54f7357dfdfd1cae23e6f6df70b049",
    "special_tokens_map.json": "5d5b662e421ea9fac075174bb0688ee0d9431699900b90662acd44b2a350503a",
    "vocab.txt": "fe0fda7c425b48c516fc8f160d594c8022a0808447475c1a7c6d6479763f310c",
    "LICENSE": "cfc7749b96f63bd31c3c42b5c471bf756814053e847c10f3eb003417bc523d30",
    "NOTICE": "71fcc5543b5eecbd1f0b0a1e509e49d02a5349b55edcb830844c96558416cccc",
}
CPU_MODEL = ("onnx/model_int8.onnx", "a1268c6b428fe7e3efe217a0cd62fd2a0051fbf8c70aaa20806e2024164809d3")
PORTABLE_MODEL = ("onnx/model.onnx", "b908335cb2af64c7f0aabf8dd5694b2c4e5594ee38f106e6f3201c6f13ae0c32")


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
    print(f"Downloading compression model file: {relative}", flush=True)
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
        environment["FLOWBLOX_COMPRESSION_LINK"] = str(link)
        environment["FLOWBLOX_COMPRESSION_TARGET"] = str(target)
        subprocess.check_call(
            'mklink /J "%FLOWBLOX_COMPRESSION_LINK%" "%FLOWBLOX_COMPRESSION_TARGET%"',
            shell=True,
            env=environment,
        )
    else:
        link.symlink_to(target, target_is_directory=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--provider", type=normalize_provider, choices=("cpu", "cuda", "directml", "openvino"), default="cpu")
    parser.add_argument("--model-root-directory", type=Path, default=Path.home() / ".flowblox" / "onnx" / "compression")
    parser.add_argument("--model-directory-link", type=Path)
    arguments = parser.parse_args()
    target = (arguments.model_root_directory / MODEL_NAME).expanduser().resolve()
    for relative, expected_hash in COMMON_FILES.items():
        ensure_file(target, relative, expected_hash)
    # GPU providers receive portable FP32 weights, never the CPU-only INT8 graph.
    relative, expected_hash = CPU_MODEL if arguments.provider == "cpu" else PORTABLE_MODEL
    ensure_file(target, relative, expected_hash)
    ensure_model_link(arguments.model_directory_link, target)
    print(f"LLMLingua-2-small ready ({arguments.provider}): {target / relative}", flush=True)


if __name__ == "__main__":
    main()
