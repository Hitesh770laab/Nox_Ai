# Nox Dock 1.2.0 — third-party components

The Windows ZIP includes the following upstream components. The source repository carries their notices and an integrity manifest. The project owner has left licensing of the original Nox code and artwork undecided.

## Qwen2.5 1.5B Instruct

The offline model is the Q4_K_M GGUF from [Qwen on Hugging Face](https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF/tree/91cad51170dc346986eccefdc2dd33a9da36ead9). Copyright 2024 Alibaba Cloud. The original, unmodified model is distributed under the [Apache License 2.0](Licenses/qwen-LICENSE.txt).

- File `qwen2.5-1.5b-instruct-q4_k_m.gguf`
- SHA-256 `6a1a2eb6d15622bf3c96857206351ba97e1af16c30d7a74ee38970e434e9407e`

## llama.cpp and LLVM OpenMP

The offline worker and native libraries come from the [official Windows x64 CPU release of llama.cpp b13702](https://github.com/ggml-org/llama.cpp/releases/tag/b13702). Nox includes a subset of the archive's unmodified binaries.

- Archive `llama-b13702-bin-win-cpu-x64.zip`
- SHA-256 `538614a5b60bf6d79094af45a715b248b44ea0cea9253f71d700e2d94bf820d3`
- [llama.cpp MIT license](Licenses/llama-LICENSE.txt)
- [LLVM OpenMP license and exceptions](Licenses/LICENSE-LLVM-OpenMP)
- [Additional upstream notices and source paths](Licenses/llama.cpp/SOURCES.txt)

## External tools

Windows, .NET Framework and the Microsoft Visual C++ runtime are system prerequisites. Codex and Claude integrations use separate installations. Their services and any PC games you launch have their own terms.
