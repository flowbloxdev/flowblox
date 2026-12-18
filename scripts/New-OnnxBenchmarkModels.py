"""Rebuild the bundled synthetic benchmark fixtures. Requires numpy, onnx and tokenizers."""

import json
from pathlib import Path

import numpy as np
import onnx
from onnx import TensorProto, helper, numpy_helper
from tokenizers import Tokenizer, decoders, models, pre_tokenizers


ROOT = Path(__file__).resolve().parents[1] / "FlowBlox.Build" / "data" / "onnx_benchmark"
WIDTH = 256
HEADS = 4
RANDOM = np.random.default_rng(42)


def weights(name, shape):
    values = RANDOM.normal(0, 0.02, shape).astype(np.float32)
    return numpy_helper.from_array(values, name)


def save_graph(path, nodes, inputs, outputs, initializers):
    path.parent.mkdir(parents=True, exist_ok=True)
    graph = helper.make_graph(nodes, path.parent.name, inputs, outputs, initializers)
    model = helper.make_model(graph, opset_imports=[helper.make_opsetid("", 17)], ir_version=8)
    onnx.checker.check_model(model)
    onnx.save(model, path)


def write_json(path, data):
    path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")


def create_classifier():
    folder = ROOT / "classification"
    nodes = [
        helper.make_node("Gather", ["embedding", "input_ids"], ["tokens"]),
        helper.make_node("MatMul", ["tokens", "projection"], ["projected"]),
        helper.make_node("Relu", ["projected"], ["activated"]),
        helper.make_node("ReduceMean", ["activated"], ["pooled"], axes=[1], keepdims=0),
        helper.make_node("MatMul", ["pooled", "classifier"], ["logits"]),
    ]
    inputs = [helper.make_tensor_value_info(name, TensorProto.INT64, [1, "sequence"])
              for name in ("input_ids", "attention_mask")]
    outputs = [helper.make_tensor_value_info("logits", TensorProto.FLOAT, [1, 2])]
    vocabulary = ["[PAD]", "[UNK]", "[CLS]", "[SEP]", "[MASK]", "local", "benchmark", "text", "model"]
    initializers = [
        weights("embedding", (len(vocabulary), WIDTH)),
        weights("projection", (WIDTH, WIDTH)),
        weights("classifier", (WIDTH, 2)),
    ]
    save_graph(folder / "onnx" / "model.onnx", nodes, inputs, outputs, initializers)
    (folder / "vocab.txt").write_text("\n".join(vocabulary) + "\n", encoding="utf-8")
    write_json(folder / "config.json", {"model_type": "bert", "max_position_embeddings": 512,
                                       "id2label": {"0": "entailment", "1": "neutral"}})


