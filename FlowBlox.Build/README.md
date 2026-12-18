# Shared FlowBlox build inputs

This directory contains source-controlled application data and shared build scripts.
Generated binaries belong in each project's output directory.

- `data/`: bundled examples, Skills (`data/skill_project`), prompts, fonts, HTML and Python scripts.
- `data/utility_project`: internal projects run by FlowBlox, including the ONNX benchmark.
  Its synthetic models are in `data/onnx_benchmark`. To regenerate the models, run
  `python scripts/New-OnnxBenchmarkModels.py` from the repository root.
- `FlowBlox.Build.targets`: imported by WinForms, Avalonia and CLI. Copies `data/` to
  each application's build and publish directories using `PreserveNewest`.
- `postbuild.bat` and `postbuild_onnx.ps1`: copy ONNX runtimes to the corresponding
  output directory. Runtime source caches remain in `FlowBloxResources/data` and
  are prepared using `FlowBloxResources/Sync-OnnxRuntimes.ps1`.

Import `..\FlowBlox.Build\FlowBlox.Build.targets` from another application project to
use the same inputs. Scripts are build tools and are not copied into the application;
Python scripts inside `data/` are application data and are copied.

The former `SkipFlowBloxAppDir=true` build option continues to skip ONNX copying.
Portable packages omit the ONNX benchmark projects and models.
