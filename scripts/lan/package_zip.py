#!/usr/bin/env python3
"""Creates reproducible OS-aware ZIP archives preserving Unix permissions and modern timestamps."""

import argparse
import os
import stat
import time
import zipfile
from pathlib import Path


EXECUTABLE_NAMES = {
    "start-dotnet-sandbox.command",
    "start-dotnet-sandbox.sh",
    "Code2Create.UnitySandbox.Server",
}


def is_executable(path: Path, os_id: str) -> bool:
    if os_id == "windows-x64":
        return False
    if path.name in EXECUTABLE_NAMES:
        return True
    if path.suffix in (".dylib", ".so", ".sh", ".command"):
        return True
    st_mode = path.stat().st_mode
    return bool(st_mode & stat.S_IXUSR)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--source-root", required=True, help="Staging root containing mc-remote-dotnet-sandbox-LAN/")
    parser.add_argument("--output-zip", required=True)
    parser.add_argument("--os-id", required=True, choices=["windows-x64", "macos-arm64", "linux-x64"])
    args = parser.parse_args()

    src_root = Path(args.source_root)
    out_zip = Path(args.output_zip)
    out_zip.parent.mkdir(parents=True, exist_ok=True)

    now = time.gmtime()
    dt = (max(now.tm_year, 2024), now.tm_mon, now.tm_mday, now.tm_hour, now.tm_min, now.tm_sec)
    is_unix_zip = args.os_id != "windows-x64"

    entries = sorted(src_root.rglob("*"), key=lambda p: p.relative_to(src_root).as_posix())
    unpacked_bytes = 0

    with zipfile.ZipFile(out_zip, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        for item in entries:
            rel = item.relative_to(src_root).as_posix()
            if item.is_dir():
                zi = zipfile.ZipInfo(rel.rstrip("/") + "/", date_time=dt)
                if is_unix_zip:
                    zi.create_system = 3
                    zi.external_attr = (stat.S_IFDIR | 0o755) << 16
                else:
                    zi.external_attr = 0x10
                zf.writestr(zi, b"")
            else:
                data = item.read_bytes()
                unpacked_bytes += len(data)
                zi = zipfile.ZipInfo(rel, date_time=dt)
                zi.compress_type = zipfile.ZIP_DEFLATED
                if is_unix_zip:
                    zi.create_system = 3
                    mode = 0o755 if is_executable(item, args.os_id) else 0o644
                    zi.external_attr = (stat.S_IFREG | mode) << 16
                else:
                    zi.external_attr = 0x20
                zf.writestr(zi, data)

    print(f"PACKAGED {out_zip.name}: zip={out_zip.stat().st_size} bytes, unpacked={unpacked_bytes} bytes")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
