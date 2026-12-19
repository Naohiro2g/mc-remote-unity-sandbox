# mc-remote-unity-sandbox

[マイクラリモコン](https://mc-remote.com/)（Minecraft Remote / mc-remote）のための、マイクラ本体不要で動かせる **「.NET箱庭（.NET箱庭サーバー）」** とブラウザで開く **「Unity Webアプリ」** です。Minecraft 本体を導入しなくても、Scratch や Python で書いたコードを同じリモコンの仕組みで動かして、3D空間の建築や探索を試せます。

🏠 **公式サイト**: [mc-remote.com](https://mc-remote.com/)

> [!NOTE]
> **🌐 言語方針について / Language Policy**\
> 本リポジトリは、一次情報（SSOT）の鮮度と正確性を保つため、日本語を正本として記述しています。多言語参加やIssue/PRの利用方針については [主要言語についての方針転換 / Language Policy](https://github.com/Naohiro2g/mc-remote-knowledge/blob/main/LANGUAGE_POLICY.md) をご覧ください。\
> *This repository is maintained in Japanese as its primary Single Source of Truth (SSOT). Multi-language contributions are welcome. Please see our [Language Policy](https://github.com/Naohiro2g/mc-remote-knowledge/blob/main/LANGUAGE_POLICY.md).*

---

## マイクラと並ぶ、もうひとつの「世界」

マイクラリモコンは、コーディング「で」世界を動かしながら「学び方を学ぶ」ためのオープンソースのツール群です。

[minecraft-remote-api](https://github.com/Naohiro2g/minecraft-remote-api)（Python）・[minecraft-remote-csharp](https://github.com/Naohiro2g/minecraft-remote-csharp)（C#）・[scratch-editor](https://github.com/Naohiro2g/scratch-editor)（Scratch）などが命令を送る **「リモコン」側** であるのに対し、本リポジトリは [McRemote](https://github.com/Naohiro2g/McRemote) を導入したマインクラフトサーバーと対等に並ぶ、**命令を受け取って3D空間を管理する「.NET箱庭サーバー」** と **3D空間を表示・操作する参加アプリ「Unity Webアプリ」** を提供します。

![マイクラリモコンにおける2つの世界：MinecraftとUnity箱庭](docs/diagrams/mc-remote-parallel-worlds.svg)

どちらの「世界」に対しても、リモコン側のコードや `/mcremote pair NNN-NNN` によるペアリング手順は共通です。

| 比べるところ | マインクラフトの世界（[McRemote](https://github.com/Naohiro2g/McRemote) + Paper） | .NET箱庭 ＋ Unity Webアプリ（本リポジトリ） |
| --- | --- | --- |
| 画面を見る環境 | Minecraft アプリ（Java版 / 統合版） | ブラウザで URL を開くだけ（Unity Webアプリ） |
| 世界のつくり | 広大なマイクラ本来のワールド | 5×5＝25区画（800×800・39ブロック）・輪郭付きブロックで数えやすい共有空間 |
| 既定 TCP ポート | `25575` | `25585`（同じ PC で同時起動・切り替え可能） |
| 認証（ペアリング） | ゲーム内チャットで `/mcremote pair NNN-NNN` | Unity Webアプリ左下のチャットで `/mcremote pair NNN-NNN` |

### .NET箱庭 と Unity Webアプリ の役割分担

![Unity公開共有箱庭の接続図](docs/diagrams/unity-shared-sandbox-connections.svg)

`.NET箱庭サーバー` がブロックの状態（第1弾39種）と認証・範囲検査をまとめて管理し、各参加者のブラウザ上で動く `Unity Webアプリ` が `/ws/sync` でリアルタイムに3D表示を同期します。

---

## 配布版（.NET箱庭 LAN セット）でそのまま試す

GitHub Release で配布する **`.NET箱庭 LAN`**（Windows / macOS Apple Silicon / Linux 対応の3 OS ZIP）を使うと、.NET SDK や Unity・Docker を入れずに 1クリック／1コマンドで試せます。

- **標準の置き場所**: `HOME/mc-remote/tools/mc-remote-dotnet-sandbox-LAN/<version>/`（`HOME/mc-remote/tools/mc-remote-scratch-LAN/` と並ぶ形）
- **ポート**: HTTP / ランチャー `8701`、リモコン TCP `25585`
- **ランチャー画面 (`http://127.0.0.1:8701/launcher`)**: 既定は `127.0.0.1` のみで待ち受け、必要なときだけ「LANに公開 (0.0.0.0)」へ切り替えられます（オフライン QR コード生成・ワールドリセット・1回の `setBlocks` 上限切替に対応）。

---

## リポジトリから手元で動かしてみる（最短手順）

前提: [.NET 9 SDK](https://dotnet.microsoft.com/) がインストールされていること。Unity Webアプリ（`unity/Builds/WebGL`）の書き出しには Unity Editor **6000.6.8f1** を使います（手順は下の「開発・ビルドの構成」を参照）。

### Step 1: .NET箱庭サーバーを起動する

```bash
dotnet run --project server/src/Code2Create.UnitySandbox.Server -- \
  --url http://127.0.0.1:5080 \
  --web-root unity/Builds/WebGL \
  --tcp-host 127.0.0.1 \
  --tcp-port 25585
```

（LANランチャー付きで試す場合は `--profile lan --http-port 8701 --tcp-port 25585 --open-browser` を指定します。）

### Step 2: ブラウザで Unity Webアプリを開く

ブラウザで `http://127.0.0.1:5080/`（LANプロファイル時は `http://127.0.0.1:8701/`）を開きます。

- `WASD` / 矢印キーで移動、3D画面をクリックしてマウスで見回し（`Esc` で解放）
- `Space` 2回押しで飛行（`Shift` 2回押しで解除）、`Q` 2回押しで左上の座標HUD（`[脚]` / `[照準]`）を切り替え
- 右下の 5×5 ボタンで区画 `0..24` へワープできます

### Step 3: Python や Scratch から接続してペアリングする

[minecraft-remote-api](https://github.com/Naohiro2g/minecraft-remote-api) などの接続先ポートを `25585` に指定して実行します。

```python
from mc_remote import Minecraft

# .NET箱庭サーバー（既定ポート 25585）に接続
mc = Minecraft.create(address="localhost", port=25585)

# 既定原点は区画24 (200, 0, 200)。例えば区画18の原点 (100, 0, 100) に基準を合わせることもできます
mc.setBuildOrigin(100, 0, 100)
mc.postToChat("Hello, .NET Sandbox!")
mc.setBlock(0, 63, 0, "gold_block")
```

ターミナルや Scratch に表示される `/mcremote pair NNN-NNN` を、Unity Webアプリ左下のチャット欄（`T` または `Enter` で開く）へ入力して送信すると認証が完了し、区画18の原点に金ブロックが現れます。

---

## 開発・ビルドの構成

| 置き場所 | 内容 |
| --- | --- |
| `server/` | 純粋 C# 世界モデル（`Code2Create.UnitySandbox.World`）、`.NET箱庭サーバー`（`Code2Create.UnitySandbox.Server`）、テスト（`Code2Create.UnitySandbox.Tests`） |
| `unity/` | `Unity Webアプリ` 用プロジェクト（Unity **6000.6.8f1**、Built-in Render Pipeline / Input Manager） |
| `scripts/` | Unity プロジェクト準備（`prepare-project.sh`）、コンテナビルド（`build-container.sh`）、3 OS `.NET箱庭 LAN` ZIP 生成（`build-lan-packages.sh`） |
| `docs/` | `.NET箱庭` 仕様比較（[dotnet-sandbox-vs-minecraft_ja.md](docs/dotnet-sandbox-vs-minecraft_ja.md)）、表示同期設計、ローカルデモ手順、図 |
| `Dockerfile` / `VERSION` | サーバーと WebGL 成果物をまとめるコンテナ定義とバージョン単一ソース |

### よく使うコマンド

- **サーバーテストの実行**:
  ```bash
  dotnet test server/Code2Create.UnitySandbox.sln
  ```
- **Unity プロジェクトの準備（Linux / macOS）**:
  ```bash
  bash scripts/prepare-project.sh /path/to/Unity/Editor/Unity
  ```
- **3 OS `.NET箱庭 LAN` パッケージ生成（`.local/lan-packages/<VERSION>/`）**:
  ```bash
  BUILD_WEBGL=1 ./scripts/build-lan-packages.sh
  ```
- **WebGL ビルドとコンテナイメージ生成**:
  ```bash
  ./scripts/build-container.sh
  ```
  WebGL ビルドを手元で行い、コンテナイメージのビルドだけ別ホストの Docker Engine へ委譲する場合は次のように実行します。
  ```bash
  DOCKER_HOST=ssh://<build-host> SKIP_WEBGL_BUILD=1 ./scripts/build-container.sh
  ```

---

## 関連ドキュメントと素材について

- [.NET箱庭 と本物の Minecraft の違い](docs/dotnet-sandbox-vs-minecraft_ja.md)：サーバー完結の差分と参加アプリ向け `/ws/sync` の世界前提（軸A）。
- [表示同期とローカルWebビルド設計](docs/unity-sandbox-display-sync_ja.md)：`/ws/sync` の同期設計、制限設定、テスト手順。
- [Unityのローカル建築デモ](docs/local-demo_ja.md)：Unity Editor での準備、操作一覧、検証方法。
- [観察メモ](docs/observations_ja.md)：試用条件・結果・残る確認事項。
- [ナレッジのUnityスポーク](https://github.com/Naohiro2g/mc-remote-knowledge/blob/main/19-unity/README_ja.md)：プロジェクト全体での位置づけと開発方針。

素材は自作の材質とコードで生成する境界線、および `SIL Open Font License 1.1` に基づく Noto Sans CJK JP サブセットフォント（`unity/Assets/LocalSandboxDemo/Resources/Fonts/`）を使用しています。Minecraft（Mojang）のテクスチャ・モデル・音声等の素材は同梱していません。
