#!/usr/bin/env python3
"""Merge Emperor's Wrath module localization JSON files into Terra Falls HJSON files.

Pure Python 3 standard library. Preserves original keys, comments, nesting,
dotted keys, empty strings, and multiline ''' blocks. Supports safe dry-run,
copy-based output (--output-dir), explicit --in-place integration, idempotency
verification, and strict key / placeholder / zh-en consistency checks.
"""
from __future__ import annotations

import argparse
from collections import Counter
from dataclasses import dataclass
import json
from pathlib import Path
import re
import sys
from typing import Any

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_MODULES_DIR = ROOT / "production" / "EmperorsWrath"
DEFAULT_ZH = ROOT / "Warhammer40kMod" / "Localization" / "zh-Hans_Mods.Warhammer40kMod.hjson"
DEFAULT_EN = ROOT / "Warhammer40kMod" / "Localization" / "en-US_Mods.Warhammer40kMod.hjson"

ROOT_PREFIX = "Mods.Warhammer40kMod."
KEY_PATTERN = re.compile(r"^[A-Za-z0-9_]+(?:\.[A-Za-z0-9_]+)*$")
NUMBER_PATTERN = re.compile(r"^-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?$")
HJSON_KEYWORDS = {"true", "false", "null"}
QUOTE_START_CHARS = set("{}[],:\"'#")
PLACEHOLDER_RE = re.compile(r"\{(\d+(?:,[^:}]+)?(?::[^}]+)?)\}")


class LocalizationError(Exception):
    """Raised when HJSON/JSON parsing, merging, or validation fails."""


@dataclass
class EntrySpan:
    full_key: str
    local_key: str
    start_line: int
    end_line: int
    indent: str
    value: str
    parent_block: str


@dataclass
class BlockSpan:
    path: str
    open_line: int
    close_line: int
    indent: str
    child_indent: str
    has_dotted_leaves: bool = False
    has_subblocks: bool = False
    has_entries: bool = False


@dataclass
class HjsonDocument:
    lines: list[str]
    newline: str
    has_bom: bool
    trailing_newline: bool
    entries: dict[str, EntrySpan]
    blocks: dict[str, BlockSpan]
    comment_lines: list[str]


def _normalize_newlines(text: str) -> str:
    return text.replace("\r\n", "\n").replace("\r", "\n")


def _detect_newline(raw: str) -> str:
    return "\r\n" if "\r\n" in raw else "\n"


def _strip_trailing_comment_after_brace(rest: str) -> str:
    s = rest.strip()
    if not s or s.startswith(("//", "#", "/*")):
        return ""
    return s


def _decode_quoted_string(raw: str, quote: str, line_no: int, label: str) -> str:
    """Decode a double- or single-quoted HJSON string on a single line."""
    if quote == '"':
        decoder = json.JSONDecoder()
        try:
            val, idx = decoder.raw_decode(raw)
        except json.JSONDecodeError as exc:
            raise LocalizationError(f"{label}:{line_no}: invalid quoted string: {exc}") from exc
        if not isinstance(val, str):
            raise LocalizationError(f"{label}:{line_no}: expected string value")
        tail = raw[idx:].strip()
        if tail and not tail.startswith(("//", "#", "/*", ",")):
            raise LocalizationError(f"{label}:{line_no}: unexpected trailing content after string: {tail!r}")
        return val

    # Single-quoted string in HJSON
    out: list[str] = []
    i = 1
    n = len(raw)
    escapes = {'"': '"', "'": "'", "\\": "\\", "/": "/", "b": "\b", "f": "\f", "n": "\n", "r": "\r", "t": "\t"}
    while i < n:
        ch = raw[i]
        if ch == "\\":
            i += 1
            if i >= n:
                raise LocalizationError(f"{label}:{line_no}: unterminated escape in single-quoted string")
            esc = raw[i]
            if esc == "u":
                hex_part = raw[i + 1 : i + 5]
                if len(hex_part) != 4 or not re.fullmatch(r"[0-9a-fA-F]{4}", hex_part):
                    raise LocalizationError(f"{label}:{line_no}: invalid unicode escape \\u{hex_part}")
                out.append(chr(int(hex_part, 16)))
                i += 5
                continue
            out.append(escapes.get(esc, esc))
            i += 1
            continue
        if ch == "'":
            tail = raw[i + 1 :].strip()
            if tail and not tail.startswith(("//", "#", "/*", ",")):
                raise LocalizationError(f"{label}:{line_no}: unexpected trailing content: {tail!r}")
            return "".join(out)
        out.append(ch)
        i += 1
    raise LocalizationError(f"{label}:{line_no}: unterminated single-quoted string")


