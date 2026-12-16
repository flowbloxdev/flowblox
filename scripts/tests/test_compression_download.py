"""Verify provider selection and atomic compression-model provisioning offline."""

import hashlib
import importlib.util
import io
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch


SCRIPT = Path(__file__).resolve().parents[2] / "FlowBlox.Build/data/python/download_knowledge_compression_model.py"
sys.dont_write_bytecode = True


class CompressionDownloadTests(unittest.TestCase):
    script_path = SCRIPT

    def setUp(self):
        specification = importlib.util.spec_from_file_location("compression_bootstrap", self.script_path)
        self.module = importlib.util.module_from_spec(specification)
        specification.loader.exec_module(self.module)
        self.support_files = getattr(self.module, "PORTABLE_SUPPORT_FILES", {})
        names = [*self.module.COMMON_FILES, self.module.CPU_MODEL[0], self.module.PORTABLE_MODEL[0], *self.support_files]
        self.content = {name: ("fixture:" + name).encode() for name in names}
        self.hashes = {name: hashlib.sha256(value).hexdigest() for name, value in self.content.items()}
        self.downloads = []

    def download(self, url, timeout):
        relative = next(name for name in self.content if url.split("?", 1)[0].endswith("/" + name))
        self.downloads.append(relative)
        return io.BytesIO(self.content[relative])

    def run_script(self, root, provider, link=None):
        common = {name: self.hashes[name] for name in self.module.COMMON_FILES}
        cpu = (self.module.CPU_MODEL[0], self.hashes[self.module.CPU_MODEL[0]])
        portable = (self.module.PORTABLE_MODEL[0], self.hashes[self.module.PORTABLE_MODEL[0]])
        arguments = ["bootstrap", "--provider", provider, "--model-root-directory", str(root)]
        if link is not None:
            arguments += ["--model-directory-link", str(link)]
        with patch.object(self.module, "COMMON_FILES", common), patch.object(self.module, "CPU_MODEL", cpu):
            with patch.object(self.module, "PORTABLE_MODEL", portable), patch.object(
                    self.module, "PORTABLE_SUPPORT_FILES", {name: self.hashes[name] for name in self.support_files}, create=True):
                with patch.object(self.module.urllib.request, "urlopen", side_effect=self.download):
                    with patch.object(sys, "argv", arguments):
                        self.module.main()

    def test_provider_switch_reuses_shared_files_and_preserves_both_valid_exports(self):
        with tempfile.TemporaryDirectory() as temporary:
            for provider in ["Default", "DirectML", "CUDA", "OpenVINO", "Default"]:
                self.run_script(temporary, provider)
            self.assertEqual(self.downloads, [*self.module.COMMON_FILES, self.module.CPU_MODEL[0], self.module.PORTABLE_MODEL[0], *self.support_files])
            target = Path(temporary) / self.module.MODEL_NAME
            for name in [self.module.CPU_MODEL[0], self.module.PORTABLE_MODEL[0], *self.support_files]:
                self.assertEqual((target / name).read_bytes(), self.content[name])

    def test_two_projects_share_model_files_across_provider_switches_without_duplicate_downloads(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            cache = root / "shared model cache"
            first = root / "project A" / "compression-model"
            second = root / "project B" / "compression-model"
            self.run_script(cache, "Default", first)
            self.run_script(cache, "Default", second)
            self.run_script(cache, "DirectML", second)
            self.run_script(cache, "CUDA", first)
            self.run_script(cache, "Default", second)

            target = cache / self.module.MODEL_NAME
            self.assertTrue(first.samefile(target))
            self.assertTrue(second.samefile(target))
            for name in [self.module.CPU_MODEL[0], self.module.PORTABLE_MODEL[0], *self.support_files]:
                self.assertTrue((first / name).samefile(target / name))
                self.assertTrue((second / name).samefile(target / name))
            self.assertEqual(self.downloads, [*self.module.COMMON_FILES, self.module.CPU_MODEL[0], self.module.PORTABLE_MODEL[0], *self.support_files])

    def test_repointing_model_link_keeps_previous_model_directory(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            old = root / "old model"
            new = root / "new model"
            old.mkdir()
            new.mkdir()
            marker = old / "keep.txt"
            marker.write_text("cached model", encoding="utf-8")
            link = root / "project" / "compression-model"

            self.module.ensure_model_link(link, old)
            self.module.ensure_model_link(link, new)
            self.module.ensure_model_link(link, new)

            self.assertTrue(link.samefile(new))
            self.assertEqual(marker.read_text(encoding="utf-8"), "cached model")

    def test_failed_download_preserves_existing_file_and_removes_temporary_files(self):
        for failure in [OSError("connection interrupted"), None]:
            with self.subTest(failure=failure), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                destination = root / "model.onnx"
                destination.write_bytes(b"existing model")
                response = patch.object(self.module.urllib.request, "urlopen", side_effect=failure) if failure else patch.object(
                    self.module.urllib.request, "urlopen", return_value=io.BytesIO(b"invalid download"))
                with response, self.assertRaises((OSError, RuntimeError)):
                    self.module.ensure_file(root, destination.name, hashlib.sha256(b"expected").hexdigest())
                self.assertEqual(destination.read_bytes(), b"existing model")
                self.assertEqual(list(root.glob("*.part")), [])

    def test_model_link_never_overwrites_an_ordinary_directory(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            target = root / "model"
            target.mkdir()
            link = root / "existing"
            link.mkdir()
            marker = link / "keep.txt"
            marker.write_text("user data", encoding="utf-8")
            with self.assertRaises(RuntimeError):
                self.module.ensure_model_link(link, target)
            self.assertEqual(marker.read_text(encoding="utf-8"), "user data")


class SelectionDownloadTests(CompressionDownloadTests):
    script_path = SCRIPT.with_name("download_context_selection_model.py")


class BgeSelectionDownloadTests(CompressionDownloadTests):
    script_path = SCRIPT.with_name("download_bge_reranker_model.py")


class TextClassificationDownloadTests(CompressionDownloadTests):
    script_path = SCRIPT.with_name("download_text_classification_model.py")


if __name__ == "__main__":
    unittest.main()
