#!/usr/bin/env python3
"""Generates single-source README_ja.md, はじめに.html, NOTICE_ja.md, identity.json, and OS startup script."""

import argparse
import base64
import html
import json
from pathlib import Path


def build_sections(version: str, protocol: str, os_label: str, startup_file: str) -> list[dict]:
    return [
        {
            "id": "overview",
            "title": "1. これは何？（マイクラ不要の入門箱庭セット）",
            "paragraphs": [
                "マイクラリモコン（mc-remote）は、コーディング「で」世界を動かしながら「学び方を学ぶ」ためのツール群です。",
                "このセットには、.NET箱庭サーバーとブラウザで開く Unity Webアプリが入っています。Minecraft 本体の購入やアカウント、Java、.NET、Docker の事前インストールは不要で、インターネットに繋がらない環境でも動きます。",
            ],
            "bullets": [
                f"版 / protocol: {version} / {protocol}（対象OS: {os_label}）",
                "起動ファイル: " + startup_file,
                "Web / ランチャーポート: 8701（ランチャー: http://127.0.0.1:8701/launcher ）",
                "リモコン接続ポート (TCP): 25585",
            ],
        },
        {
            "id": "placement",
            "title": "2. 置き場所と更新のしかた",
            "paragraphs": [
                "ダウンロードした ZIP の中にある mc-remote-dotnet-sandbox-LAN フォルダーを、自分のホームフォルダーの下の mc-remote/tools/ フォルダーへ置いてください。",
                "同じ tools フォルダー内の Scratch LAN パッケージ（mc-remote-scratch-LAN）と横に並ぶ形になります。展開ツールで外側に同じ名前のフォルダーが二重にできた場合は、「" + startup_file + "」と「data」フォルダーが並んでいる場所を開いてください。",
            ],
            "code": (
                f"HOME/mc-remote/\n"
                f"└─ tools/\n"
                f"   ├─ mc-remote-scratch-LAN/\n"
                f"   └─ mc-remote-dotnet-sandbox-LAN/\n"
                f"      └─ {version}/\n"
                f"         ├─ {startup_file}\n"
                f"         ├─ はじめに.html\n"
                f"         ├─ README_ja.md\n"
                f"         ├─ NOTICE_ja.md\n"
                f"         └─ data/"
            ),
            "bullets": [
                "新しい版へ更新するときは、古い版のフォルダーへ上書きせず、隣の版番号フォルダーとして置いて切り替えてください。",
            ],
        },
        {
            "id": "startup",
            "title": "3. 起動の手順（OS別）",
            "paragraphs": [
                "お使いの OS に合わせて、以下の手順で起動してください。起動すると黒い画面（ターミナル）が開き、自動でブラウザにランチャー画面（http://127.0.0.1:8701/launcher）が開きます。",
            ],
            "bullets": [
                "Windows 11（x64）: 【重要】ZIPを展開する前に、ZIPファイルを右クリック →「プロパティ」→ 全般タブの「許可する」にチェック →「適用」を押してから展開してください。その後、start-dotnet-sandbox.cmd をダブルクリックします（またはフォルダーで Git Bash / PowerShell を開き ./start-dotnet-sandbox.cmd）。",
                "macOS（Apple Silicon）: start-dotnet-sandbox.command をダブルクリックします。初回に警告が出た場合は、システム設定「プライバシーとセキュリティ」から「このまま開く」を選んでください。2回目以降はダブルクリックで起動します（iTerm2 ではなく標準の「ターミナル」から開く構成を推奨します）。",
                "Linux（x64）: フォルダーを端末（ターミナル）で開き、./start-dotnet-sandbox.sh を実行してください。",
            ],
        },
        {
            "id": "single-pc",
            "title": "4. 1台のPCで遊ぶ流れ",
            "paragraphs": [
                "初期設定では「このPCのみ（127.0.0.1）」で待ち受けるため、自宅や1台完結のお試しでは Windows のファイアウォール確認なしで始められます。",
            ],
            "bullets": [
                "1) 起動後に開いたランチャー画面で「Unity Webアプリを開く（別タブ）」を押します（http://127.0.0.1:8701/）。",
                "2) Scratch LAN パッケージや Python から、接続先を「.NET箱庭サーバー」（127.0.0.1:25585）にしてプログラムを実行します。",
                "3) 表示された /mcremote pair NNN-NNN を、Unity Webアプリ左下のチャット欄（T または Enter で開く）に入力して送信するとペアリングが完了し、ブロックが現れます。",
            ],
        },
        {
            "id": "lan-share",
            "title": "5. 教室・家庭のLANで共有する",
            "paragraphs": [
                "先生や親御さんの PC 1台でこのセットを動かし、同じ Wi-Fi / LAN にある別の PC・iPad・Chromebook から参加できます。",
            ],
            "bullets": [
                "1) ランチャー画面の「LANに公開を ON にする」ボタンを押します。初めて ON にするときは、OS のファイアウォールや「ローカルネットワーク」の許可画面が出るので許可してください。",
                "2) ランチャーに表示された URL（例: http://192.168.x.x:8701/）または QR コードを、生徒のブラウザや iPad のカメラで開きます。アドレス欄に手入力する場合は https:// ではなく http:// を省略せずに入力してください。",
                "3) 別 PC の Scratch / Python からは、ランチャーに表示された IPアドレスとポート 25585（例: 192.168.x.x:25585）へ接続します。",
            ],
        },
        {
            "id": "stop-and-troubleshoot",
            "title": "6. 終了のしかたと困ったとき",
            "paragraphs": [
                "サーバーを止めるときは、ランチャー画面の「サーバーを安全に終了」ボタンを押すか、起動した黒い画面（ターミナル）を閉じてください。",
            ],
            "bullets": [
                "遊んでいる間は、裏で開いている黒い画面（ターミナル）を閉じないでください。ランチャーのブラウザタブ自体は閉じても動作は続き、http://127.0.0.1:8701/launcher を開くか起動ファイルをもう一度実行すれば戻れます。",
                "「ポート 8701 または 25585 が使われている」と表示された場合は、古い .NET箱庭サーバーや Docker 版が動いていないか確認してください。",
                "大きな建築で 1 回の setBlocks 上限（既定 32,768 個）を超えるときは、ランチャー画面の「1回の setBlocks 上限」から再起動なしで 262,144 個（64³）または 1,048,576 個へ広げられます。",
                "置いたブロックと自分の位置・向き・飛行モードは自動で保存されます（HOME/mc-remote/worlds/dotnet-sandbox/ など。一時的に保存しないときは --no-save を指定）。世界をリセットしてもペアリング済みの接続は維持されますが、サーバーを終了するとペアリング状態（トークン）は初期化されるため再ペアリングしてください。",
            ],
        },
    ]


