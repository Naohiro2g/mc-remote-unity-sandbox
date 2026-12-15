#!/usr/bin/env python3
"""Static UnityFS integrity verifier for WebGL.data."""

import hashlib
import json
import struct
import sys
from pathlib import Path


def lz4_decompress(src: bytes, uncompressed_size: int) -> bytes:
    out = bytearray()
    i = 0
    n = len(src)
    while i < n and len(out) < uncompressed_size:
        token = src[i]
        i += 1
        lit_len = token >> 4
        if lit_len == 15:
            while True:
                b = src[i]
                i += 1
                lit_len += b
                if b != 255:
                    break
        out.extend(src[i : i + lit_len])
        i += lit_len
        if i >= n or len(out) >= uncompressed_size:
            break
        match_off = src[i] | (src[i + 1] << 8)
        i += 2
        match_len = (token & 0x0F) + 4
        if match_len == 19:
            while True:
                b = src[i]
                i += 1
                match_len += b
                if b != 255:
                    break
        start = len(out) - match_off
        for k in range(match_len):
            out.append(out[start + k])
    return bytes(out)


def parse_unity_web_data(buf: bytes) -> dict[str, bytes]:
    sig_end = buf.index(b"\x00")
    sig = buf[:sig_end].decode("ascii", errors="replace")
    if not sig.startswith("UnityWebData"):
        raise ValueError(f"Unexpected WebGL.data signature: {sig!r}")
    pos = sig_end + 1
    head_end = struct.unpack_from("<I", buf, pos)[0]
    pos += 4
    entries: dict[str, bytes] = {}
    while pos < head_end:
        offset, size, name_len = struct.unpack_from("<III", buf, pos)
        pos += 12
        name = buf[pos : pos + name_len].decode("utf-8", errors="replace")
        pos += name_len
        if offset + size > len(buf):
            raise ValueError(f"Entry {name!r} exceeds WebGL.data size")
        entries[name] = buf[offset : offset + size]
    return entries


def parse_unityfs(buf: bytes) -> dict[str, bytes]:
    pos = 0

    def read_cstr() -> str:
        nonlocal pos
        end = buf.index(b"\x00", pos)
        s = buf[pos:end].decode("utf-8", errors="replace")
        pos = end + 1
        return s

    sig = read_cstr()
    if sig != "UnityFS":
        raise ValueError(f"Unexpected UnityFS signature: {sig!r}")
    ver = struct.unpack_from(">I", buf, pos)[0]
    pos += 4
    _unity_ver = read_cstr()
    _unity_rev = read_cstr()
    _size, c_info, u_info, flags = struct.unpack_from(">QIII", buf, pos)
    pos += 20
    if ver >= 7:
        pos = (pos + 15) & ~15
    comp_type = flags & 0x3F
    info_at_end = bool(flags & 0x80)
    if info_at_end:
        raw_info = buf[len(buf) - c_info :]
        data_start = pos
    else:
        raw_info = buf[pos : pos + c_info]
        data_start = pos + c_info
        if flags & 0x200:
            data_start = (data_start + 15) & ~15
    info = lz4_decompress(raw_info, u_info) if comp_type in (2, 3) else raw_info

    ip = 16
    block_count = struct.unpack_from(">I", info, ip)[0]
    ip += 4
    blocks = []
    for _ in range(block_count):
        u_sz, c_sz, bflags = struct.unpack_from(">IIH", info, ip)
        ip += 10
        blocks.append((u_sz, c_sz, bflags))
    node_count = struct.unpack_from(">I", info, ip)[0]
    ip += 4
    nodes = []
    for _ in range(node_count):
        noff, nsz, nflags = struct.unpack_from(">QQI", info, ip)
        ip += 20
        nend = info.index(b"\x00", ip)
        npath = info[ip:nend].decode("utf-8", errors="replace")
        ip = nend + 1
        nodes.append((npath, noff, nsz, nflags))

    full = bytearray()
    dp = data_start
    for u_sz, c_sz, bflags in blocks:
        bcomp = bflags & 0x3F
        chunk = buf[dp : dp + c_sz]
        dp += c_sz
        full.extend(lz4_decompress(chunk, u_sz) if bcomp in (2, 3) else chunk)
    full_bytes = bytes(full)
    return {npath: full_bytes[noff : noff + nsz] for npath, noff, nsz, _ in nodes}


def main() -> int:
    if len(sys.argv) != 2:
        print(f"Usage: {sys.argv[0]} <path/to/WebGL.data>", file=sys.stderr)
        return 2
    target = Path(sys.argv[1])
    raw = target.read_bytes()
    entries = parse_unity_web_data(raw)
    errors = []
    sa = json.loads(entries["ScriptingAssemblies.json"].decode("utf-8"))
    if "Code2Create.UnitySandbox.LocalDemo.dll" not in sa.get("names", []):
        errors.append("ScriptingAssemblies.json missing Code2Create.UnitySandbox.LocalDemo.dll")
    if not entries.get("Il2CppData/Metadata/global-metadata.dat"):
        errors.append("missing global-metadata.dat")
    fs_files = parse_unityfs(entries["data.unity3d"])
    for name, data in sorted(fs_files.items()):
        print(f"  UnityFS {name:30s} {len(data):10d} B  sha256={hashlib.sha256(data).hexdigest()}")
    gga = fs_files.get("globalgamemanagers.assets", b"")
    if b"LocalSandboxDemo" not in gga:
        errors.append(f"globalgamemanagers.assets ({len(gga)} B) missing LocalSandboxDemo MonoScript")
    lvl0 = fs_files.get("level0", b"")
    if b"Local Sandbox Demo" not in lvl0:
        errors.append("level0 missing 'Local Sandbox Demo' GameObject")
    if len(lvl0) < 1150:
        errors.append(f"level0 size too small ({len(lvl0)} B < 1150 B)")
    if errors:
        for err in errors:
            print(f"FAIL: {err}", file=sys.stderr)
        return 1
    print("PASS: WebGL.data static UnityFS check succeeded.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
