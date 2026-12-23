"""Provision multilingual Qwen3-8B INT4 for ONNX Runtime GenAI."""

from __future__ import annotations

import argparse
import json
import os
from pathlib import Path
import stat
import subprocess
import sys

REPOSITORY = "onnx-community/Qwen3-8B-ONNX"
REVISION = "eab7c5b1ac4637f6745e5e1d21ffa0bec4228186"
PACKAGES = {
    "cpu": ("onnxruntime/cpu_and_mobile/cpu-int4-kld-block-128", 6076825600),
    "cuda": ("onnxruntime/cuda/cuda-int4-kld-block-128", 5937758208),
}
# FlowBlox selects the execution provider at runtime. Share the CPU and GPU exports
# in the same way as the Phi-4 Mini downloader.
PROVIDER_PACKAGES = {
    "cpu": "cpu",
    "cuda": "cuda",
    "directml": "cuda",
    "openvino": "cpu",
}
REQUIRED_FILES = ("genai_config.json", "model.onnx", "model.onnx.data", "tokenizer.json", "tokenizer_config.json")
DOWNLOAD_FILES = (*REQUIRED_FILES, "chat_template.jinja", "config.json", "model_config.json")
DEFAULT_MODEL_ROOT = Path.home() / ".flowblox" / "onnx" / "genai"
MODEL_NAME = "Qwen3-8B-ONNX"


def normalize_provider(value: str) -> str:
    value = value.strip().lower()
    return "cpu" if value == "default" else value


def is_complete_model(target: Path, weights_size: int) -> bool:
    if not all((target / name).is_file() and (target / name).stat().st_size > 0 for name in REQUIRED_FILES):
        return False
    return (target / "model.onnx.data").stat().st_size == weights_size


def ensure_model_link(link: Path | None, target: Path) -> None:
    if link is None:
        return
    link = link.expanduser().absolute()
    if os.path.lexists(link):
        if link.exists() and os.path.samefile(link, target):
            return
        if link.is_symlink():
            link.unlink()
        elif sys.platform == "win32" and link.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            os.rmdir(link)  # Remove only the junction, never the model directory.
        else:
            raise RuntimeError(f"Model link path already exists and is not a link: {link}")
    link.parent.mkdir(parents=True, exist_ok=True)
    if sys.platform == "win32":
        environment = os.environ.copy()
        environment["FLOWBLOX_MODEL_LINK"] = str(link)
        environment["FLOWBLOX_MODEL_TARGET"] = str(target)
        subprocess.check_call(
            'mklink /J "%FLOWBLOX_MODEL_LINK%" "%FLOWBLOX_MODEL_TARGET%"',
            shell=True,
            env=environment,
        )
    else:
        link.symlink_to(target, target_is_directory=True)


def download_model(target: Path, package_folder: str, weights_size: int) -> None:
    # Use HTTPS rather than requiring the optional Xet transport or a PyYAML C extension.
    os.environ.setdefault("HF_HUB_DISABLE_XET", "1")
    os.environ.setdefault("HF_HUB_DOWNLOAD_TIMEOUT", "60")
    try:
        from huggingface_hub import snapshot_download
    except ImportError:
        environment = os.environ.copy()
        environment.setdefault("PYYAML_FORCE_LIBYAML", "0")
        subprocess.check_call(
            [sys.executable, "-m", "pip", "install", "--prefer-binary", "huggingface_hub"],
            env=environment,
        )
        from huggingface_hub import snapshot_download
    # Keep the download resumable. Expose a flat model directory after the package is complete.
    staging = target / ".download"
    print(f"Downloading {MODEL_NAME} from {REPOSITORY} (about 6 GB)...", flush=True)
    snapshot_download(
        repo_id=REPOSITORY,
        revision=REVISION,
        allow_patterns=[f"{package_folder}/{name}" for name in DOWNLOAD_FILES],
        local_dir=staging,
        max_workers=2,
    )
    package = staging / package_folder
    if not is_complete_model(package, weights_size):
        raise RuntimeError(f"Incomplete ONNX Runtime GenAI model: {package}")
    for name in DOWNLOAD_FILES:
        (package / name).replace(target / name)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--provider", type=normalize_provider, choices=PROVIDER_PACKAGES, default="cpu")
    parser.add_argument("--model-root-directory", type=Path, default=DEFAULT_MODEL_ROOT)
    parser.add_argument("--model-directory-link", type=Path)
    parser.add_argument("--output-directory", "--target", dest="output_directory", type=Path)
    args = parser.parse_args()
    if args.provider == "directml" and sys.platform != "win32":
        raise RuntimeError("DirectML requires Windows and a compatible GPU driver.")

    package_provider = PROVIDER_PACKAGES[args.provider]
    package_folder, weights_size = PACKAGES[package_provider]
    target = args.output_directory or args.model_root_directory / f"{MODEL_NAME}-{package_provider}"
    target = target.expanduser().resolve()
    if not is_complete_model(target, weights_size):
        download_model(target, package_folder, weights_size)
    configuration = json.loads((target / "genai_config.json").read_text(encoding="utf-8-sig"))
    model = configuration.get("model", {})
    if model.get("type") != "qwen3" or model.get("decoder", {}).get("num_hidden_layers") != 36:
        raise RuntimeError(f"Expected a Qwen3-8B ONNX Runtime GenAI package: {target}")
    ensure_model_link(args.model_directory_link, target)
    print(f"{MODEL_NAME} is ready ({args.provider}): {target}", flush=True)


if __name__ == "__main__":
    main()