def render_markdown(version: str, protocol: str, os_label: str, startup_file: str, sections: list[dict]) -> str:
    lines = [
        f"# .NET箱庭サーバー ＋ Unity Webアプリ（LANセット） v{version}",
        "",
        "> 本書と `はじめに.html` は同一の内容から生成しています。",
        "",
    ]
    for sec in sections:
        lines.append(f"## {sec['title']}")
        lines.append("")
        for p in sec.get("paragraphs", []):
            lines.append(p)
            lines.append("")
        if "code" in sec:
            lines.append("```text")
            lines.append(sec["code"])
            lines.append("```")
            lines.append("")
        for b in sec.get("bullets", []):
            lines.append(f"- {b}")
        if sec.get("bullets"):
            lines.append("")
    lines.extend([
        "## ライセンス・同梱物について",
        "",
        "同梱コンポーネントのライセンス表記は `NOTICE_ja.md` および `data/wwwroot/THIRD-PARTY-NOTICES.txt` をご確認ください。",
        "",
    ])
    return "\n".join(lines)


def render_html(version: str, protocol: str, os_label: str, startup_file: str, sections: list[dict]) -> str:
    body_parts = []
    for sec in sections:
        parts = [f"<section id=\"{html.escape(sec['id'])}\">", f"<h2>{html.escape(sec['title'])}</h2>"]
        for p in sec.get("paragraphs", []):
            parts.append(f"<p>{html.escape(p)}</p>")
        if "code" in sec:
            parts.append(f"<pre><code>{html.escape(sec['code'])}</code></pre>")
        if sec.get("bullets"):
            parts.append("<ul>")
            for b in sec["bullets"]:
                parts.append(f"<li>{html.escape(b)}</li>")
            parts.append("</ul>")
        parts.append("</section>")
        body_parts.append("\n".join(parts))

    sections_html = "\n".join(body_parts)
    launcher_svg_path = (
        Path(__file__).resolve().parents[2]
        / "server"
        / "src"
        / "Code2Create.UnitySandbox.Server"
        / "Lan"
        / "Assets"
        / "launcher-favicon.svg"
    )
    launcher_svg_b64 = base64.b64encode(launcher_svg_path.read_bytes()).decode("ascii")
    return f"""<!DOCTYPE html>
<html lang="ja">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>.NET箱庭サーバー ＋ Unity Webアプリ（LANセット） はじめに (v{html.escape(version)})</title>
  <link rel="icon" href="data:image/svg+xml;base64,{launcher_svg_b64}" type="image/svg+xml" />
  <style>
    body {{
      margin: 0;
      font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", "Hiragino Sans", "Yu Gothic UI", "Noto Sans JP", sans-serif;
      background: #f5f7fb;
      color: #162235;
      line-height: 1.65;
    }}
    main {{
      max-width: 860px;
      margin: 0 auto;
      padding: 28px 18px 48px;
    }}
    header {{
      background: #fff;
      border: 1px solid #dbe4f0;
      border-radius: 12px;
      padding: 20px 22px;
      margin-bottom: 18px;
    }}
    h1 {{ margin: 0 0 6px; font-size: 1.4rem; }}
    .sub {{ color: #52627a; font-size: 0.92rem; margin: 0; }}
    section {{
      background: #fff;
      border: 1px solid #dbe4f0;
      border-radius: 12px;
      padding: 18px 22px;
      margin-bottom: 14px;
    }}
    h2 {{ margin: 0 0 10px; font-size: 1.12rem; color: #0f3d82; }}
    p {{ margin: 0 0 10px; }}
    ul {{ margin: 6px 0 0; padding-left: 1.3rem; }}
    li {{ margin-bottom: 6px; }}
    pre {{
      background: #f8fafc;
      border: 1px solid #dbe4f0;
      border-radius: 8px;
      padding: 12px 14px;
      overflow-x: auto;
      font-size: 0.9rem;
    }}
  </style>
</head>
<body>
  <main>
    <header>
      <h1>.NET箱庭サーバー ＋ Unity Webアプリ（LANセット）</h1>
      <p class="sub">版: <strong>{html.escape(version)}</strong> / protocol: <strong>{html.escape(protocol)}</strong> / 対象: <strong>{html.escape(os_label)}</strong> / 起動ファイル: <code>{html.escape(startup_file)}</code></p>
    </header>
    {sections_html}
    <section>
      <h2>ライセンス・同梱物について</h2>
      <p>同梱コンポーネントのライセンス表記は同フォルダーの <code>NOTICE_ja.md</code> および <code>data/wwwroot/THIRD-PARTY-NOTICES.txt</code> をご確認ください。</p>
    </section>
  </main>
</body>
</html>
"""