def _parse_key_and_rest(stripped: str, line_no: int, label: str) -> tuple[str, str]:
    """Parse `key: rest` from a stripped HJSON line."""
    if stripped.startswith('"'):
        decoder = json.JSONDecoder()
        try:
            key, idx = decoder.raw_decode(stripped)
        except json.JSONDecodeError as exc:
            raise LocalizationError(f"{label}:{line_no}: invalid quoted key: {exc}") from exc
        after = stripped[idx:].lstrip()
        if not after.startswith(":"):
            raise LocalizationError(f"{label}:{line_no}: expected ':' after quoted key {key!r}")
        return key, after[1:]

    key, sep, rest = stripped.partition(":")
    if not sep:
        raise LocalizationError(f"{label}:{line_no}: expected 'key: value' or block, got {stripped!r}")
    key = key.strip()
    if not KEY_PATTERN.fullmatch(key):
        raise LocalizationError(f"{label}:{line_no}: invalid HJSON key {key!r}")
    return key, rest


def parse_hjson(raw_text: str, label: str = "<hjson>") -> HjsonDocument:
    """Parse tModLoader-style HJSON while preserving exact line spans and comments."""
    has_bom = raw_text.startswith("\ufeff")
    if has_bom:
        raw_text = raw_text[1:]
    newline = _detect_newline(raw_text)
    normalized = _normalize_newlines(raw_text)
    trailing_newline = normalized.endswith("\n")
    lines = normalized.splitlines()

    entries: dict[str, EntrySpan] = {}
    root_block = BlockSpan(path="", open_line=-1, close_line=len(lines), indent="", child_indent="")
    blocks: dict[str, BlockSpan] = {"": root_block}
    stack: list[BlockSpan] = [root_block]
    comment_lines: list[str] = []

    in_block_comment = False
    i = 0
    total = len(lines)

    while i < total:
        line = lines[i]
        stripped = line.strip()
        line_no = i + 1

        if in_block_comment:
            comment_lines.append(line)
            if "*/" in stripped:
                _, _, after = stripped.partition("*/")
                in_block_comment = False
                if after.strip() and not after.strip().startswith(("//", "#")):
                    raise LocalizationError(
                        f"{label}:{line_no}: code after closing '*/' on same line is not supported"
                    )
            i += 1
            continue

        if not stripped:
            i += 1
            continue

        if stripped.startswith(("//", "#")):
            comment_lines.append(line)
            i += 1
            continue

        if stripped.startswith("/*"):
            comment_lines.append(line)
            if "*/" not in stripped[2:]:
                in_block_comment = True
            else:
                _, _, after = stripped[2:].partition("*/")
                if after.strip() and not after.strip().startswith(("//", "#")):
                    raise LocalizationError(
                        f"{label}:{line_no}: code after inline '/* ... */' is not supported"
                    )
            i += 1
            continue

        if stripped.startswith("}"):
            rest = _strip_trailing_comment_after_brace(stripped[1:].lstrip(","))
            if rest:
                raise LocalizationError(f"{label}:{line_no}: unexpected text after '}}': {rest!r}")
            if len(stack) <= 1:
                raise LocalizationError(f"{label}:{line_no}: unmatched closing '}}'")
            closed = stack.pop()
            closed.close_line = i
            i += 1
            continue

        indent = line[: len(line) - len(line.lstrip(" \t"))]
        parent = stack[-1]
        if parent.path != "" and not parent.child_indent:
            parent.child_indent = indent

        local_key, raw_rest = _parse_key_and_rest(stripped, line_no, label)
        val_raw = raw_rest.strip()
        full_key = f"{parent.path}.{local_key}" if parent.path else local_key

        # Empty inline object: Key: {}
        if val_raw.startswith("{") and val_raw[1:].lstrip().startswith("}"):
            after_close = val_raw[1:].lstrip()[1:]
            if _strip_trailing_comment_after_brace(after_close.lstrip(",")):
                raise LocalizationError(f"{label}:{line_no}: unexpected trailing content after '{{}}'")
            parent.has_subblocks = True
            parent.has_entries = True
            if full_key not in blocks:
                blocks[full_key] = BlockSpan(
                    path=full_key,
                    open_line=i,
                    close_line=i,
                    indent=indent,
                    child_indent=indent + "\t",
                )
            i += 1
            continue

        # Block opening: Key: {
        if val_raw.startswith("{"):
            tail = _strip_trailing_comment_after_brace(val_raw[1:])
            if tail:
                raise LocalizationError(f"{label}:{line_no}: unexpected text after '{{': {tail!r}")
            if full_key in entries:
                raise LocalizationError(f"{label}:{line_no}: key {full_key!r} conflicts with existing scalar entry")
            if full_key in blocks:
                raise LocalizationError(f"{label}:{line_no}: duplicate block {full_key!r}")
            parent.has_subblocks = True
            parent.has_entries = True
            blk = BlockSpan(
                path=full_key,
                open_line=i,
                close_line=total,
                indent=indent,
                child_indent="",
            )
            blocks[full_key] = blk
            stack.append(blk)
            i += 1
            continue

        # Block or multiline ''' on next line: Key:
        if val_raw == "":
            j = i + 1
            while j < total and not lines[j].strip():
                j += 1
            if j >= total:
                raise LocalizationError(f"{label}:{line_no}: unexpected EOF after {local_key!r}:")
            next_stripped = lines[j].strip()
            if next_stripped.startswith("{"):
                tail = _strip_trailing_comment_after_brace(next_stripped[1:])
                if tail:
                    raise LocalizationError(f"{label}:{j + 1}: unexpected text after '{{': {tail!r}")
                if full_key in entries or full_key in blocks:
                    raise LocalizationError(f"{label}:{line_no}: duplicate or conflicting block {full_key!r}")
                parent.has_subblocks = True
                parent.has_entries = True
                blk = BlockSpan(
                    path=full_key,
                    open_line=j,
                    close_line=total,
                    indent=indent,
                    child_indent="",
                )
                blocks[full_key] = blk
                stack.append(blk)
                i = j + 1
                continue
            if next_stripped == "'''":
                quote_line = lines[j]
                quote_indent = quote_line[: len(quote_line) - len(quote_line.lstrip(" \t"))]
                block_lines: list[str] = []
                k = j + 1
                while k < total:
                    if lines[k].strip() == "'''":
                        break
                    raw_content = lines[k]
                    if raw_content.startswith(quote_indent):
                        block_lines.append(raw_content[len(quote_indent) :])
                    elif not raw_content.strip():
                        block_lines.append("")
                    else:
                        block_lines.append(raw_content.lstrip(" \t"))
                    k += 1
                if k >= total:
                    raise LocalizationError(f"{label}:{j + 1}: unterminated multiline ''' block for {full_key!r}")
                value = "\n".join(block_lines)
                _record_entry(entries, parent, full_key, local_key, i, k, indent, value, label, line_no)
                i = k + 1
                continue
            raise LocalizationError(
                f"{label}:{j + 1}: expected \"'''\" or '{{' after empty key line {local_key!r}, got {next_stripped!r}"
            )

        # Inline multiline opening: Key: '''
        if val_raw == "'''":
            quote_indent = indent + "\t"
            block_lines = []
            k = i + 1
            while k < total:
                if lines[k].strip() == "'''":
                    break
                raw_content = lines[k]
                if raw_content.startswith(quote_indent):
                    block_lines.append(raw_content[len(quote_indent) :])
                elif not raw_content.strip():
                    block_lines.append("")
                else:
                    block_lines.append(raw_content.lstrip(" \t"))
                k += 1
            if k >= total:
                raise LocalizationError(f"{label}:{line_no}: unterminated multiline ''' block for {full_key!r}")
            value = "\n".join(block_lines)
            _record_entry(entries, parent, full_key, local_key, i, k, indent, value, label, line_no)
            i = k + 1
            continue

        # Single-line quoted or quoteless string
        if val_raw[0] in ('"', "'"):
            value = _decode_quoted_string(val_raw, val_raw[0], line_no, label)
        else:
            value = val_raw

        _record_entry(entries, parent, full_key, local_key, i, i, indent, value, label, line_no)
        i += 1

    if in_block_comment:
        raise LocalizationError(f"{label}: unterminated /* ... */ block comment")
    if len(stack) != 1:
        raise LocalizationError(f"{label}: unclosed block(s): {[b.path for b in stack[1:]]}")

    # Check leaf/prefix collisions
    _check_path_collisions(entries.keys(), label)

    return HjsonDocument(
        lines=lines,
        newline=newline,
        has_bom=has_bom,
        trailing_newline=trailing_newline,
        entries=entries,
        blocks=blocks,
        comment_lines=comment_lines,
    )


