# .NET箱庭 と本物の Minecraft の違い（2400.3.0 / protocol 24.1.0）

本書は、マイクラリモコン（`mc-remote`）の **世界（箱庭）サーバー側** である **`.NET箱庭`（`Code2Create.UnitySandbox.World` / `Code2Create.UnitySandbox.Server`）** について、McRemote を導入した本物の Minecraft（Paper）サーバーと何が同じで何が違うかを整理する文書です。

> 本書は `.NET箱庭` サーバーと `/ws/sync` が提供する世界の前提のみを扱います。ブラウザ上で動く参加アプリ（`Unity Webアプリ` や将来の `Bevy Webアプリ`）固有の画面操作・カメラ・UI 仕様は扱いません。

---

## 1. 共通の土台（リモコン側から同じに見える部分）

Python（`minecraft-remote-api`）・Scratch（`scratch-editor`）・C#（`minecraft-remote-csharp`）などの **リモコン側クライアント** からは、`.NET箱庭` も Paper + McRemote も同じ手順で接続できます。

- **通信方式とハンドシェイク**: 改行区切り UTF-8 JSON-RPC 2.0 over TCP。`auth.pairBegin` → 6桁コードで `/mcremote pair NNN-NNN` → `auth.pairPoll` → `hello` の流れで接続します（`.NET箱庭` の既定 TCP ポートは `25585`）。
- **プロトコル版・対象 MC 版**: protocol `24.1.0`（同一 major `24` の `24.0.0` クライアントも互換受理）、Minecraft `1.21.11` 準拠。
- **座標系**: 右手系（`+X` 東、`+Y` 上、`+Z` 南 / `-Z` 北）。`build.setOrigin` / `build.setDimension` による相対座標系と区画基準を持ちます。
- **エラー仕様**: `out_of_bounds` / `build_range_exceeded` / `block_count_limit_exceeded` / `work_limit_exceeded` / `player_offline` などの `data.reason` 体系は McRemote と同一契約です。