def render_notice(version: str) -> str:
    return f"""# 同梱ソフトウェアとライセンス表記（v{version}）

本パッケージ（.NET箱庭サーバー ＋ Unity Webアプリ LANセット）には、以下のソフトウェアおよびアセットが含まれています。
各ライセンスの全文・詳細は `data/wwwroot/THIRD-PARTY-NOTICES.txt` をご確認ください。

1. **mc-remote-unity-sandbox**（.NET箱庭サーバー / 世界モデル / ローカルデモスクリプト）
   - ライセンス: MIT License（Copyright (c) 2026 Naohiro Tsuji）
2. **Noto Sans Mono CJK JP サブセットフォント**（`data/wwwroot/Build/WebGL.data` 内）
   - ライセンス: SIL Open Font License Version 1.1（全文は `data/wwwroot/THIRD-PARTY-NOTICES.txt` に収録）
3. **Newtonsoft.Json (13.0.4)**
   - ライセンス: MIT License
4. **.NET Runtime / ASP.NET Core Runtime 9.0（self-contained 同梱ランタイム）**
   - ライセンス: MIT License（Copyright (c) .NET Foundation and Contributors）
5. **Unity WebGL Player Runtime（Unity 6000.6.8f1）**
   - 対象: `data/wwwroot/Build/WebGL.loader.js`, `WebGL.framework.js`, `WebGL.wasm`, `data/wwwroot/TemplateData/*`
   - Copyright (c) Unity Technologies ApS and its licensors. All rights reserved.
   - Unity Terms of Service / Unity Companion License に基づき再配布しています（MIT ライセンスの対象外です）。
"""