def _record_entry(
    entries: dict[str, EntrySpan],
    parent: BlockSpan,
    full_key: str,
    local_key: str,
    start_line: int,
    end_line: int,
    indent: str,
    value: str,
    label: str,
    line_no: int,
) -> None:
    if full_key in entries:
        raise LocalizationError(f"{label}:{line_no}: duplicate key {full_key!r}")
    parent.has_entries = True
    if "." in local_key:
        parent.has_dotted_leaves = True
    entries[full_key] = EntrySpan(
        full_key=full_key,
        local_key=local_key,
        start_line=start_line,
        end_line=end_line,
        indent=indent,
        value=value,
        parent_block=parent.path,
    )


def _check_path_collisions(keys: Any, label: str) -> None:
    key_set = set(keys)
    prefixes: set[str] = set()
    for key in key_set:
        parts = key.split(".")
        for i in range(1, len(parts)):
            prefixes.add(".".join(parts[:i]))
    overlap = sorted(key_set & prefixes)
    if overlap:
        raise LocalizationError(f"{label}: key path collision between scalar leaf and nested group: {overlap[:5]}")


def _needs_quotes(value: str) -> bool:
    if value == "":
        return True
    if value != value.strip():
        return True
    if value[0] in QUOTE_START_CHARS:
        return True
    if value.startswith(("//", "/*")):
        return True
    if value.lower() in HJSON_KEYWORDS or NUMBER_PATTERN.fullmatch(value):
        return True
    if any(ch in value for ch in ("\t", "\r", "\n")) or any(ord(ch) < 32 for ch in value):
        return True
    return False


