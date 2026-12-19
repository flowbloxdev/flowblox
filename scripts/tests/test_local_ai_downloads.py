"""Exercise distributed model bootstraps without network access or model weights."""

import argparse
import importlib.util
import json
from pathlib import Path
import sys
import tempfile
import types
import unittest
from unittest.mock import patch


sys.dont_write_bytecode = True

DATA = Path(__file__).resolve().parents[2] / "FlowBlox.Build" / "data" / "python"
SCRIPTS = ("download_phi4_14b_onnx.py", "download_qwen3_14b_instruct_onnx.py")
GENAI_SCRIPTS = (*SCRIPTS, "download_phi4_mini_instruct_onnx.py", "download_qwen3_4b_instruct_2507_onnx.py")


class LocalAIDownloadTests(unittest.TestCase):
    def setUp(self):
        self.downloads = []
        self.module = None
        self.original_parse_args = argparse.ArgumentParser.parse_args

    def load_script(self, filename):
        specification = importlib.util.spec_from_file_location("model_bootstrap", DATA / filename)
        module = importlib.util.module_from_spec(specification)
        specification.loader.exec_module(module)
        self.module = module
        return module

    def snapshot_download(self, **arguments):
        self.downloads.append(arguments)
        target = Path(arguments["local_dir"])
        if hasattr(self.module, "REMOTE_FOLDER"):
            target /= arguments["allow_patterns"].removesuffix("/*")
        target.mkdir(parents=True, exist_ok=True)
        for filename in self.module.REQUIRED_FILES:
            (target / filename).write_text("mock weights", encoding="utf-8")
        (target / "genai_config.json").write_text(json.dumps({"model": {"type": "qwen3"}}), encoding="utf-8")

    def run_script(self, module, root, provider, link=None):
        arguments = ["bootstrap", "--provider", provider, "--model-root-directory", str(root)]
        if link is not None:
            arguments += ["--model-directory-link", str(link)]
        hub = types.SimpleNamespace(snapshot_download=self.snapshot_download)
        with patch.object(sys, "argv", arguments), patch.dict(sys.modules, {"huggingface_hub": hub}):
            module.main()

    def test_provider_changes_download_cpu_and_gpu_once_and_reuse_packages(self):
        for filename in SCRIPTS:
            with self.subTest(script=filename), tempfile.TemporaryDirectory() as temporary:
                module = self.load_script(filename)
                self.downloads = []
                root = Path(temporary)
                self.run_script(module, root, "Default")
                cpu = self.downloads[-1]
                self.run_script(module, root, "CUDA")
                gpu = self.downloads[-1]
                self.assertNotEqual(cpu["local_dir"], gpu["local_dir"])
                self.run_script(module, root, "DirectML")
                self.run_script(module, root, "Default")
                self.assertEqual(len(self.downloads), 2)
                self.assertEqual(len(cpu["revision"]), 40)
                self.assertEqual(len(gpu["revision"]), 40)

    def test_incomplete_package_is_downloaded_again(self):
        for filename in SCRIPTS:
            with self.subTest(script=filename), tempfile.TemporaryDirectory() as temporary:
                module = self.load_script(filename)
                self.downloads = []
                root = Path(temporary)
                self.run_script(module, root, "Default")
                model = next(directory for directory in root.iterdir() if directory.is_dir())
                (model / "model.onnx.data").write_bytes(b"")
                self.run_script(module, root, "Default")
                self.assertEqual(len(self.downloads), 2)

    def test_openvino_repoints_the_project_link_and_reuses_the_cpu_export(self):
        for filename in GENAI_SCRIPTS:
            with self.subTest(script=filename), tempfile.TemporaryDirectory() as temporary:
                module = self.load_script(filename)
                self.downloads = []
                root = Path(temporary)
                link = root / "project" / "model"
                self.run_script(module, root, "Default", link)
                cpu = link.resolve(strict=True)
                self.run_script(module, root, "CUDA", link)
                gpu = link.resolve(strict=True)
                self.assertNotEqual(cpu, gpu)
                self.run_script(module, root, "OpenVINO", link)
                self.assertEqual(link.resolve(strict=True), cpu)
                self.assertTrue(module.is_complete_model(gpu))
                self.assertEqual(len(self.downloads), 2)

    def test_existing_ordinary_link_destination_is_protected(self):
        for filename in SCRIPTS:
            with self.subTest(script=filename), tempfile.TemporaryDirectory() as temporary:
                module = self.load_script(filename)
                root = Path(temporary)
                target = root / "model"
                target.mkdir()
                existing = root / "existing"
                existing.mkdir()
                sentinel = existing / "user-file.txt"
                sentinel.write_text("keep", encoding="utf-8")
                with self.assertRaises(RuntimeError):
                    module.ensure_model_link(existing, target)
                self.assertEqual(sentinel.read_text(encoding="utf-8"), "keep")

    def parse_then_stop(self, parser, *arguments, **keywords):
        parsed = self.original_parse_args(parser, *arguments, **keywords)
        raise StopIteration(parsed)

    def test_all_setup_scripts_accept_the_same_provider_parameters(self):
        scripts = (
            *GENAI_SCRIPTS,
            "export_mdeberta_v3_base_squad2_onnx.py",
            "download_paraphrase_multilingual_minilm_l12_v2_onnx.py",
            "download_bge_reranker_v2_m3_onnx.py",
            "download_mmarco_minilmv2_onnx.py",
            "download_multilingual_minilmv2_l6_nli_onnx.py",
        )
        for filename in scripts:
            module = self.load_script(filename)
            for provider, expected in (("Default", "cpu"), ("CUDA", "cuda"), ("DirectML", "directml"), ("OpenVINO", "openvino")):
                with self.subTest(script=filename, provider=provider):
                    with patch.object(sys, "argv", ["bootstrap", "--provider", provider]):
                        with patch.object(argparse.ArgumentParser, "parse_args", autospec=True, side_effect=self.parse_then_stop):
                            with self.assertRaises(StopIteration) as stopped:
                                module.main()
                    self.assertEqual(stopped.exception.args[0].provider, expected)

    def test_directml_is_rejected_outside_windows(self):
        for filename in SCRIPTS:
            with self.subTest(script=filename):
                module = self.load_script(filename)
                with patch.object(sys, "platform", "linux"), patch.object(sys, "argv", ["bootstrap", "--provider", "DirectML"]):
                    with self.assertRaisesRegex(RuntimeError, "Windows"):
                        module.main()


if __name__ == "__main__":
    unittest.main()
