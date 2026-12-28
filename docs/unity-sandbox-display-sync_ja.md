# .NET箱庭・Unity Webアプリ：表示同期とローカルWebビルド設計

> 参照ナレッジコミット: `f45075c869e0d9d34d2f5717d11537cf6c67c7fb` (`2026-11-14-01` .. `2026-12-27-05` 反映)\
> 確認Unity版: `6000.6.8f1 (237b6593792b)` (Built-in Render Pipeline, WebGL)

## 1. 構成と責務の分離

1. **`server/src/Code2Create.UnitySandbox.World` (`netstandard2.1`)**
   - `UnityEngine` に依存しない純粋 C# の世界モデル（`SandboxWorld`, `InitialTerrain`, `SandboxBlockRegistry`, `SandboxDimensionResolver`, `SandboxWireNumbers`, `SandboxDirectionUnit`, `SandboxEventRing`, `WorldBox`, `SandboxProtocolError`, `SandboxJsonRpcDispatcher`）。
   - Minecraft `1.21.11` 準拠の範囲（`y: -64..319`, `x/z: -400..399`＝`800×800`、`5×5` 区画 `[-250, 250)`＋外周 `150` ブロック、`y_sea = 62`, 足元 `y = 63`）、初期地形（全 `25` 区画 `[-48..48]` の `y=62` 草・区画間および外周 `150` は `y=62` 空気、`y=61..60` 土、`y=59..-64` 石＋各区画原点下の `y % 10 == 0` イースターエッグ）、第 1 弾 `39` ブロック（基本 10＋ウール 16 色＋遮光ガラス/氷 3/スライム/ハチミツ 6＋建築用レンガ 7 種、passable は `minecraft:air` のみ）と状態解決・カタログ生成（`catalog.get`）、次元解決（`minecraft:overworld` のみ）、`events.poll`（接続 epoch ごとの有限 event ring で `chat_posted` を保持）、`build.setDimension`/`build.setOrigin`、`connection.flush`、世界外エラー `out_of_bounds`（`code: -32000`, `data.bounds`（`y_min`, `y_max`, `world_border`）, `data.violating` `{x, y, z}`）、`world.getBlocks` 軸・件数上限 `work_limit_exceeded`（各軸 `<= 10`・総数 `<= 1,000`）、および `world.setBlocks` 体積上限 `block_count_limit_exceeded`（`code: -32000`, `data.limit: 32768`, `data.requested`）を提供する。
2. **`server/src/Code2Create.UnitySandbox.Server` (`net9.0`)**
   - `Unity Webアプリ` の静的配信（`--web-root`）、`/ws/sync` の表示同期 WebSocket サーバー（`DisplaySyncHub`, `ViewerBindingAndPairing`）、改行区切り JSON-RPC 2.0 の TCP リスナー（`TcpJsonRpcServer`, `SandboxRpcSession`、CLI 既定 `--tcp-port 25585`）、および `--profile lan` 時のローカルランチャー（`/launcher`, `/api/launcher/*`）を統合する。
3. **`unity/` (`6000.6.8f1`)**
   - `Unity Webアプリ`（WebGL／ローカル両対応の描画・歩行・操作クライアント: `LocalSandboxDemo`, `DemoCoordinates`, `DemoBlocks`, `DemoPalette`, `DemoLocalization`, `LocalSandboxWalker`, `SandboxSyncClient`, `SandboxWebSocket.jslib`）。`DemoCoordinates` が Minecraft 右手系（`+X` 東・`+Y` 上・`+Z` 南 / `-Z` 北）を Unity 左手系へ Z 反転（`u = (mc.x, mc.y, -mc.z)`）し、初期カメラは区画 18（原点 `(100, 0, 100)`）南側から北向き（`yaw = -180`）で開始する（`2026-11-20-01`）。第 1 弾 38 非空気ブロック（レンガ 7 種の自作コード生成柄・ウール織り目・透明/半透明・枠表現）、`DemoBlocks` の `16×16×16` チャンク差分結合（逐次 `setBlock` でも再同期同等の少数箱に結合）、`16m` 照準距離制限 HUD（外れ `[-]`・未ペアリング `[ - - - ]`）・ヘアライン縁取り、XZ 端の動けない壁（`[-399.7, 399.7]`）および `Y <= -100` 落下時の初期位置北向きリスポーンを備える。wire 値・カタログ・20 RPC メソッドは McRemote と同一契約を維持する。

## 2. TCP JSON-RPC 2.0 受付契約（順番 4、`2026-11-14-01` 〜 `2026-12-14-01` 準拠）