def format_entry(indent: str, local_key: str, value: str, indent_step: str = "\t") -> list[str]:
    """Serialize a key/value entry into tModLoader-compatible HJSON lines."""
    norm = _normalize_newlines(value)
    if "\n" in norm:
        if "'''" in norm:
            # Fallback to JSON escaping if literal triple-single-quotes appear in text.
            return [f"{indent}{local_key}: {json.dumps(norm, ensure_ascii=False)}"]
        body_indent = indent + indent_step
        out = [f"{indent}{local_key}:", f"{body_indent}'''"]
        for line in norm.split("\n"):
            out.append(f"{body_indent}{line}" if line != "" else "")
        out.append(f"{body_indent}'''")
        return out

    if _needs_quotes(norm):
        return [f"{indent}{local_key}: {json.dumps(norm, ensure_ascii=False)}"]
    return [f"{indent}{local_key}: {norm}"]


def _extract_placeholders(text: str, key: str, lang: str) -> Counter[str]:
    """Extract C# string.Format placeholders, honoring {{ / }} escapes and checking balance."""
    cleaned = text.replace("{{", "").replace("}}", "")
    found: list[str] = []
    pos = 0
    for match in PLACEHOLDER_RE.finditer(cleaned):
        between = cleaned[pos : match.start()]
        if "{" in between or "}" in between:
            raise LocalizationError(f"Unbalanced brace in {lang} at {key!r}: {text!r}")
        found.append(match.group(1))
        pos = match.end()
    tail = cleaned[pos:]
    if "{" in tail or "}" in tail:
        raise LocalizationError(f"Unbalanced brace in {lang} at {key!r}: {text!r}")
    return Counter(found)


def validate_key_name(key: str, source: str) -> None:
    if key.startswith(ROOT_PREFIX) or key == ROOT_PREFIX.rstrip("."):
        raise LocalizationError(
            f"{source}: key {key!r} must be relative to Mods.Warhammer40kMod (omit root prefix)"
        )
    if not KEY_PATTERN.fullmatch(key):
        raise LocalizationError(f"{source}: invalid localization key {key!r}")


def _load_json_no_duplicates(path: Path) -> dict[str, Any]:
    def hook(pairs: list[tuple[str, Any]]) -> dict[str, Any]:
        obj: dict[str, Any] = {}
        for k, v in pairs:
            if k in obj:
                raise LocalizationError(f"{path}: duplicate JSON key {k!r}")
            obj[k] = v
        return obj

    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=hook)
    except json.JSONDecodeError as exc:
        raise LocalizationError(f"{path}: invalid JSON: {exc}") from exc
    if not isinstance(data, dict):
        raise LocalizationError(f"{path}: root JSON value must be an object")
    return data


def load_module_updates(module_paths: list[Path]) -> tuple[dict[str, str], dict[str, str], dict[str, str]]:
    """Load and validate all module *.json files into (zh_updates, en_updates, owners)."""
    zh_updates: dict[str, str] = {}
    en_updates: dict[str, str] = {}
    owners: dict[str, str] = {}

    for path in sorted(module_paths, key=lambda p: p.name):
        data = _load_json_no_duplicates(path)
        for key, entry in data.items():
            validate_key_name(key, str(path))
            if not isinstance(entry, dict):
                raise LocalizationError(f"{path}: entry {key!r} must be an object with 'zh' and 'en'")
            extra = set(entry.keys()) - {"zh", "en"}
            missing = {"zh", "en"} - set(entry.keys())
            if missing or extra:
                raise LocalizationError(
                    f"{path}: entry {key!r} must have exactly keys 'zh' and 'en' "
                    f"(missing={sorted(missing)}, extra={sorted(extra)})"
                )
            zh_val = entry["zh"]
            en_val = entry["en"]
            if not isinstance(zh_val, str) or not isinstance(en_val, str):
                raise LocalizationError(f"{path}: entry {key!r} 'zh' and 'en' values must be strings")

            zh_val = _normalize_newlines(zh_val)
            en_val = _normalize_newlines(en_val)
            _validate_pair(key, zh_val, en_val, str(path))

            if key in owners:
                if zh_updates[key] != zh_val or en_updates[key] != en_val:
                    raise LocalizationError(
                        f"Conflicting localization key {key!r} between {owners[key]} and {path.name}"
                    )
                continue

            zh_updates[key] = zh_val
            en_updates[key] = en_val
            owners[key] = path.name

    _check_path_collisions(zh_updates.keys(), "module JSON inputs")
    return zh_updates, en_updates, owners


