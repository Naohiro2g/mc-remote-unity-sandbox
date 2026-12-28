#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT_DIR"

SANDBOX_VERSION="${SANDBOX_VERSION:-$(tr -d '[:space:]' < "$ROOT_DIR/VERSION")}"
if [[ -z "$SANDBOX_VERSION" ]]; then
  echo "ERROR: VERSION file is empty and SANDBOX_VERSION is unset." >&2
  exit 1
fi

VERSION_PREFIX="$(printf '%s' "$SANDBOX_VERSION" | sed -E 's/^([0-9]+\.[0-9]+\.[0-9]+).*/\1/')"
PROTOCOL_VERSION="${PROTOCOL_VERSION:-$(sed -nE 's/.*ProtocolVersion = "([^"]+)".*/\1/p' server/src/Code2Create.UnitySandbox.World/WorldConstants.cs | head -n 1)}"
GIT_COMMIT="${GIT_COMMIT:-$(git rev-parse HEAD)}"
BUILD_DATE="${BUILD_DATE:-$(date -u +"%Y-%m-%dT%H:%M:%SZ")}"
WEBGL_DIST="${WEBGL_DIST:-unity/Builds/WebGL}"
OUT_DIR="${OUT_DIR:-$ROOT_DIR/.local/lan-packages/${SANDBOX_VERSION}}"
UNITY_EDITOR="${UNITY_EDITOR:-${HOME}/Unity/Hub/Editor/6000.6.8f1/Editor/Unity}"

if [[ "${BUILD_WEBGL:-0}" == "1" ]]; then
  if [[ ! -x "$UNITY_EDITOR" ]]; then
    echo "ERROR: Unity Editor not found at '$UNITY_EDITOR'." >&2
    exit 1
  fi
  echo "==> Clean rebuilding Unity WebGL (${SANDBOX_VERSION}) ..."
  rm -rf "${ROOT_DIR}/${WEBGL_DIST}"
  if [[ -d "${ROOT_DIR}/unity/Library" ]]; then
    find "${ROOT_DIR}/unity/Library" -mindepth 1 -maxdepth 1 ! -name PackageCache -exec rm -rf {} +
  fi
  UNITY_LOG_TMP="$(mktemp)"
  UNITY_WEBGL_BUILD_PATH="${ROOT_DIR}/${WEBGL_DIST}" \
    "$UNITY_EDITOR" -batchmode -nographics -quit \
      -buildTarget WebGL \
      -projectPath "${ROOT_DIR}/unity" \
      -executeMethod Code2Create.UnitySandbox.LocalDemo.DemoEditor.BuildWebGL \
      -logFile "$UNITY_LOG_TMP"
  grep -F "LOCAL_SANDBOX_WEBGL_BUILD_PASS" "$UNITY_LOG_TMP"
  rm -f "$UNITY_LOG_TMP"
fi

if [[ ! -f "${ROOT_DIR}/${WEBGL_DIST}/Build/WebGL.data" ]]; then
  echo "ERROR: WebGL build output not found at '${ROOT_DIR}/${WEBGL_DIST}/Build/WebGL.data'." >&2
  exit 1
fi

echo "==> Checking WebGL.data static UnityFS integrity ..."
python3 "${ROOT_DIR}/scripts/lan/check_webgl_data.py" "${ROOT_DIR}/${WEBGL_DIST}/Build/WebGL.data"
WEBGL_DATA_SHA256="$(sha256sum "${ROOT_DIR}/${WEBGL_DIST}/Build/WebGL.data" | awk '{print $1}')"

TMP_WORK="$(mktemp -d)"
trap 'rm -rf "$TMP_WORK"' EXIT

mkdir -p "$OUT_DIR"
SERVER_CSPROJ="${ROOT_DIR}/server/src/Code2Create.UnitySandbox.Server/Code2Create.UnitySandbox.Server.csproj"

declare -a TARGETS=(
  "windows-x64:win-x64"
  "macos-arm64:osx-arm64"
  "linux-x64:linux-x64"
)

MANIFEST_ITEMS="[]"

for pair in "${TARGETS[@]}"; do
  OS_ID="${pair%%:*}"
  RID="${pair##*:}"
  ZIP_NAME="mc-remote-dotnet-sandbox-LAN-${SANDBOX_VERSION}-${OS_ID}.zip"
  STAGE_ROOT="${TMP_WORK}/${OS_ID}"
  PKG_DIR="${STAGE_ROOT}/mc-remote-dotnet-sandbox-LAN/${SANDBOX_VERSION}"
  PUB_LOG="${TMP_WORK}/publish-${OS_ID}.log"

  mkdir -p "${PKG_DIR}/data/server" "${PKG_DIR}/data/webapps/unity-app"

  echo "==> Publishing .NET 9 self-contained (${RID}) ..."
  if ! dotnet publish "$SERVER_CSPROJ" \
      -c Release \
      -r "$RID" \
      --self-contained true \
      "/p:VersionPrefix=${VERSION_PREFIX}" \
      "/p:InformationalVersion=${SANDBOX_VERSION}" \
      "/p:IncludeSourceRevisionInInformationalVersion=false" \
      "/p:DebugType=None" \
      "/p:DebugSymbols=false" \
      -o "${PKG_DIR}/data/server" > "$PUB_LOG" 2>&1; then
    tail -n 80 "$PUB_LOG" >&2
    exit 1
  fi

  if [[ "$OS_ID" == "macos-arm64" ]]; then
    echo "==> Applying & verifying macOS arm64 ad-hoc Mach-O signature ..."
    python3 "${ROOT_DIR}/scripts/lan/adhoc_codesign_macho.py" \
      --apphost "${PKG_DIR}/data/server/Code2Create.UnitySandbox.Server" \
      --verify-dir "${PKG_DIR}/data/server"
  fi

  cp -a "${ROOT_DIR}/${WEBGL_DIST}/." "${PKG_DIR}/data/webapps/unity-app/"
  cp "${ROOT_DIR}/THIRD-PARTY-NOTICES.txt" "${PKG_DIR}/data/webapps/unity-app/THIRD-PARTY-NOTICES.txt"

  python3 "${ROOT_DIR}/scripts/lan/generate_lan_docs.py" \
    --pkg-dir "$PKG_DIR" \
    --os-id "$OS_ID" \
    --rid "$RID" \
    --version "$SANDBOX_VERSION" \
    --protocol "$PROTOCOL_VERSION" \
    --commit "$GIT_COMMIT" \
    --build-date "$BUILD_DATE" \
    --webgl-data-sha256 "$WEBGL_DATA_SHA256"

  python3 "${ROOT_DIR}/scripts/lan/package_zip.py" \
    --source-root "$STAGE_ROOT" \
    --output-zip "${OUT_DIR}/${ZIP_NAME}" \
    --os-id "$OS_ID"
done

(
  cd "$OUT_DIR"
  sha256sum mc-remote-dotnet-sandbox-LAN-"${SANDBOX_VERSION}"-*.zip > SHA256SUMS.txt
)

python3 - "$OUT_DIR" "$SANDBOX_VERSION" "$PROTOCOL_VERSION" "$GIT_COMMIT" "$BUILD_DATE" "$WEBGL_DATA_SHA256" <<'PY'
import hashlib
import json
import sys
from pathlib import Path

out_dir = Path(sys.argv[1])
version, protocol, commit, build_date, webgl_sha = sys.argv[2:7]
artifacts = []
for z in sorted(out_dir.glob(f"mc-remote-dotnet-sandbox-LAN-{version}-*.zip")):
    data = z.read_bytes()
    artifacts.append({
        "fileName": z.name,
        "bytes": len(data),
        "sha256": hashlib.sha256(data).hexdigest(),
    })

manifest = {
    "packageName": "mc-remote-dotnet-sandbox-LAN",
    "version": version,
    "protocol": protocol,
    "httpPort": 8701,
    "tcpPort": 25585,
    "sourceCommit": commit,
    "buildDate": build_date,
    "webglDataSha256": webgl_sha,
    "artifacts": artifacts,
}
(out_dir / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print("Wrote", out_dir / "manifest.json")
PY

echo "==> LAN packages built in: ${OUT_DIR}"
cat "${OUT_DIR}/SHA256SUMS.txt"