Bridge 経由の Scratch および一般の McRemote クライアント向けに、McRemote と同じ改行区切り JSON-RPC 2.0 を TCP で受け付ける。

- **起動オプション**：`--url`（既定 `http://127.0.0.1:5080`）、`--web-root`（WebGL ビルド出力先。省略時は `wwwroot/`、なければ `../webapps/unity-app/`）、`--tcp-host`（既定 `127.0.0.1`）、`--tcp-port`（既定 `25585`）、`--server-version`（省略時は `VERSION` 等から自動解決）、`--trusted-proxy-ips`（環境変数 `UNITY_SANDBOX_TRUSTED_PROXY_IPS`）、`--max-setblocks`（環境変数 `UNITY_SANDBOX_MAX_SETBLOCKS`）、`--build-range`（環境変数 `UNITY_SANDBOX_BUILD_RANGE`）、`--world-dir`（環境変数 `UNITY_SANDBOX_WORLD_DIR`）、`--no-save`（環境変数 `UNITY_SANDBOX_NO_SAVE=1`）、および LAN セット用 `--profile lan`（`--http-port` 既定 `8701`、`--settings`, `--open-browser`, `--pause-on-error`；パッケージ内は `data/server/` と `data/webapps/unity-app/` に分離し、明示 `--settings` 省略時は親フォルダー名 `mc-remote-dotnet-sandbox-LAN` または既存 `../settings.json` ありなら `../settings.json`［未作成時に兄弟旧 `<version>/settings.json` があれば初回引き継ぎ］、非該当時は `./settings.json` へフォールバック。`LanOpen` は非永続化で毎回 `127.0.0.1` 起動、`2026-12-27-02`）。`/healthz` は `status`, `version`, `protocol`, `worldEpoch`, `seq`, `connections`, `tcpPort` を返す。
- **pre-hello ゲート**：`hello` 完了前は `hello` と `auth.*`（`auth.pairBegin`, `auth.pairPoll`）のみ許可し、その他のメソッドには `expected_hello`（`code: -32000`）を返して TCP 接続を閉じる。
- **ペアリングと `viewerId` 紐付け**：
  - `auth.pairBegin` は `pairing_id` と 6 桁 ASCII の `pair_code`（有効期間 `120` 秒）を発行する。
  - `Unity Webアプリ` 側が `/ws/sync` 上で `/mcremote pair NNN-NNN` を承認すると、その画面の `viewerId` に紐づく `streamId` と別 UUID（`player`）に対し Bearer token（`mcrs_...` / `mcrl_...`）が発行される。
  - `auth.pairPoll` は `pairing_id` で相関するため TCP 接続を跨いでも動作し（Bridge の ~10 秒切断・別 TCP 接続に対応）、`ok` を返した後に当該 `pairing_id` を削除する（以降の再ポーリングは `pair_not_found`）。
  - トークン・`viewerId` ⇔ `streamId` 紐付けはすべてインメモリのみに保持し、**サーバープロセス再起動時は破棄**されて再起動前のトークンは `token_not_found`（`-32000`）で拒否される（`2026-11-15-06`）。世界データ（初期地形差分 `regions`）およびハッシュ化済み観察者姿勢 `viewerPoses`（`SHA-256("mcr-viewer-v1:" + viewerId)` 鍵・最大 64 件 LRU）は、`2026-12-27-05` の 3 段解決（①明示 `--world-dir` / `UNITY_SANDBOX_WORLD_DIR`、`--no-save` 無効化、非 root Docker 等は明示指定時のみ有効 ②LAN 既定で親フォルダー名 `mc-remote-dotnet-sandbox-LAN` ガード下の上流 `mc-remote/worlds/dotnet-sandbox/` または `../worlds/dotnet-sandbox/` ③`./world/` フォールバック）で有効なときのみ `current.json` / `current.prev.json` へ非圧縮 UTF-8 JSON 保存される。世界リセット（`world.Reset()`）は地形を初期化して `worldEpoch` を進めるが token と紐付けは維持し、稼働中の観察者を強制テレポートしない。
