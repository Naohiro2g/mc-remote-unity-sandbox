#!/usr/bin/env python3
"""Restores and verifies macOS arm64 ad-hoc Mach-O code signatures on Linux cross-published .NET 9 apphosts."""

import argparse
import glob
import hashlib
import json
import os
import struct
import sys
from pathlib import Path

MH_MAGIC_64 = 0xFEEDFACF
LC_SEGMENT_64 = 0x19
LC_SYMTAB = 0x2
LC_CODE_SIGNATURE = 0x1D
CSMAGIC_EMBEDDED_SIGNATURE = 0xFADE0CC0
CSMAGIC_CODEDIRECTORY = 0xFADE0C02
CSMAGIC_ENTITLEMENTS = 0xFADE7171
CS_ADHOC = 0x2


def find_apphost_template(explicit_path: str | None) -> Path:
    if explicit_path:
        p = Path(explicit_path)
        if not p.is_file():
            raise FileNotFoundError(f"Explicit apphost template not found: {p}")
        return p

    nuget_root = Path(os.environ.get("NUGET_PACKAGES") or Path.home() / ".nuget" / "packages")
    assets_file = (
        Path(__file__).resolve().parents[2]
        / "server"
        / "src"
        / "Code2Create.UnitySandbox.Server"
        / "obj"
        / "project.assets.json"
    )
    if assets_file.is_file():
        try:
            assets = json.loads(assets_file.read_text(encoding="utf-8"))
            for lib_key in assets.get("libraries", {}):
                if lib_key.lower().startswith("microsoft.netcore.app.host.osx-arm64/"):
                    ver = lib_key.split("/", 1)[1]
                    candidate = (
                        nuget_root
                        / "microsoft.netcore.app.host.osx-arm64"
                        / ver
                        / "runtimes"
                        / "osx-arm64"
                        / "native"
                        / "apphost"
                    )
                    if candidate.is_file():
                        return candidate
        except Exception:
            pass

    patterns = [
        str(nuget_root / "microsoft.netcore.app.host.osx-arm64" / "*" / "runtimes" / "osx-arm64" / "native" / "apphost"),
        "/usr/lib/dotnet/packs/Microsoft.NETCore.App.Host.osx-arm64/*/runtimes/osx-arm64/native/apphost",
    ]
    candidates: list[Path] = []
    for pat in patterns:
        candidates.extend(Path(m) for m in glob.glob(pat))
    if not candidates:
        raise FileNotFoundError("Could not locate NuGet Microsoft.NETCore.App.Host.osx-arm64 apphost template.")
    candidates.sort(key=lambda p: p.parts[-5])
    return candidates[-1]


def parse_macho_layout(data: bytes) -> dict:
    if len(data) < 32:
        raise ValueError("File too small for Mach-O 64 header.")
    magic, _, _, _, ncmds, sizeofcmds, _, _ = struct.unpack_from("<IIIIIIII", data, 0)
    if magic != MH_MAGIC_64:
        raise ValueError(f"Not a 64-bit little-endian Mach-O file (magic=0x{magic:08x}).")

    off = 32
    linkedit = None
    symtab_end = None
    codesig = None
    for i in range(ncmds):
        cmd, cmdsize = struct.unpack_from("<II", data, off)
        if cmd == LC_SEGMENT_64:
            segname = data[off + 8 : off + 24].rstrip(b"\x00")
            if segname == b"__LINKEDIT":
                vmaddr, vmsize, fileoff, filesize = struct.unpack_from("<QQQQ", data, off + 24)
                linkedit = {
                    "cmd_off": off,
                    "vmaddr": vmaddr,
                    "vmsize": vmsize,
                    "fileoff": fileoff,
                    "filesize": filesize,
                }
        elif cmd == LC_SYMTAB:
            symoff, nsyms, stroff, strsize = struct.unpack_from("<IIII", data, off + 8)
            symtab_end = stroff + strsize
        elif cmd == LC_CODE_SIGNATURE:
            dataoff, datasize = struct.unpack_from("<II", data, off + 8)
            codesig = {"index": i, "cmd_off": off, "dataoff": dataoff, "datasize": datasize}
        off += cmdsize

    return {
        "ncmds": ncmds,
        "sizeofcmds": sizeofcmds,
        "linkedit": linkedit,
        "symtab_end": symtab_end,
        "codesig": codesig,
    }