def render_startup_script(os_id: str, version: str, commit: str) -> tuple[str, bytes]:
    if os_id == "windows-x64":
        content = (
            "@echo off\r\n"
            "setlocal\r\n"
            "chcp 65001 >nul\r\n"
            "cd /d \"%~dp0\"\r\n"
            f"set \"UNITY_SANDBOX_VERSION={version}\"\r\n"
            f"set \"UNITY_SANDBOX_GIT_COMMIT={commit}\"\r\n"
            "\"%~dp0data\\server\\Code2Create.UnitySandbox.Server.exe\" "
            "--profile lan --http-port 8701 --tcp-port 25585 "
            "--web-root \"%~dp0data\\wwwroot\" --settings \"%~dp0settings.json\" "
            "--open-browser --pause-on-error %*\r\n"
            "set \"EXIT_CODE=%ERRORLEVEL%\"\r\n"
            "if not \"%EXIT_CODE%\"==\"0\" (\r\n"
            "  echo.\r\n"
            "  echo サーバーが終了コード %EXIT_CODE% で停止しました。\r\n"
            "  pause\r\n"
            ")\r\n"
            "exit /b %EXIT_CODE%\r\n"
        )
        return "start-dotnet-sandbox.cmd", content.encode("utf-8")

    if os_id == "macos-arm64":
        content = (
            "#!/usr/bin/env bash\n"
            "set -euo pipefail\n"
            "SCRIPT_DIR=\"$(cd \"$(dirname \"$0\")\" && pwd)\"\n"
            "cd \"$SCRIPT_DIR\"\n"
            "if [ -x /usr/bin/xattr ]; then\n"
            "  /usr/bin/xattr -dr com.apple.quarantine \"$SCRIPT_DIR/data/server\" 2>/dev/null || true\n"
            "fi\n"
            f"export UNITY_SANDBOX_VERSION=\"{version}\"\n"
            f"export UNITY_SANDBOX_GIT_COMMIT=\"{commit}\"\n"
            "\"$SCRIPT_DIR/data/server/Code2Create.UnitySandbox.Server\" \\\n"
            "  --profile lan \\\n"
            "  --http-port 8701 \\\n"
            "  --tcp-port 25585 \\\n"
            "  --web-root \"$SCRIPT_DIR/data/wwwroot\" \\\n"
            "  --settings \"$SCRIPT_DIR/settings.json\" \\\n"
            "  --open-browser \\\n"
            "  --pause-on-error \\\n"
            "  \"$@\"\n"
        )
        return "start-dotnet-sandbox.command", content.encode("utf-8")

    if os_id == "linux-x64":
        content = (
            "#!/usr/bin/env bash\n"
            "set -euo pipefail\n"
            "SCRIPT_DIR=\"$(cd \"$(dirname \"${BASH_SOURCE[0]}\")\" && pwd)\"\n"
            "cd \"$SCRIPT_DIR\"\n"
            f"export UNITY_SANDBOX_VERSION=\"{version}\"\n"
            f"export UNITY_SANDBOX_GIT_COMMIT=\"{commit}\"\n"
            "exec \"$SCRIPT_DIR/data/server/Code2Create.UnitySandbox.Server\" \\\n"
            "  --profile lan \\\n"
            "  --http-port 8701 \\\n"
            "  --tcp-port 25585 \\\n"
            "  --web-root \"$SCRIPT_DIR/data/wwwroot\" \\\n"
            "  --settings \"$SCRIPT_DIR/settings.json\" \\\n"
            "  --open-browser \\\n"
            "  \"$@\"\n"
        )
        return "start-dotnet-sandbox.sh", content.encode("utf-8")

    raise ValueError(f"Unsupported OS target: {os_id}")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--pkg-dir", required=True)
    parser.add_argument("--os-id", required=True, choices=["windows-x64", "macos-arm64", "linux-x64"])
    parser.add_argument("--rid", required=True)
    parser.add_argument("--version", required=True)
    parser.add_argument("--protocol", required=True)
    parser.add_argument("--commit", required=True)
    parser.add_argument("--build-date", required=True)
    parser.add_argument("--webgl-data-sha256", required=True)
    args = parser.parse_args()

    os_labels = {
        "windows-x64": "Windows 11 (Intel / AMD 64ビット)",
        "macos-arm64": "macOS (Apple Silicon)",
        "linux-x64": "Linux (Intel / AMD 64ビット)",
    }

    pkg_dir = Path(args.pkg_dir)
    pkg_dir.mkdir(parents=True, exist_ok=True)
    data_dir = pkg_dir / "data"
    data_dir.mkdir(parents=True, exist_ok=True)

    startup_name, startup_bytes = render_startup_script(args.os_id, args.version, args.commit)
    startup_path = pkg_dir / startup_name
    startup_path.write_bytes(startup_bytes)
    if args.os_id != "windows-x64":
        startup_path.chmod(0o755)

    sections = build_sections(args.version, args.protocol, os_labels[args.os_id], startup_name)
    (pkg_dir / "README_ja.md").write_text(
        render_markdown(args.version, args.protocol, os_labels[args.os_id], startup_name, sections),
        encoding="utf-8",
    )
    (pkg_dir / "はじめに.html").write_text(
        render_html(args.version, args.protocol, os_labels[args.os_id], startup_name, sections),
        encoding="utf-8",
    )
    (pkg_dir / "NOTICE_ja.md").write_text(render_notice(args.version), encoding="utf-8")

    identity = {
        "packageName": "mc-remote-dotnet-sandbox-LAN",
        "version": args.version,
        "protocol": args.protocol,
        "osTarget": args.os_id,
        "rid": args.rid,
        "httpPort": 8701,
        "tcpPort": 25585,
        "sourceCommit": args.commit,
        "buildDate": args.build_date,
        "webglDataSha256": args.webgl_data_sha256,
    }
    (data_dir / "identity.json").write_text(
        json.dumps(identity, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