- **`hello` 応答**：`protocol` は `WorldConstants.ProtocolVersion`（`2400.3.0` では `"24.1.0"`。同一 major `24` の `"24.0.0"` クライアントも互換受理、不一致時は `protocol_mismatch`）、`mc_version: "1.21.11"`、`supported_mc_versions: ["1.21.11"]`、`server: { "name": "mc-remote-unity-sandbox", "version": "<VERSION単一ソース>" }`（`2026-11-14-03`・`2026-11-15-04` 準拠の object 形）、`dimension: "minecraft:overworld"`、既定 `origin: [200, 0, 200]`（`2026-12-01-03`、5×5 区画の区画 24＝最南東角）、`world_constants: { "y_sea": 62 }`、`dimension_constants: { "minecraft:overworld": { "y_min": -64, "y_max": 319, "y_steve_min": -64, "y_steve_max": 320, "y_ground": 63, "y_sea": 62, "y_lava": null, "y_cloud": null } }`（`2026-12-09-04`）、`permissions: { "online": true, "offline": true, "buildRange": 1000 }`、`player`（`viewerId` とは別の UUID）、`catalogHash` を返す。
- **対応メソッド**：`hello`, `auth.pairBegin`, `auth.pairPoll`, `catalog.get`, `events.poll`（ペアリング済み画面の通常チャットを `chat_posted` として配送。`/` 開始コマンド・`chat.post`・未ペアリング画面チャットは除外）, `chat.post`, `world.setBlock`, `world.getBlock`, `world.setBlocks`（FAST notification 含む／既定 `32,768` 超過時は `block_count_limit_exceeded`、`--max-setblocks` や `/launcher` で緩和可能）, `world.getBlocks`（`x/y/z` 昇順・軸長 `<= 10`・最大 `1,000` セル超過で世界境界前に `work_limit_exceeded`）, `world.getHeight`（任意 `max_y` 対応・`minecraft:air` のみ passable・未検出時は `height_not_found`・水平範囲外は `out_of_bounds`）, `player.getPos`, `player.setPos`, `player.getPose`, `player.setPose`, `player.getDirection`, `player.setDirection`（ペアリング済み画面の一人称歩行者 `viewerId` を対象とし、接続中の `/ws/sync` が無ければ `player_offline`、水平 `[-400, 400)` または高さ `[-64, 320]` の範囲外への設定は副作用前に `out_of_bounds`、ゼロベクトルは `zero_direction`）, `build.setDimension`, `build.setOrigin`, `connection.flush`。未対応メソッドには `method_not_found`（`-32601`）を返す。

## 3. WebSocket 表示同期プロトコル（`/ws/sync`）

1メッセージ＝1 JSON テキストフレームで送受信する。`wireScopeId` は持たず、`viewerId` は外部ブロードキャストへ含めない。

| 向き | `type` | 主なフィールド | 説明 |
| --- | --- | --- | --- |
| S → C | `snapshot` | `worldEpoch`, `seq`, `worldConstants`, `regions[]`, `activeStream` | 初回接続・再接続・`resync`・世界リセット時に送信。結合された差分箱（`bounds` + `block`）のみを送り、初期地形全体は展開しない。 |
| S → C | `blockDelta` | `worldEpoch`, `seq`, `streamId`, `bounds` (`min`/`max`), `block` | `setBlock`（1×1×1）および `setBlocks`（範囲箱のまま展開しない）を順番通り通知。 |
| S → C | `chat` | `worldEpoch`, `seq`, `streamId`, `message` | `chat.post` や通常ブラウザチャット等の通知。 |
| S → C | `streamUpdated` | `activeStream` (`streamId`, `dimension`, `origin`) | ペアリング確定後、または原点変更時に該当 `viewerId` の画面へ送信。 |
| S → C | `pairResult` | `approved`, `pairCode`, `reason`, `remainingAttempts`, `activeStream` | ペアリングコード検証結果（成功／期限切れ／一致せず／レート制限）。 |
| S → C | `playerPose` | `poseSeq`, `hasPos`, `pos`, `hasRotation`, `yaw`, `pitch`, `flying?` | `player.setPos`/`setPose`/`setDirection` および初期接続・再接続・`resync` 時の位置・視線・（任意）飛行状態同期を該当 `viewerId` の画面のみへ送信（`viewerId` 非露出）。 |
| C → S | `resync` | `viewerId` | 現在時点の `snapshot` 再送を要求。 |
| C → S | `approvePair` | `viewerId`, `pairCode` | `NNN-NNN` コード承認を要求。 |
| C → S | `chat` | `viewerId`, `message` | `/mcremote pair NNN-NNN` は `approvePair` と同じ検証・レート制限を通す。通常テキストは **ペアリング済み画面** からのみ全員ブロードキャストとアクティブセッションへの `chat_posted` 捕捉を行い、**未ペアリング画面** からは他画面へ流さず送信元画面へ `streamId: "local"` でエコーのみ返す。 |
| C → S | `playerPose` | `viewerId`, `poseSeq`, `pos` (`[x,y,z]`), `yaw`, `pitch`, `flying?` | Unity Web の一人称歩行者位置・視線・（任意）飛行状態をサーバーへ報告（`BuildPlayerPoseJson` により有効 JSON として直列化）。サーバー発行 `poseSeq` より古い報告は無視してテレポート巻き戻りを防ぐ。 |