def _validate_pair(key: str, zh_val: str, en_val: str, source: str) -> None:
    for lang, val in (("zh", zh_val), ("en", en_val)):
        if ROOT_PREFIX in val:
            raise LocalizationError(f"{source}: unresolved key prefix {ROOT_PREFIX!r} in {lang} at {key!r}")
        if key.endswith(".DisplayName") and not val.strip():
            raise LocalizationError(f"{source}: empty DisplayName in {lang} at {key!r}")
    zh_slots = _extract_placeholders(zh_val, key, "zh")
    en_slots = _extract_placeholders(en_val, key, "en")
    if zh_slots != en_slots:
        raise LocalizationError(
            f"{source}: placeholder mismatch at {key!r}: zh={dict(zh_slots)} vs en={dict(en_slots)}"
        )


def _find_deepest_block(blocks: dict[str, BlockSpan], key: str) -> tuple[str, list[str]]:
    parts = key.split(".")
    for cut in range(len(parts) - 1, 0, -1):
        prefix = ".".join(parts[:cut])
        if prefix in blocks:
            return prefix, parts[cut:]
    return "", parts


def _insert_tree(tree: dict[str, Any], parts: list[str], value: str) -> None:
    node = tree
    for seg in parts[:-1]:
        nxt = node.setdefault(seg, {})
        if not isinstance(nxt, dict):
            raise LocalizationError(f"Key path collision while building tree at segment {seg!r}")
        node = nxt
    leaf = parts[-1]
    if leaf in node:
        raise LocalizationError(f"Key path collision while building tree at leaf {leaf!r}")
    node[leaf] = value


def _render_tree(
    tree: dict[str, Any],
    indent: str,
    indent_step: str,
    prefer_dotted: bool,
    blank_before_blocks: bool,
    first_item_needs_blank: bool,
) -> list[str]:
    out: list[str] = []
    first = True
    for name in sorted(tree.keys()):
        val = tree[name]
        if isinstance(val, str):
            out.extend(format_entry(indent, name, val, indent_step))
            first = False
            continue

        # Collapse single-leaf 1-level child into dotted key when parent block uses dotted leaves.
        if prefer_dotted and len(val) == 1:
            only_sub, only_val = next(iter(val.items()))
            if isinstance(only_val, str):
                out.extend(format_entry(indent, f"{name}.{only_sub}", only_val, indent_step))
                first = False
                continue

        if (blank_before_blocks and not first) or (first and first_item_needs_blank):
            out.append("")
        out.append(f"{indent}{name}: {{")
        sub_has_blocks = any(isinstance(v, dict) for v in val.values())
        out.extend(
            _render_tree(
                val,
                indent + indent_step,
                indent_step,
                prefer_dotted=False,
                blank_before_blocks=sub_has_blocks,
                first_item_needs_blank=False,
            )
        )
        out.append(f"{indent}}}")
        first = False
    return out


def _detect_indent_step(doc: HjsonDocument, block: BlockSpan) -> str:
    if block.child_indent and block.child_indent.startswith(block.indent):
        step = block.child_indent[len(block.indent) :]
        if step:
            return step
    for blk in doc.blocks.values():
        if blk.child_indent and blk.child_indent.startswith(blk.indent):
            step = blk.child_indent[len(blk.indent) :]
            if step:
                return step
    return "\t"


def _apply_line_patches(lines: list[str], patches: list[tuple[int, int, list[str]]]) -> list[str]:
    """Apply non-overlapping line slices (start, end_exclusive, replacement_lines)."""
    result = list(lines)
    for start, end, repl in sorted(patches, key=lambda item: (item[0], item[1]), reverse=True):
        result[start:end] = repl
    return result


def _reconstruct_text(lines: list[str], doc: HjsonDocument) -> str:
    body = doc.newline.join(lines)
    if doc.trailing_newline and lines:
        body += doc.newline
    if doc.has_bom:
        body = "\ufeff" + body
    return body