def create_decoder():
    folder = ROOT / "genai"
    tokens = ["<pad>", "<s>", "</s>", "<unk>"] + sorted(pre_tokenizers.ByteLevel.alphabet())
    vocabulary = {token: index for index, token in enumerate(tokens)}
    head_size = WIDTH // HEADS
    cache_shape = ["batch", HEADS, "cache_capacity", head_size]
    inputs = [
        helper.make_tensor_value_info("input_ids", TensorProto.INT64, ["batch", "sequence"]),
        helper.make_tensor_value_info("position_ids", TensorProto.INT64, ["batch", "sequence"]),
        helper.make_tensor_value_info("attention_mask", TensorProto.INT64, ["batch", "total_sequence"]),
        *[helper.make_tensor_value_info(f"past_key_values.0.{kind}", TensorProto.FLOAT, cache_shape)
          for kind in ("key", "value")],
    ]
    outputs = [
        helper.make_tensor_value_info("logits", TensorProto.FLOAT, ["batch", "sequence", len(vocabulary)]),
        *[helper.make_tensor_value_info(f"present.0.{kind}", TensorProto.FLOAT, cache_shape)
          for kind in ("key", "value")],
    ]
    nodes = [
        helper.make_node("Gather", ["embedding", "input_ids"], ["tokens"]),
        helper.make_node("MatMul", ["tokens", "up"], ["wide"]),
        helper.make_node("Relu", ["wide"], ["activated"]),
        helper.make_node("MatMul", ["activated", "down"], ["hidden"]),
        helper.make_node("MatMul", ["hidden", "head"], ["scores"]),
        helper.make_node("Add", ["scores", "bias"], ["biased_logits"]),
        helper.make_node("Reshape", ["hidden", "head_shape"], ["split_heads"]),
        helper.make_node("Transpose", ["split_heads"], ["cache_tokens"], perm=[0, 2, 1, 3]),
        helper.make_node("Reshape", ["position_ids", "position_shape"], ["cache_positions"]),
        helper.make_node("Shape", ["cache_tokens"], ["cache_token_shape"]),
        helper.make_node("Expand", ["cache_positions", "cache_token_shape"], ["cache_indices"]),
        *[helper.make_node("ScatterElements", [f"past_key_values.0.{kind}", "cache_indices", "cache_tokens"],
                           [f"present.0.{kind}"], axis=2) for kind in ("key", "value")],
        helper.make_node("ReduceMean", ["present.0.key"], ["cache_mean"], keepdims=0),
        helper.make_node("Mul", ["cache_mean", "cache_scale"], ["cache_adjustment"]),
        helper.make_node("Add", ["biased_logits", "cache_adjustment"], ["logits"]),
    ]
    bias = np.zeros(len(vocabulary), dtype=np.float32)
    bias[vocabulary["a"]] = 8.0
    initializers = [
        weights("embedding", (len(vocabulary), WIDTH)),
        weights("up", (WIDTH, WIDTH)),
        weights("down", (WIDTH, WIDTH)),
        weights("head", (WIDTH, len(vocabulary))),
        numpy_helper.from_array(bias, "bias"),
        helper.make_tensor("head_shape", TensorProto.INT64, [4], [0, 0, HEADS, head_size]),
        helper.make_tensor("position_shape", TensorProto.INT64, [4], [0, 1, -1, 1]),
        helper.make_tensor("cache_scale", TensorProto.FLOAT, [], [0.01]),
    ]
    save_graph(folder / "decoder.onnx", nodes, inputs, outputs, initializers)
    tokenizer = Tokenizer(models.BPE(vocabulary, [], unk_token="<unk>"))
    tokenizer.pre_tokenizer = pre_tokenizers.ByteLevel(add_prefix_space=False)
    tokenizer.decoder = decoders.ByteLevel()
    tokenizer.add_special_tokens(["<pad>", "<s>", "</s>", "<unk>"])
    tokenizer.save(str(folder / "tokenizer.json"))
    write_json(folder / "tokenizer_config.json", {"tokenizer_class": "GPT2Tokenizer",
                                                 "bos_token": "<s>", "eos_token": "</s>", "pad_token": "<pad>"})
    write_json(folder / "genai_config.json", {
        "model": {
            "type": "llama", "vocab_size": len(vocabulary), "context_length": 512,
            "bos_token_id": 1, "eos_token_id": 2, "pad_token_id": 0,
            "decoder": {
                "filename": "decoder.onnx", "head_size": head_size, "hidden_size": WIDTH,
                "num_attention_heads": HEADS, "num_key_value_heads": HEADS, "num_hidden_layers": 1,
                "session_options": {"provider_options": []},
                "inputs": {
                    "input_ids": "input_ids", "position_ids": "position_ids", "attention_mask": "attention_mask",
                    "past_key_names": "past_key_values.%d.key", "past_value_names": "past_key_values.%d.value",
                },
                "outputs": {"logits": "logits", "present_key_names": "present.%d.key",
                            "present_value_names": "present.%d.value"},
            },
        },
        "search": {"max_length": 512, "do_sample": False, "past_present_share_buffer": True},
    })


if __name__ == "__main__":
    create_classifier()
    create_decoder()