## 4. 設計上の3つの論点に対する方針（`unity-first-slice-followup_ja.md` 対応）

### (1) `snapshot` の扱いと配置上限を設けない理由

- **質問**：`snapshot` が大きくなりすぎないための上限をどうするか？ 配置回数の上限は設けるか？
- **決定と実装**：
  - ワールド全体の配置回数や変更セル数に人工的な上限は設けず、**「置ける操作を上限で弾かない」**方針を採る（単発 `setBlocks` の1回体積上限は保護のため `32,768` セル＝`block_count_limit_exceeded`）。
  - 代わりに、`SandboxWorld` は `16×16×16` チャンク内の変更セルを `InitialTerrain` との差分として保持し、`GetSnapshot()` で同一ブロック種の連続箱領域（`WorldBoxChange`）へ 3 次元貪欲結合して送信する。`setBlocks` で大きな箱を置いた場合も、最小の箱数に圧縮して1メッセージ（またはチャンク分割された小数箱）で送る。
  - クライアント側（`DemoBlocks`）も同様に非地形ブロックを `16×16×16` チャンク単位の疎配列へ格納し、1フレーム内の差分適用をまとめて同種隣接ブロックへ 3 次元貪欲結合するため、`setBlocks` の大箱だけでなく逐次 `setBlock` 2万回でも再同期同等（1チャンク＝少数箱）で描画できる。

### (2) ブラウザの画面識別子（`viewerId`）と `hello.player` の UUID

- **決定と実装（`2026-11-14-01` 反映）**：
  - ブラウザ側の `SandboxWebSocket.jslib` は `window.crypto.getRandomValues` で 128bit 乱数（`v_` + 32 hex 文字）を生成し、`localStorage`（キー：`mc_remote_unity_viewer_id_v1`）に永続化する。
  - `viewerId` は `/ws/sync?viewerId=...` およびクライアント発メッセージにのみ乗せ、**サーバーから他者へブロードキャストする `blockDelta` / `chat` や JSON-RPC 応答へは一切含めない**。
  - `InMemoryViewerStreamBindingStore.GetOrCreatePlayerUuid(viewerId)` は、各 `viewerId` に対して完全に別の UUID v4 を発行・保持し、後続チケット（順番4）の `hello.player` に使う。
  - 世界のリセット（`world.Reset()`）は `worldEpoch` を進め地形を戻すが、**`viewerId` ⇔ `streamId` の結び付きおよび token は消さない**。

### (3) ペアリング試行回数のレート制限

- **決定と実装**：
  - 6桁コード（`NNN-NNN`）の総当たりを防ぐため、`PairingRateLimiter` により **接続（WebSocket）および `viewerId` ごとに 60 秒間で最大 5 回までの失敗** に制限し、超過時は `pairResult` で `reason: "rate_limited"` を返す。成功した承認は失敗回数へ加算しない。

## 5. 同梱日本語フォントの出どころと記録

- **収録ファイル**: `unity/Assets/LocalSandboxDemo/Resources/Fonts/NotoSansJP-Subset.ttf`
- **サイズ**: `11,128,896` bytes
- **ライセンス**: `SIL Open Font License 1.1`（全文を `unity/Assets/LocalSandboxDemo/Resources/Fonts/LICENSE_NotoSansCJK.txt` に同梱、`14,712` bytes）
- **生成元**: Linux パッケージ `fonts-noto-cjk` の `/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc` (`font-number=5`、`Noto Sans Mono CJK JP`) から、`pyftsubset` により ASCII・ひらがな・カタカナ・約物・罫線・記号・常用／JIS第一水準等の日本語範囲（`U+0020-007E, U+00A0-00FF, U+2010-203B, U+2190-2199, U+2500-25FF, U+3000-303F, U+3040-309F, U+30A0-30FF, U+31F0-31FF, U+4E00-9FFF, U+FF00-FFEF`）を抽出して等幅表示対応・軽量化。

## 6. バージョン単一ソース（`VERSION`）とコンテナイメージ