def merge_hjson_text(raw_text: str, updates: dict[str, str], label: str = "<hjson>") -> tuple[str, dict[str, int]]:
    """Merge flat-key updates into raw HJSON text while preserving structure & comments."""
    doc = parse_hjson(raw_text, label)
    combined_keys = set(doc.entries.keys()) | set(updates.keys())
    _check_path_collisions(combined_keys, label)

    replaced = 0
    unchanged = 0
    added = 0

    # Phase 1: Surgical in-place replacement for existing keys.
    replace_patches: list[tuple[int, int, list[str]]] = []
    for key, new_val in updates.items():
        if key not in doc.entries:
            continue
        span = doc.entries[key]
        if span.value == new_val:
            unchanged += 1
            continue
        step = _detect_indent_step(doc, doc.blocks[span.parent_block])
        new_lines = format_entry(span.indent, span.local_key, new_val, step)
        replace_patches.append((span.start_line, span.end_line + 1, new_lines))
        replaced += 1

    lines = _apply_line_patches(doc.lines, replace_patches) if replace_patches else list(doc.lines)

    # Phase 2: Group and insert brand-new keys cleanly into their deepest existing block.
    new_keys = {k: v for k, v in updates.items() if k not in doc.entries}
    if new_keys:
        doc = parse_hjson(_reconstruct_text(lines, doc), label)
        lines = list(doc.lines)
        insert_patches: list[tuple[int, int, list[str]]] = []

        # Dotted sibling entries (e.g., UI.PlasmaHeat -> insert UI.NewKey right after last UI.*)
        dotted_groups: dict[tuple[str, str], list[tuple[str, str]]] = {}
        block_trees: dict[str, dict[str, Any]] = {}

        for key in sorted(new_keys.keys()):
            val = new_keys[key]
            block_path, rel_parts = _find_deepest_block(doc.blocks, key)

            # Check if a dotted leaf with the same leading segment exists directly in block_path
            if len(rel_parts) >= 2:
                lead = rel_parts[0]
                dotted_siblings = [
                    e
                    for e in doc.entries.values()
                    if e.parent_block == block_path and "." in e.local_key and e.local_key.split(".")[0] == lead
                ]
                if dotted_siblings:
                    dotted_groups.setdefault((block_path, lead), []).append((".".join(rel_parts), val))
                    added += 1
                    continue

            tree = block_trees.setdefault(block_path, {})
            _insert_tree(tree, rel_parts, val)
            added += 1

        # Apply dotted-sibling insertions right after the last sibling of the same prefix.
        for (block_path, lead), items in dotted_groups.items():
            siblings = [
                e
                for e in doc.entries.values()
                if e.parent_block == block_path and "." in e.local_key and e.local_key.split(".")[0] == lead
            ]
            anchor = max(siblings, key=lambda e: e.end_line)
            step = _detect_indent_step(doc, doc.blocks[block_path])
            ins_lines: list[str] = []
            for local_key, val in sorted(items, key=lambda pair: pair[0]):
                ins_lines.extend(format_entry(anchor.indent, local_key, val, step))
            insert_patches.append((anchor.end_line + 1, anchor.end_line + 1, ins_lines))

        # Apply block insertions just before each target block's closing brace (or EOF for root).
        for block_path, tree in block_trees.items():
            block = doc.blocks[block_path]
            step = _detect_indent_step(doc, block)
            child_indent = block.child_indent if block.child_indent else (
                "" if block_path == "" else block.indent + step
            )
            prefer_dotted = block.has_dotted_leaves and not block.has_subblocks

            # Handle empty inline block `Key: {}` by expanding it cleanly.
            if block_path != "" and block.open_line == block.close_line:
                raw_open = lines[block.open_line]
                prefix_part = raw_open.partition("{")[0].rstrip()
                rendered = _render_tree(
                    tree,
                    block.indent + step,
                    step,
                    prefer_dotted=False,
                    blank_before_blocks=any(isinstance(v, dict) for v in tree.values()),
                    first_item_needs_blank=False,
                )
                expanded = [f"{prefix_part} {{", *rendered, f"{block.indent}}}"]
                insert_patches.append((block.open_line, block.open_line + 1, expanded))
                continue

            insert_at = block.close_line
            while insert_at > block.open_line + 1 and not lines[insert_at - 1].strip():
                insert_at -= 1

            first_needs_blank = False
            if block.has_entries:
                first_val = tree[sorted(tree.keys())[0]]
                is_first_block = isinstance(first_val, dict) and not (
                    prefer_dotted and len(first_val) == 1 and isinstance(next(iter(first_val.values())), str)
                )
                if is_first_block and (block_path == "" or block.has_subblocks):
                    first_needs_blank = True

            rendered = _render_tree(
                tree,
                child_indent,
                step,
                prefer_dotted=prefer_dotted,
                blank_before_blocks=(block_path == "" or block.has_subblocks),
                first_item_needs_blank=first_needs_blank,
            )
            insert_patches.append((insert_at, insert_at, rendered))

        lines = _apply_line_patches(lines, insert_patches)

    merged_text = _reconstruct_text(lines, doc)

    # Verify round-trip parse and comment preservation.
    orig_doc = parse_hjson(raw_text, label + " (orig)")
    final_doc = parse_hjson(merged_text, label + " (merged)")

    for key, orig_entry in orig_doc.entries.items():
        if key not in updates:
            if key not in final_doc.entries or final_doc.entries[key].value != orig_entry.value:
                raise LocalizationError(f"{label}: untouched original key {key!r} changed during merge")

    for key, target_val in updates.items():
        if key not in final_doc.entries or final_doc.entries[key].value != target_val:
            raise LocalizationError(f"{label}: updated key {key!r} did not round-trip to expected value")

    if final_doc.comment_lines != orig_doc.comment_lines:
        raise LocalizationError(f"{label}: comment lines were not preserved during merge")

    # Verify strict check_content.py-compatible parseability (no unexpected syntax).
    _verify_check_content_compatible(merged_text, final_doc.entries, label)

    stats = {"added": added, "replaced": replaced, "unchanged": unchanged, "total": len(final_doc.entries)}
    return merged_text, stats


