"""Exercise provider-specific embedding provisioning without downloading real weights."""

import hashlib
import importlib.util
import io
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch


SCRIPT = Path(__file__).resolve().parents[2] / "FlowBlox.Build/data/python/download_paraphrase_multilingual_minilm_l12_v2_onnx.py"
sys.dont_write_bytecode = True


class EmbeddingDownloadTests(unittest.TestCase):
    def setUp(self):
        specification = importlib.util.spec_from_file_location("embedding_bootstrap", SCRIPT)
        self.module = importlib.util.module_from_spec(specification)
        specification.loader.exec_module(self.module)
        self.content = {name: ("fixture:" + name).encode() for name in self.module.CHECKSUMS}
        self.checksums = {name: hashlib.sha256(content).hexdigest() for name, content in self.content.items()}
        self.downloads = []

    def download(self, url, timeout):
        filename = url.split(self.module.REVISION + "/", 1)[1]
        self.downloads.append(filename)
        return io.BytesIO(self.content[filename])

    def run_script(self, directory, provider):
        arguments = ["bootstrap", "--provider", provider, "--output-directory", str(directory)]
        with patch.object(sys, "argv", arguments), patch.object(sys, "platform", "win32"):
            self.module.main()

    def test_provider_switches_provision_both_exports_once_and_reuse_tokenizers(self):
        with tempfile.TemporaryDirectory() as temporary, patch.object(self.module, "CHECKSUMS", self.checksums):
            with patch.object(self.module, "urlopen", side_effect=self.download):
                root = Path(temporary)
                self.run_script(root, "Default")
                self.assertEqual(self.downloads, [*self.module.TOKENIZER_FILES, self.module.CPU_MODEL])
                self.run_script(root, "DirectML")
                self.assertEqual(self.downloads[-1], self.module.GPU_MODEL)
                self.run_script(root, "CUDA")
                self.run_script(root, "Default")
                self.assertEqual(len(self.downloads), len(self.module.TOKENIZER_FILES) + 2)
                self.assertEqual((root / self.module.CPU_MODEL).read_bytes(), self.content[self.module.CPU_MODEL])
                self.assertEqual((root / self.module.GPU_MODEL).read_bytes(), self.content[self.module.GPU_MODEL])

    def test_wrong_variant_at_expected_path_is_replaced_without_touching_the_other_export(self):
        with tempfile.TemporaryDirectory() as temporary, patch.object(self.module, "CHECKSUMS", self.checksums):
            with patch.object(self.module, "urlopen", side_effect=self.download):
                root = Path(temporary)
                self.run_script(root, "Default")
                (root / self.module.GPU_MODEL).write_bytes(self.content[self.module.CPU_MODEL])
                self.downloads.clear()
                self.run_script(root, "CUDA")
                self.assertEqual(self.downloads, [self.module.GPU_MODEL])
                self.assertEqual((root / self.module.GPU_MODEL).read_bytes(), self.content[self.module.GPU_MODEL])
                self.assertEqual((root / self.module.CPU_MODEL).read_bytes(), self.content[self.module.CPU_MODEL])

    def test_failed_or_corrupt_download_preserves_existing_file_and_cleans_staging(self):
        for failure in [OSError("connection interrupted"), None]:
            with self.subTest(failure=failure), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                destination = root / self.module.GPU_MODEL
                destination.parent.mkdir()
                destination.write_bytes(b"keep existing file")
                response = patch.object(self.module, "urlopen", side_effect=failure) if failure else patch.object(
                    self.module, "urlopen", return_value=io.BytesIO(b"invalid download"))
                with patch.object(self.module, "CHECKSUMS", self.checksums), response:
                    with self.assertRaises((OSError, RuntimeError)):
                        self.module.ensure_file(root, self.module.GPU_MODEL)
                self.assertEqual(destination.read_bytes(), b"keep existing file")
                self.assertEqual(list(destination.parent.glob("*.download")), [])

    def test_provider_is_required_so_old_cpu_only_commands_cannot_silently_run(self):
        with patch.object(sys, "argv", ["bootstrap"]):
            with self.assertRaises(SystemExit) as result:
                self.module.main()
        self.assertEqual(result.exception.code, 2)


if __name__ == "__main__":
    unittest.main()