def resign_from_template(unsigned_bytes: bytes, template_bytes: bytes) -> bytes:
    t_layout = parse_macho_layout(template_bytes)
    t_codesig = t_layout["codesig"]
    t_linkedit = t_layout["linkedit"]
    if t_codesig is None or t_linkedit is None:
        raise ValueError("Template apphost does not contain __LINKEDIT or LC_CODE_SIGNATURE.")

    dataoff = t_codesig["dataoff"]
    datasize = t_codesig["datasize"]
    u_layout = parse_macho_layout(unsigned_bytes)
    if u_layout["codesig"] is not None:
        raise ValueError("Target binary already has LC_CODE_SIGNATURE.")
    if u_layout["linkedit"] is None:
        raise ValueError("Target binary has no __LINKEDIT segment.")
    if len(unsigned_bytes) > dataoff:
        raise ValueError(f"Unsigned binary ({len(unsigned_bytes)} B) exceeds template codeLimit ({dataoff} B).")
    if u_layout["ncmds"] + 1 != t_layout["ncmds"] or u_layout["sizeofcmds"] + 16 != t_layout["sizeofcmds"]:
        raise ValueError("Target load command table layout does not match template.")

    cmd_slot = 32 + u_layout["sizeofcmds"]
    if any(unsigned_bytes[cmd_slot : cmd_slot + 16]):
        raise ValueError("Load command header padding is unexpectedly non-zero.")

    out = bytearray(unsigned_bytes)
    if len(out) < dataoff:
        out.extend(b"\x00" * (dataoff - len(out)))

    struct.pack_into("<II", out, 16, t_layout["ncmds"], t_layout["sizeofcmds"])
    le_off = u_layout["linkedit"]["cmd_off"]
    struct.pack_into("<Q", out, le_off + 32, t_linkedit["vmsize"])
    struct.pack_into("<Q", out, le_off + 48, t_linkedit["filesize"])
    struct.pack_into("<IIII", out, cmd_slot, LC_CODE_SIGNATURE, 16, dataoff, datasize)

    sig_area = bytearray(template_bytes[dataoff : dataoff + datasize])
    sb_magic, _, sb_count = struct.unpack_from(">III", sig_area, 0)
    if sb_magic != CSMAGIC_EMBEDDED_SIGNATURE:
        raise ValueError(f"Unexpected SuperBlob magic: 0x{sb_magic:08x}")

    cd_off = None
    for b in range(sb_count):
        btype, boff = struct.unpack_from(">II", sig_area, 12 + b * 8)
        if btype == 0:
            cd_off = boff
            break
    if cd_off is None:
        raise ValueError("CodeDirectory missing from template signature.")

    (
        cd_magic,
        _,
        _,
        cd_flags,
        hash_offset,
        _,
        _,
        n_code_slots,
        code_limit,
        hash_size,
        hash_type,
        _,
        page_size_log2,
        _,
    ) = struct.unpack_from(">IIIIIIIIIbbbbI", sig_area, cd_off)

    if cd_magic != CSMAGIC_CODEDIRECTORY or (cd_flags & CS_ADHOC) == 0:
        raise ValueError("Template CodeDirectory is not an ad-hoc CodeDirectory.")
    if code_limit != dataoff or hash_size != 32 or hash_type != 2:
        raise ValueError("Unexpected CodeDirectory hash configuration.")

    page_bytes = 1 << page_size_log2
    for slot in range(n_code_slots):
        p_start = slot * page_bytes
        p_end = min(p_start + page_bytes, code_limit)
        digest = hashlib.sha256(out[p_start:p_end]).digest()
        h_pos = cd_off + hash_offset + slot * 32
        sig_area[h_pos : h_pos + 32] = digest

    out.extend(sig_area)
    return bytes(out)