def _verify_check_content_compatible(text: str, expected: dict[str, str], label: str) -> None:
    """Confirm the emitted HJSON parses cleanly under tools/check_content.py's line reader."""
    # Note: check_content.py supports // and # comments, nested blocks, ''' blocks, and quoted/bare values.
    # If original file contains /* */ block comments, skip that specific strict check on block-comment lines.
    if "/*" in text:
        return
    out: dict[str, str] = {}
    stack: list[str] = []
    it = iter(row.strip() for row in text.splitlines())
    for line in it:
        if not line or line.startswith(("//", "#")):
            continue
        if line == "}":
            stack.pop()
            continue
        key, sep, raw = line.partition(":")
        if not sep or not re.fullmatch(r"[\w.]+", key):
            raise LocalizationError(f"{label}: check_content.py compatibility failed on line: {line!r}")
        value = raw.strip()
        if value == "{":
            stack.append(key)
            continue
        if not value:
            opener = next(it, None)
            if opener != "'''":
                raise LocalizationError(f"{label}: check_content.py expected \"'''\" after {key!r}, got {opener!r}")
            block: list[str] = []
            while True:
                row = next(it, None)
                if row is None:
                    raise LocalizationError(f"{label}: unterminated ''' in check_content compatibility check")
                if row == "'''":
                    break
                block.append(row)
            value = "\n".join(block)
        elif value.startswith('"'):
            value = json.loads(value)
        full = ".".join(stack + [key])
        if full in out:
            raise LocalizationError(f"{label}: duplicate key {full!r} in check_content check")
        out[full] = value
    if stack:
        raise LocalizationError(f"{label}: unclosed group in check_content check")
    if set(out.keys()) != set(expected.keys()):
        raise LocalizationError(f"{label}: check_content key mismatch: {set(out.keys()) ^ set(expected.keys())}")


def validate_bilingual_consistency(zh_text: str, en_text: str) -> dict[str, Any]:
    """Validate full key parity, placeholder parity, and item/NPC metadata on merged zh & en."""
    zh_doc = parse_hjson(zh_text, "zh-Hans")
    en_doc = parse_hjson(en_text, "en-US")

    zh_keys = set(zh_doc.entries.keys())
    en_keys = set(en_doc.entries.keys())
    if zh_keys != en_keys:
        only_zh = sorted(zh_keys - en_keys)
        only_en = sorted(en_keys - zh_keys)
        raise LocalizationError(
            f"zh/en key mismatch: only_in_zh={only_zh[:10]}, only_in_en={only_en[:10]}"
        )

    for key in sorted(zh_keys):
        _validate_pair(key, zh_doc.entries[key].value, en_doc.entries[key].value, "merged zh/en")

    warnings: list[str] = []
    for key in sorted(zh_keys):
        if key.startswith("Items.") and key.endswith(".DisplayName"):
            tooltip_key = key.removesuffix("DisplayName") + "Tooltip"
            if tooltip_key not in en_keys:
                raise LocalizationError(f"Missing Tooltip key for item: {tooltip_key}")
        elif key.startswith("NPCs.") and key.endswith(".DisplayName"):
            npc_name = key.split(".")[1]
            bestiary_key = f"Bestiary.{npc_name}"
            if bestiary_key not in en_keys:
                warnings.append(f"Missing Bestiary entry for NPC: {bestiary_key}")

    return {"total_keys": len(zh_keys), "warnings": warnings}


def collect_module_files(modules_dir: Path, explicit_files: list[Path]) -> list[Path]:
    if explicit_files:
        for p in explicit_files:
            if not p.is_file():
                raise LocalizationError(f"Module JSON not found: {p}")
        return sorted(explicit_files, key=lambda p: p.name)
    if not modules_dir.is_dir():
        raise LocalizationError(f"Modules directory not found: {modules_dir}")
    return sorted(modules_dir.glob("*.json"), key=lambda p: p.name)