- **バージョン管理（`2026-11-15-04`, `2026-11-17-01`, `2026-11-19-01`, `2026-11-19-02`）**: リポジトリ直下の `VERSION`（LTS 系列 `2321.2.0`／最新版 `2400.0.0rc1` 等）を単一ソースとし、サーバーの `hello.server.version` / `/healthz`、Unity WebGL ビルド時の `PlayerSettings.bundleVersion`（`DemoEditor.BuildWebGL`）、コンテナの OCI ラベル（`org.opencontainers.image.version`）へ伝搬する。
- **コンテナ構成（`2026-11-15-05`, `2026-11-17-02`, `2026-11-17-03`）**: `Dockerfile` は `.NET` サーバーの `Release` publish 出力、WebGL 静的成果物（`/app/wwwroot`）、`/app/LICENSE`、および `THIRD-PARTY-NOTICES.txt`（`/app/THIRD-PARTY-NOTICES.txt` と配信ルート `/app/wwwroot/THIRD-PARTY-NOTICES.txt`）を単一ランタイムコンテナへ同梱し、`USER $APP_UID`（UID `1654`、非 root ユーザー）で実行する。OCI ラベル `org.opencontainers.image.licenses` は `2026-11-17-03` に基づき `"MIT"` とし、第三者の権利表示・SIL OFL 1.1 全文は `THIRD-PARTY-NOTICES.txt` へ収録する。
  - **公開ポート**: `8080/tcp`（HTTP WebGL + `/ws/sync` + `/healthz`）、`25585/tcp`（TCP JSON-RPC 2.0）。
  - **ボリューム**: 標準サーバー／非 root Docker は既定インメモリ（`2026-11-15-06`）。世界データを永続化する運用では、`--world-dir <path>` または `UNITY_SANDBOX_WORLD_DIR` を指定して書き込み可能ディレクトリをマウントする（`2026-12-27-05`）。
  - **候補タグ運用（`2026-11-17-02`）**: `scripts/build-container.sh` は `VERSION` を確定した GitHub コミットから `ghcr.io/naohiro2g/mc-remote-unity-sandbox:candidate-<7桁>` としてビルドし、凍結前公開タグでの GHCR 照合後に同一ダイジェストへ `v2321.2.0` を付与する（通常のローカル `build-container.sh` 自体は自動 `push` を行わない）。

## 7. 外部 TCP 開放に伴うサーバー資源制限（`2026-11-20-04`, McRemote `2026-10-07-02` 準拠）

公開 VPS で `.NET箱庭` の TCP ポートを外へ開けるにあたり、McRemote 方針（認証前の資源制限・1行サイズ超過は新しいエラー reason を増やさず接続を閉じるのみ）と接続生存確認方針（`2026-11-13-02`）に揃え、`SandboxConnectionLimits` により以下を既定適用する（LAN プロファイル `--profile lan` では教室向けに `256/128/128` へさらに緩和）。

- **TCP 同時接続数**: 全体最大 `128`、hello 完了前最大 `64`（`hello` 成功で hello 済み枠へ昇格）、送り元 IP 別最大 `64`（IPv4 射影 IPv6 は IPv4 へ正規化）。超過接続は即座に TCP を閉じる。`--trusted-proxy-ips`（環境変数 `UNITY_SANDBOX_TRUSTED_PROXY_IPS`）に指定した中継プロキシ（ローカル Bridge やリバースプロキシ等）は IP 別上限から除外し、全体上限 `128`・hello 前 `64` で保護する。
- **hello 前の待機時間と hello 後の生存確認**: hello 前の無通信上限 `30` 秒（1行完了まで）・接続からの合計期限 `180` 秒（超過時は pending pairing を消さず TCP のみ切断し別接続からの継続を許容）。hello 後は無通信切断を行わず、TCP keepalive（idle `60` 秒・interval `30` 秒・retry `8` 回、無応答約 `5` 分回収）を有効化する。
- **`auth.pairBegin` と承認待ち `pair_code`**: `PairBeginRateLimiter` により送り元 IP 別 `60` 回/`60` 秒・全体 `20` 回/`1` 秒かつ `180` 回/`60` 秒（超過時は応答なしで TCP 切断。`TrustedProxyIps` 指定元は IP 別上限を免除し全体上限で保護）。未承認アクティブ `pair_code` 上限は `128` 件、期限切れ（`120` 秒）後 `+60` 秒猶予（この間は `auth.pairPoll` へ `pair_expired` を維持）を過ぎた未 poll レコードは `byId` から自動削除し、ハード総数上限 `256` 件到達時は期限切れの古い順から退去（すべて有効期間内なら拒否切断）とする。
- **フレームサイズ上限**: TCP 1 行最大 `65,536` bytes（`64 KiB`、`\n` 待機中に超過時点で読み込みを打ち切り即 TCP 切断。hello 前後共通）。Unity Web `/ws/sync` の受信 1 メッセージ最大 `65,536` bytes（`64 KiB`、超過時は `1009 MessageTooBig` で切断）。