def verify_signed_apphost(data: bytes) -> int:
    layout = parse_macho_layout(data)
    codesig = layout["codesig"]
    if codesig is None:
        raise ValueError("Signed apphost lacks LC_CODE_SIGNATURE.")
    dataoff = codesig["dataoff"]
    datasize = codesig["datasize"]
    if dataoff + datasize > len(data):
        raise ValueError("LC_CODE_SIGNATURE extends past EOF.")

    sig_area = data[dataoff : dataoff + datasize]
    sb_magic, _, sb_count = struct.unpack_from(">III", sig_area, 0)
    if sb_magic != CSMAGIC_EMBEDDED_SIGNATURE:
        raise ValueError("Invalid SuperBlob magic.")

    cd_off = None
    has_entitlements = False
    for b in range(sb_count):
        btype, boff = struct.unpack_from(">II", sig_area, 12 + b * 8)
        bmagic = struct.unpack_from(">I", sig_area, boff)[0]
        if btype == 0:
            cd_off = boff
        elif btype == 5 and bmagic == CSMAGIC_ENTITLEMENTS:
            has_entitlements = True
    if cd_off is None or not has_entitlements:
        raise ValueError("Missing CodeDirectory or CoreCLR entitlements blob.")

    (
        _,
        _,
        _,
        cd_flags,
        hash_offset,
        _,
        _,
        n_code_slots,
        code_limit,
        hash_size,
        hash_type,
        _,
        page_size_log2,
        _,
    ) = struct.unpack_from(">IIIIIIIIIbbbbI", sig_area, cd_off)
    if (cd_flags & CS_ADHOC) == 0 or hash_size != 32 or hash_type != 2:
        raise ValueError("Invalid CodeDirectory flags or hash parameters.")

    page_bytes = 1 << page_size_log2
    for slot in range(n_code_slots):
        p_start = slot * page_bytes
        p_end = min(p_start + page_bytes, code_limit)
        expected = hashlib.sha256(data[p_start:p_end]).digest()
        h_pos = cd_off + hash_offset + slot * 32
        if sig_area[h_pos : h_pos + 32] != expected:
            raise ValueError(f"Page hash mismatch at slot {slot}.")
    return n_code_slots


def run_template_roundtrip_selftest(template_bytes: bytes) -> None:
    t_layout = parse_macho_layout(template_bytes)
    t_codesig = t_layout["codesig"]
    t_linkedit = t_layout["linkedit"]
    assert t_codesig is not None and t_linkedit is not None and t_layout["symtab_end"] is not None

    stripped_end = t_layout["symtab_end"]
    stripped = bytearray(template_bytes[:stripped_end])
    struct.pack_into("<II", stripped, 16, t_layout["ncmds"] - 1, t_layout["sizeofcmds"] - 16)
    stripped[t_codesig["cmd_off"] : t_codesig["cmd_off"] + 16] = b"\x00" * 16
    new_le_size = stripped_end - t_linkedit["fileoff"]
    struct.pack_into("<Q", stripped, t_linkedit["cmd_off"] + 32, new_le_size)
    struct.pack_into("<Q", stripped, t_linkedit["cmd_off"] + 48, new_le_size)

    rebuilt = resign_from_template(bytes(stripped), template_bytes)
    if rebuilt != template_bytes:
        raise AssertionError("Self-test failed: bit-for-bit template roundtrip mismatch.")


def verify_directory_machos(server_dir: Path) -> tuple[int, list[str]]:
    signed_count = 0
    unsigned: list[str] = []
    for p in sorted(server_dir.iterdir()):
        if not p.is_file():
            continue
        with p.open("rb") as f:
            head = f.read(4)
        if len(head) < 4:
            continue
        magic = struct.unpack_from("<I", head, 0)[0]
        if magic != MH_MAGIC_64:
            continue
        layout = parse_macho_layout(p.read_bytes())
        if layout["codesig"] is None:
            unsigned.append(p.name)
        else:
            signed_count += 1
    return signed_count, unsigned


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--apphost", required=True, help="Path to cross-published osx-arm64 apphost executable")
    parser.add_argument("--verify-dir", help="Optional server directory to assert zero unsigned Mach-O files remain")
    parser.add_argument("--template", help="Optional explicit NuGet apphost template path")
    args = parser.parse_args()

    template_path = find_apphost_template(args.template)
    template_bytes = template_path.read_bytes()
    run_template_roundtrip_selftest(template_bytes)

    apphost_path = Path(args.apphost)
    orig_mode = apphost_path.stat().st_mode & 0o777
    raw_apphost = apphost_path.read_bytes()
    if parse_macho_layout(raw_apphost)["codesig"] is None:
        signed_bytes = resign_from_template(raw_apphost, template_bytes)
        tmp_path = apphost_path.with_name(apphost_path.name + ".tmp")
        tmp_path.write_bytes(signed_bytes)
        tmp_path.chmod(orig_mode | 0o755)
        tmp_path.replace(apphost_path)
    else:
        signed_bytes = raw_apphost

    slots = verify_signed_apphost(signed_bytes)
    print(f"PASS: bit-for-bit template self-test & ad-hoc Mach-O signed {apphost_path.name} ({slots} SHA-256 slots verified, template={template_path})")

    if args.verify_dir:
        signed_count, unsigned = verify_directory_machos(Path(args.verify_dir))
        if unsigned:
            raise RuntimeError(f"Unsigned Mach-O binaries remain in {args.verify_dir}: {unsigned}")
        print(f"PASS: verified {signed_count} signed Mach-O binaries in {args.verify_dir} (0 unsigned)")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