`hello` で返る世界定数（`world_constants` および `dimension_constants` の8キーの意味と一覧）の正本は [world-constants-facts_ja.md](https://github.com/Naohiro2g/mc-remote-knowledge/blob/main/00-hub/world-constants-facts_ja.md) を参照してください。

---

## 2. サーバー完結の差分（`.NET箱庭` 固有のつくり）

本物の Minecraft サーバーと比較したとき、リモコン（TCP JSON-RPC）側から見える世界・機能の違いは次のとおりです。

| 項目 | 本物の Minecraft（Paper + McRemote） | `.NET箱庭`（`2400.3.0`） |
| --- | --- | --- |
| ワールドの広さ | 無限（既定の world border は広大） | **800×800 固定**（`x/z: -400..399`、`world_border` 中心 `(0, 0)`・大きさ `800.0`） |
| 建築可能高さ（`y`） | Overworld `-64..319`（他次元あり） | `-64..319`（`y_steve: -64..320`） |
| ディメンション | `minecraft:overworld` / `minecraft:the_nether` / `minecraft:the_end` 等 | **`minecraft:overworld` のみ**（他は `unknown_dimension`） |
| `dimension_constants` の特徴 | ディメンションに応じた溶岩海・雲高さ等を含む | `minecraft:overworld` のみ返却。溶岩海・雲は無いため **`y_lava: null`・`y_cloud: null`**（`world_constants` は `{ "y_sea": 62 }` のみ） |
| 初期地形 | バニラのバイオーム地形（または平地プリセット） | **5×5＝25 区画**（外周 `150` ブロック余白を含む `[-400, 399]`、各区画 `[-48..48]` の `y=62` が草、区画間と外周は `y=61..60` の土、`y=59..-64` が石。各区画原点直下の `y % 10 == 0` にイースターエッグ） |
| ブロックカタログ | バニラ全ブロック | **第1弾 39 種**（基本 10 種 + ウール 16 色 + 氷/ガラス/スライム/ハチミツ 6 種 + 建築用レンガ 7 種、`catalog.get` と `catalogHash` で通知）。通り抜け判定（`getHeight`）は `minecraft:air` のみ |
| 物理・ワールドティック | 砂落下・水流・レッドストーン・TNT起爆・昼夜・天候あり | **物理シミュレーションなし**（静止セルモデル）。`tnt` の `unstable` 状態など許容プロパティは保持・返却するが自動変化・爆発はしない |
| 永続化 | チャンクファイルやプレイヤーデータに保存 | トークン・ペアリングはインメモリ保持。世界差分（`regions`）とハッシュ化済み観察者姿勢（`viewerPoses`: `SHA-256("mcr-viewer-v1:" + viewerId)`・最大 64 件 LRU）は、`--profile lan` 既定または `--world-dir` / `UNITY_SANDBOX_WORLD_DIR` 明示指定時に `current.json`（控え `current.prev.json`）へ自動保存（`2026-12-27-05` Slice A）。コンテナ等で無指定時はインメモリ動作（`--no-save` 可） |
| 対応 RPC メソッド | ブロック・プレイヤー・看板・Entity・雷・粒子・音・時間など全対応 | **20 メソッド対応**（`hello`, `auth.*`, `catalog.get`, `events.poll`, `chat.post`, `world.{setBlock,getBlock,setBlocks,getBlocks,getHeight}`, `player.{getPos,setPos,getPose,setPose,getDirection,setDirection}`, `build.{setDimension,setOrigin}`, `connection.flush`）。看板・Entity・雷・粒子・音等は未実装（`method_not_found`） |
| 1回の `setBlocks` 上限 / `buildRange` | Paper 設定（`default_build_blocks` / `work.per_request` 等） | 既定は **`32,768` セル / `buildRange: 1000`**。`.NET箱庭` では起動オプション（`--max-setblocks`, `--build-range`）・環境変数・LANランチャー画面から再起動なしで緩和可能（例: `262,144` / `1,048,576`） |
| 送り元制限と信頼プロキシ | McRemote 側の接続数・rate limit | 既定は同時 TCP `128`（hello 前 `64` / IP 別 `64`）、`auth.pairBegin` は IP 別 `60/分`（グローバル `20/秒`・`180/分`）。LAN モードではさらに緩和。Bridge や逆プロキシ経由の合算を防ぐ `--trusted-proxy-ips` を持つ |
| ブラウザチャットと `player.*` | ゲーム内プレイヤーが必須 | 参加アプリ（`/ws/sync` 接続画面）1台につき独立した `player` UUID を割り当て、未ペアリング画面の通常チャットは他画面へ流さず送信元画面へ `[local]` のみエコー。ペアリング済み画面からの通常チャットのみ全員へ配信し `events.poll` (`chat_posted`) へ記録 |

---

## 3. 参加アプリが追従すべき世界の前提（`/ws/sync`）

`.NET箱庭サーバー` に `/ws/sync` で接続する参加アプリ（Unity Webアプリ、Bevy Webアプリ等）は、サーバーの表現モデルと整合させるため次の前提を共有します。

1. **Minecraft 右手系を基準にする**:
   - サーバーが保持・配信するすべてのブロック座標・原点・プレイヤー位置 (`pos`)・向き (`yaw`, `pitch`) は Minecraft 右手系（`+X` 東、`+Y` 上、`+Z` 南 / `-Z` 北、`yaw = -180` が北、`yaw = -90` が東、`yaw = 0` が南、`yaw = +90` が西）です。
   - 左手系エンジン（Unity 等）で描画する場合は参加アプリ側で Z 反転等の座標変換を完結させ、サーバーとの送受信には右手系をそのまま使います。
2. **初期地形＋差分箱 (`snapshot` / `blockDelta`) の復元**:
   - サーバーは `[-400, 399] × [-64, 319]` の初期地形（`y=62` 各区画草・区画間と外周は土、`y=61..60` 土、`y=59..-64` 石）全体を展開して送りません。
   - `snapshot`（接続時・`resync` 時・世界リセット時）および `blockDelta` では **初期地形から変化した範囲のみが箱 (`bounds.min..max` + `block`)** として届きます。`block_id: "minecraft:air"` は初期地形の掘削および既存ブロックの消去を意味します。
   - 各区画原点直下（`y = -60, -50, ..., 50` かつ区画中心から水平 ±4 以内）が `minecraft:air` で掘削された際、埋め込み済みの 3×3 イースターエッグを表示するかどうかは初期地形ルールに含まれます。
3. **世代 (`worldEpoch`) と順序 (`seq`)・再同期 (`resync`)**:
   - `snapshot` の `worldEpoch` が変わった場合（サーバーの世界リセット）は、保持している非地形ブロックを破棄して初期地形＋新しい `regions` で再構築します。
   - 差分欠落やクライアント側状態の整合を取り直したい場合は `{ "type": "resync", "viewerId": "..." }` を送信し、最新の `snapshot` で丸ごと差し替えます。
4. **`viewerId` の秘匿と `activeStream` の追従**:
   - 参加アプリは自身を識別する `viewerId` をクエリおよび送信メッセージに載せますが、他画面へのブロードキャストに他者の `viewerId` は含まれません。
   - `pairResult` / `streamUpdated` で届いた `activeStream`（`streamId`, `dimension`, `origin`）に従って現在ペアリング中の原点・状態を表示します。
5. **プレイヤー位置・視点の双方向同期 (`playerPose`)**:
   - クライアントからの `{ "type": "playerPose", "viewerId", "poseSeq", "pos", "yaw", "pitch", "flying?" }` と、サーバーからの `player.setPos` / `setPose` / `setDirection`・初期接続／再同期に伴う `{ "type": "playerPose", "poseSeq", ..., "flying?" }` を `poseSeq` で順序付けし、古い報告によるテレポート巻き戻りを防ぎます。
   - クライアント側の移動境界もサーバーと揃え、水平 `[-400, 400)` の範囲制限と極端な落下（例: `Y <= -100`）からのリスポーンを整合させます。