def run_merge(
    zh_path: Path,
    en_path: Path,
    module_files: list[Path],
    output_dir: Path | None = None,
    in_place: bool = False,
    verify_idempotent: bool = True,
) -> dict[str, Any]:
    if in_place and output_dir is not None:
        raise LocalizationError("Cannot combine --in-place and --output-dir")

    zh_updates, en_updates, owners = load_module_updates(module_files)
    zh_raw = zh_path.read_text(encoding="utf-8")
    en_raw = en_path.read_text(encoding="utf-8")

    zh_merged, zh_stats = merge_hjson_text(zh_raw, zh_updates, str(zh_path))
    en_merged, en_stats = merge_hjson_text(en_raw, en_updates, str(en_path))

    consistency = validate_bilingual_consistency(zh_merged, en_merged)

    if verify_idempotent:
        zh_second, zh_second_stats = merge_hjson_text(zh_merged, zh_updates, str(zh_path) + " (pass 2)")
        en_second, en_second_stats = merge_hjson_text(en_merged, en_updates, str(en_path) + " (pass 2)")
        if zh_second != zh_merged or zh_second_stats["added"] != 0 or zh_second_stats["replaced"] != 0:
            raise LocalizationError("Idempotency check failed for zh-Hans output")
        if en_second != en_merged or en_second_stats["added"] != 0 or en_second_stats["replaced"] != 0:
            raise LocalizationError("Idempotency check failed for en-US output")

    written: list[str] = []
    if output_dir is not None:
        output_dir.mkdir(parents=True, exist_ok=True)
        out_zh = output_dir / zh_path.name
        out_en = output_dir / en_path.name
        if out_zh.resolve() == zh_path.resolve() or out_en.resolve() == en_path.resolve():
            raise LocalizationError("--output-dir must not point at original HJSON files; use --in-place explicitly")
        out_zh.write_text(zh_merged, encoding="utf-8")
        out_en.write_text(en_merged, encoding="utf-8")
        written = [str(out_zh), str(out_en)]
    elif in_place:
        zh_path.write_text(zh_merged, encoding="utf-8")
        en_path.write_text(en_merged, encoding="utf-8")
        written = [str(zh_path), str(en_path)]

    return {
        "modules": [p.name for p in module_files],
        "module_keys": len(owners),
        "zh": zh_stats,
        "en": en_stats,
        "total_keys": consistency["total_keys"],
        "warnings": consistency["warnings"],
        "idempotent": verify_idempotent,
        "written": written,
    }


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Merge Emperor's Wrath module *.json localization patches into Terra Falls HJSON files."
    )
    parser.add_argument(
        "--modules-dir",
        type=Path,
        default=DEFAULT_MODULES_DIR,
        help="Directory containing module *.json files (default: production/EmperorsWrath)",
    )
    parser.add_argument(
        "--module",
        type=Path,
        action="append",
        default=[],
        help="Explicit module JSON file (repeatable; overrides --modules-dir glob)",
    )
    parser.add_argument("--zh", type=Path, default=DEFAULT_ZH, help="Path to zh-Hans HJSON")
    parser.add_argument("--en", type=Path, default=DEFAULT_EN, help="Path to en-US HJSON")
    parser.add_argument(
        "--output-dir",
        type=Path,
        default=None,
        help="Write merged copies into this directory (leaves originals untouched)",
    )
    parser.add_argument(
        "--in-place",
        action="store_true",
        help="Overwrite --zh and --en in place (for final integration only)",
    )
    parser.add_argument(
        "--no-idempotent-check",
        action="store_true",
        help="Skip the second-pass idempotency verification",
    )
    parser.add_argument("--json", action="store_true", help="Emit machine-readable JSON summary")

    args = parser.parse_args(argv)
    try:
        module_files = collect_module_files(args.modules_dir, args.module)
        report = run_merge(
            zh_path=args.zh,
            en_path=args.en,
            module_files=module_files,
            output_dir=args.output_dir,
            in_place=args.in_place,
            verify_idempotent=not args.no_idempotent_check,
        )
    except LocalizationError as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 1

    if args.json:
        print(json.dumps(report, ensure_ascii=False, indent=2))
    else:
        mode = "IN-PLACE" if args.in_place else ("COPY -> " + str(args.output_dir) if args.output_dir else "DRY-RUN")
        print(
            f"PASS [{mode}] modules={report['modules']} ({report['module_keys']} keys) | "
            f"zh: +{report['zh']['added']} ~{report['zh']['replaced']} ={report['zh']['unchanged']} | "
            f"en: +{report['en']['added']} ~{report['en']['replaced']} ={report['en']['unchanged']} | "
            f"total={report['total_keys']} matched keys | idempotent={report['idempotent']}"
        )
        for w in report["warnings"]:
            print(f"WARN: {w}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
