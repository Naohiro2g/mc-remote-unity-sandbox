using System.Net;

namespace Code2Create.UnitySandbox.Server.Lan
{
    internal static class LanLauncherPage
    {
        public static string RenderHtml(string serverVersion, string protocolVersion, int httpPort, int tcpPort)
        {
            string ver = WebUtility.HtmlEncode(serverVersion);
            string proto = WebUtility.HtmlEncode(protocolVersion);

            return $$"""
<!DOCTYPE html>
<html lang="ja">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>.NET箱庭サーバー ＋ Unity Webアプリ（LANセット）</title>
  <link rel="icon" href="/launcher/favicon.svg" type="image/svg+xml" />
  <link rel="icon" href="/launcher/favicon.ico" sizes="32x32" />
  <link rel="apple-touch-icon" href="/launcher/apple-touch-icon.png" sizes="180x180" />
  <style>
    :root {
      --bg: #f4f7fb;
      --card: #ffffff;
      --border: #dbe4f0;
      --text: #162235;
      --muted: #52627a;
      --accent: #0f62fe;
      --accent-hover: #0353e9;
      --ok: #137333;
      --ok-bg: #e6f4ea;
      --warn: #b06000;
      --warn-bg: #fef7e0;
      --danger: #c5221f;
      --danger-bg: #fce8e6;
      --mono: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, "Liberation Mono", monospace;
    }
    * { box-sizing: border-box; }
    body {
      margin: 0;
      font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", "Hiragino Sans", "Yu Gothic UI", "Noto Sans JP", sans-serif;
      background: var(--bg);
      color: var(--text);
      line-height: 1.55;
    }
    .wrap {
      max-width: 920px;
      margin: 0 auto;
      padding: 20px 16px 40px;
    }
    header {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: center;
      gap: 12px;
      margin-bottom: 18px;
    }
    h1 {
      font-size: 1.35rem;
      margin: 0;
    }
    .meta {
      font-size: 0.85rem;
      color: var(--muted);
    }
    .badge {
      display: inline-block;
      padding: 4px 10px;
      border-radius: 999px;
      font-size: 0.82rem;
      font-weight: 700;
    }
    .badge-local { background: #e8eef7; color: #243b5a; }
    .badge-lan { background: var(--ok-bg); color: var(--ok); }
    .badge-stopped { background: var(--danger-bg); color: var(--danger); }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(300px, 1fr));
      gap: 16px;
    }
    .card {
      background: var(--card);
      border: 1px solid var(--border);
      border-radius: 12px;
      padding: 18px;
      box-shadow: 0 2px 6px rgba(15, 34, 66, 0.04);
    }
    .card h2 {
      margin: 0 0 10px;
      font-size: 1.08rem;
    }
    .muted {
      color: var(--muted);
      font-size: 0.9rem;
    }
    .btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      gap: 6px;
      border: 1px solid var(--border);
      background: #fff;
      color: var(--text);
      border-radius: 8px;
      padding: 10px 14px;
      font-size: 0.95rem;
      font-weight: 700;
      cursor: pointer;
      text-decoration: none;
    }
    .btn:hover:not(:disabled) { background: #f0f4fa; }
    .btn:disabled { opacity: 0.55; cursor: not-allowed; }
    .btn-primary {
      background: var(--accent);
      border-color: var(--accent);
      color: #fff;
    }
    .btn-primary:hover:not(:disabled) { background: var(--accent-hover); }
    .btn-warn {
      border-color: #f2c97d;
      background: var(--warn-bg);
      color: #7a4100;
    }
    .btn-danger {
      border-color: #f3b8b5;
      background: var(--danger-bg);
      color: var(--danger);
    }
    .kv {
      background: #f8fafc;
      border: 1px solid var(--border);
      border-radius: 8px;
      padding: 10px 12px;
      margin: 10px 0;
    }
    .kv-label {
      font-size: 0.8rem;
      color: var(--muted);
      margin-bottom: 2px;
    }
    .kv-row {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 8px;
      flex-wrap: wrap;
    }
    code.big {
      font-family: var(--mono);
      font-size: 1.08rem;
      font-weight: 700;
      word-break: break-all;
    }
    .lan-url-big {
      font-family: var(--mono);
      font-size: 1.25rem;
      font-weight: 800;
      color: #0b4db8;
      word-break: break-all;
    }
    .qr-wrap {
      display: flex;
      flex-wrap: wrap;
      gap: 14px;
      align-items: center;
      margin-top: 12px;
      padding: 12px;
      background: #f8fafc;
      border: 1px solid var(--border);
      border-radius: 10px;
    }
    .qr-box {
      width: 152px;
      height: 152px;
      background: #fff;
      border: 1px solid var(--border);
      border-radius: 8px;
      padding: 4px;
      flex: 0 0 auto;
    }
    .qr-box svg {
      width: 100%;
      height: 100%;
      display: block;
    }
    .stats {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: 10px;
      margin: 12px 0;
    }
    .stat {
      background: #f8fafc;
      border: 1px solid var(--border);
      border-radius: 8px;
      padding: 8px 10px;
    }
    .stat-num {
      font-size: 1.25rem;
      font-weight: 800;
      font-family: var(--mono);
    }
    .alert {
      border-radius: 8px;
      padding: 10px 12px;
      font-size: 0.9rem;
      margin-bottom: 14px;
    }
    .alert-error {
      background: var(--danger-bg);
      border: 1px solid #f3b8b5;
      color: var(--danger);
    }
    .alert-info {
      background: #eaf2ff;
      border: 1px solid #c5dafc;
      color: #164080;
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: 10px;
      margin-top: 10px;
    }
    select {
      padding: 6px 8px;
      border-radius: 6px;
      border: 1px solid var(--border);
      font-size: 0.9rem;
      background: #fff;
    }
    footer {
      margin-top: 18px;
      font-size: 0.86rem;
      color: var(--muted);
      background: #fff;
      border: 1px solid var(--border);
      border-radius: 10px;
      padding: 12px 14px;
    }
    .hidden { display: none; }
  </style>
</head>
<body>
  <div class="wrap">
    <header>
      <div>
        <h1>.NET箱庭サーバー ＋ Unity Webアプリ（LANセット）</h1>
        <div class="meta">版: <strong>{{ver}}</strong> / protocol: <strong>{{proto}}</strong> / HTTP: <code>{{httpPort}}</code> / TCP: <code>{{tcpPort}}</code></div>
      </div>
      <div id="modeBadge" class="badge badge-local">読み込み中...</div>
    </header>

    <div id="errorBanner" class="alert alert-error hidden"></div>
    <div id="infoBanner" class="alert alert-info hidden"></div>

    <div class="grid">
      <section class="card">
        <h2>1. このPCで使う</h2>
        <p class="muted">同じPCで Unity Webアプリと Scratch / Python を動かして試せます。</p>
        <div class="actions">
          <a id="openUnityBtn" class="btn btn-primary" href="http://127.0.0.1:{{httpPort}}/" target="_blank" rel="noopener">Unity Webアプリを開く（別タブ）</a>
        </div>
        <div class="kv">
          <div class="kv-label">Scratch / Python からの接続先（同じPC）</div>
          <div class="kv-row">
            <code id="localTcpTarget" class="big">127.0.0.1:{{tcpPort}}</code>
            <button type="button" class="btn" data-copy-target="localTcpTarget">コピー</button>
          </div>
        </div>
        <p class="muted">Scratch LAN では接続先に「.NET箱庭サーバー（127.0.0.1:25585）」を選び、Unity Webアプリ左下のチャット欄で <code>/mcremote pair NNN-NNN</code> を入力します。</p>
      </section>

      <section class="card">
        <h2>2. 稼働状態と操作</h2>
        <div class="stats">
          <div class="stat">
            <div class="kv-label">接続中の Unity Web 画面</div>
            <div id="statViewers" class="stat-num">-</div>
          </div>
          <div class="stat">
            <div class="kv-label">接続中のリモコン (TCP)</div>
            <div id="statClients" class="stat-num">-</div>
          </div>
          <div class="stat">
            <div class="kv-label">置かれたブロック数</div>
            <div id="statBlocks" class="stat-num">-</div>
          </div>
          <div class="stat">
            <div class="kv-label">世界の世代 (Epoch)</div>
            <div id="statEpoch" class="stat-num">-</div>
          </div>
        </div>
        <div class="kv">
          <div class="kv-row">
            <div>
              <div class="kv-label">1回の <code>setBlocks</code> 上限</div>
              <div class="muted" style="font-size:0.8rem;">大きな建築を試すときに広げられます（再起動不要・既定 32,768）</div>
            </div>
            <select id="maxSetBlocksSelect" aria-label="1回のsetBlocks上限">
              <option value="32768">標準（32,768個・公開箱庭と同じ）</option>
              <option value="262144">拡張（262,144個 / 64³）</option>
              <option value="1048576">大規模（1,048,576個）</option>
            </select>
          </div>
        </div>
        <div class="actions">
          <button id="resetWorldBtn" type="button" class="btn btn-warn">世界をリセット（ペアリングは維持）</button>
          <button id="shutdownBtn" type="button" class="btn btn-danger">サーバーを安全に終了</button>
        </div>
      </section>
    </div>

    <section class="card" style="margin-top: 16px;">
      <div style="display:flex; flex-wrap:wrap; justify-content:space-between; align-items:center; gap:10px;">
        <div>
          <h2 style="margin-bottom:4px;">3. LANに公開（教室・家庭の別PC / iPad / Chromebook と共有）</h2>
          <p class="muted" style="margin:0;">必要なときだけ ON にします。初めて ON にすると、OS のファイアウォールやローカルネットワーク許可の確認が出る場合があります。</p>
        </div>
        <button id="toggleLanBtn" type="button" class="btn btn-primary">切り替え中...</button>
      </div>

      <div id="lanClosedPanel" class="muted" style="margin-top:12px;">
        現在は <strong>このPCのみ（127.0.0.1）</strong> で待ち受けています。別端末から参加させるときは上のボタンで ON にしてください。
      </div>

      <div id="lanOpenPanel" class="hidden" style="margin-top:12px;">
        <div id="nicPickerRow" class="hidden" style="margin-bottom:8px;">
          <label for="nicSelect" class="muted">使うネットワーク: </label>
          <select id="nicSelect"></select>
        </div>

        <div id="lanNoIpNotice" class="alert alert-error hidden">
          Wi-Fi または有線LANの IPv4 アドレスが見つかりませんでした。ネットワーク接続を確認してください。
        </div>

        <div id="lanShareDetails" class="hidden">
          <div class="qr-wrap">
            <div id="qrBox" class="qr-box"></div>
            <div style="flex:1; min-width:220px;">
              <div class="kv-label">別PC・iPad・Chromebook で開く URL（<code>http://</code> を省略せず入力）</div>
              <div class="kv-row" style="margin:4px 0 8px;">
                <span id="lanWebUrl" class="lan-url-big"></span>
                <button type="button" class="btn" data-copy-target="lanWebUrl">URLをコピー</button>
              </div>
              <div class="kv-label">別PC の Scratch / Python からつなぐ接続先</div>
              <div class="kv-row">
                <code id="lanTcpTarget" class="big"></code>
                <button type="button" class="btn" data-copy-target="lanTcpTarget">コピー</button>
              </div>
            </div>
          </div>
        </div>
      </div>
    </section>

    <footer>
      <strong>注意:</strong> 遊んでいる間は、裏で開いている黒い画面（ターミナル）を閉じないでください。
      このブラウザタブ自体は閉じても動作は続き、<code>http://127.0.0.1:{{httpPort}}/launcher</code> を開くか起動ファイルをもう一度実行すると、いつでもこの画面に戻れます。
    </footer>
  </div>

  <script>
    (function () {
      var headers = { "Content-Type": "application/json", "X-McRemote-Launcher": "1" };
      var latestStatus = null;
      var selectedIp = "";
      var serverStopped = false;
      var busy = false;

      var modeBadge = document.getElementById("modeBadge");
      var errorBanner = document.getElementById("errorBanner");
      var infoBanner = document.getElementById("infoBanner");
      var toggleLanBtn = document.getElementById("toggleLanBtn");
      var lanClosedPanel = document.getElementById("lanClosedPanel");
      var lanOpenPanel = document.getElementById("lanOpenPanel");
      var nicPickerRow = document.getElementById("nicPickerRow");
      var nicSelect = document.getElementById("nicSelect");
      var lanNoIpNotice = document.getElementById("lanNoIpNotice");
      var lanShareDetails = document.getElementById("lanShareDetails");
      var qrBox = document.getElementById("qrBox");
      var lanWebUrl = document.getElementById("lanWebUrl");
      var lanTcpTarget = document.getElementById("lanTcpTarget");
      var resetWorldBtn = document.getElementById("resetWorldBtn");
      var shutdownBtn = document.getElementById("shutdownBtn");
      var maxSetBlocksSelect = document.getElementById("maxSetBlocksSelect");

      function showError(msg) {
        if (!msg) {
          errorBanner.classList.add("hidden");
          errorBanner.textContent = "";
        } else {
          errorBanner.textContent = msg;
          errorBanner.classList.remove("hidden");
        }
      }

      function showInfo(msg) {
        if (!msg) {
          infoBanner.classList.add("hidden");
          infoBanner.textContent = "";
        } else {
          infoBanner.textContent = msg;
          infoBanner.classList.remove("hidden");
        }
      }

      function renderLanCandidate(st) {
        var candidates = st.lanCandidates || [];
        if (!st.lanOpen) {
          lanClosedPanel.classList.remove("hidden");
          lanOpenPanel.classList.add("hidden");
          return;
        }
        lanClosedPanel.classList.add("hidden");
        lanOpenPanel.classList.remove("hidden");

        if (candidates.length === 0) {
          nicPickerRow.classList.add("hidden");
          lanNoIpNotice.classList.remove("hidden");
          lanShareDetails.classList.add("hidden");
          return;
        }

        lanNoIpNotice.classList.add("hidden");
        lanShareDetails.classList.remove("hidden");

        var currentVal = selectedIp;
        var hasMatch = candidates.some(function (c) { return c.ip === currentVal; });
        if (!hasMatch) {
          selectedIp = st.primaryLanIp || candidates[0].ip;
        }

        if (candidates.length > 1) {
          nicPickerRow.classList.remove("hidden");
          nicSelect.innerHTML = "";
          candidates.forEach(function (c) {
            var opt = document.createElement("option");
            opt.value = c.ip;
            opt.textContent = c.ip + " (" + c.interfaceName + (c.isVirtual ? ", 仮想" : "") + ")";
            if (c.ip === selectedIp) opt.selected = true;
            nicSelect.appendChild(opt);
          });
        } else {
          nicPickerRow.classList.add("hidden");
        }

        var chosen = candidates.find(function (c) { return c.ip === selectedIp; }) || candidates[0];
        lanWebUrl.textContent = chosen.webUrl;
        lanTcpTarget.textContent = chosen.tcpTarget;
        qrBox.innerHTML = chosen.qrSvg || "";
      }

      function render(st) {
        latestStatus = st;
        document.getElementById("statViewers").textContent = String(st.activeViewers);
        document.getElementById("statClients").textContent = String(st.activeTcpClients);
        document.getElementById("statBlocks").textContent = String(st.modifiedBlocks);
        document.getElementById("statEpoch").textContent = String(st.worldEpoch);
        document.getElementById("localTcpTarget").textContent = st.localTcpTarget;

        if (typeof st.maxSetBlocksVolume === "number") {
          var volStr = String(st.maxSetBlocksVolume);
          var hasOpt = Array.prototype.some.call(maxSetBlocksSelect.options, function (opt) { return opt.value === volStr; });
          if (!hasOpt) {
            var customOpt = document.createElement("option");
            customOpt.value = volStr;
            customOpt.textContent = "カスタム (" + st.maxSetBlocksVolume.toLocaleString() + "個)";
            maxSetBlocksSelect.appendChild(customOpt);
          }
          if (maxSetBlocksSelect.value !== volStr) {
            maxSetBlocksSelect.value = volStr;
          }
        }

        if (st.lanOpen) {
          modeBadge.textContent = "LANに公開中 (0.0.0.0)";
          modeBadge.className = "badge badge-lan";
          toggleLanBtn.textContent = "LAN公開を OFF に戻す（このPCのみ）";
          toggleLanBtn.className = "btn";
        } else {
          modeBadge.textContent = "このPCのみ (127.0.0.1)";
          modeBadge.className = "badge badge-local";
          toggleLanBtn.textContent = "LANに公開を ON にする";
          toggleLanBtn.className = "btn btn-primary";
        }

        if (st.lastError) {
          showError(st.lastError);
        } else if (!busy) {
          showError("");
        }

        renderLanCandidate(st);
      }

      async function fetchStatus() {
        if (serverStopped) return;
        try {
          var res = await fetch("/api/launcher/status", { cache: "no-store" });
          if (!res.ok) throw new Error("HTTP " + res.status);
          var st = await res.json();
          render(st);
        } catch (e) {
          if (!busy && !serverStopped) {
            modeBadge.textContent = "接続確認中...";
          }
        }
      }

      async function waitForRebind(expectedLanOpen) {
        for (var i = 0; i < 25; i++) {
          await new Promise(function (r) { setTimeout(r, 250); });
          try {
            var res = await fetch("/api/launcher/status", { cache: "no-store" });
            if (res.ok) {
              var st = await res.json();
              if (st.lanOpen === expectedLanOpen || st.lastError) {
                render(st);
                return;
              }
            }
          } catch (e) {}
        }
        await fetchStatus();
      }

      nicSelect.addEventListener("change", function () {
        selectedIp = nicSelect.value;
        if (latestStatus) renderLanCandidate(latestStatus);
      });

      maxSetBlocksSelect.addEventListener("change", async function () {
        if (busy || serverStopped) return;
        var nextVol = Number(maxSetBlocksSelect.value);
        if (!nextVol || nextVol <= 0) return;
        maxSetBlocksSelect.disabled = true;
        try {
          var res = await fetch("/api/launcher/limits", {
            method: "POST",
            headers: headers,
            body: JSON.stringify({ maxSetBlocksVolume: nextVol })
          });
          if (!res.ok) throw new Error("上限変更に失敗しました (" + res.status + ")");
          await fetchStatus();
          showInfo("1回の setBlocks 上限を " + nextVol.toLocaleString() + " 個に変更しました。");
          setTimeout(function () { showInfo(""); }, 2500);
        } catch (e) {
          showError(e.message || String(e));
          if (latestStatus && typeof latestStatus.maxSetBlocksVolume === "number") {
            maxSetBlocksSelect.value = String(latestStatus.maxSetBlocksVolume);
          }
        } finally {
          maxSetBlocksSelect.disabled = false;
        }
      });

      document.querySelectorAll("[data-copy-target]").forEach(function (btn) {
        btn.addEventListener("click", function () {
          var targetId = btn.getAttribute("data-copy-target");
          var el = document.getElementById(targetId);
          var text = el ? el.textContent.trim() : "";
          if (!text) return;
          if (navigator.clipboard && navigator.clipboard.writeText) {
            navigator.clipboard.writeText(text).then(function () {
              var orig = btn.textContent;
              btn.textContent = "コピー済み";
              setTimeout(function () { btn.textContent = orig; }, 1200);
            }).catch(function () {});
          }
        });
      });

      toggleLanBtn.addEventListener("click", async function () {
        if (!latestStatus || busy || serverStopped) return;
        var nextLanOpen = !latestStatus.lanOpen;
        busy = true;
        toggleLanBtn.disabled = true;
        showError("");
        showInfo(nextLanOpen ? "LAN公開へ切り替えています..." : "このPCのみへ切り替えています...");
        try {
          var res = await fetch("/api/launcher/lan-mode", {
            method: "POST",
            headers: headers,
            body: JSON.stringify({ lanOpen: nextLanOpen })
          });
          if (!res.ok) throw new Error("切り替え要求に失敗しました (" + res.status + ")");
          await waitForRebind(nextLanOpen);
          showInfo("");
        } catch (e) {
          showInfo("");
          showError(e.message || String(e));
        } finally {
          busy = false;
          toggleLanBtn.disabled = false;
        }
      });

      resetWorldBtn.addEventListener("click", async function () {
        if (busy || serverStopped) return;
        if (!window.confirm("置いたブロックをすべて初期状態に戻します。ペアリング済みの接続は維持されます。よろしいですか？")) {
          return;
        }
        busy = true;
        resetWorldBtn.disabled = true;
        try {
          var res = await fetch("/api/launcher/reset", { method: "POST", headers: headers, body: "{}" });
          if (!res.ok) throw new Error("リセットに失敗しました (" + res.status + ")");
          await fetchStatus();
          showInfo("世界を初期状態にリセットしました。");
          setTimeout(function () { showInfo(""); }, 2500);
        } catch (e) {
          showError(e.message || String(e));
        } finally {
          busy = false;
          resetWorldBtn.disabled = false;
        }
      });

      shutdownBtn.addEventListener("click", async function () {
        if (busy || serverStopped) return;
        if (!window.confirm(".NET箱庭サーバーを終了します。接続中の画面やScratchは切断されます。よろしいですか？")) {
          return;
        }
        busy = true;
        shutdownBtn.disabled = true;
        toggleLanBtn.disabled = true;
        resetWorldBtn.disabled = true;
        try {
          await fetch("/api/launcher/shutdown", { method: "POST", headers: headers, body: "{}" });
        } catch (e) {}
        serverStopped = true;
        modeBadge.textContent = "停止しました";
        modeBadge.className = "badge badge-stopped";
        showInfo(".NET箱庭サーバーを終了しました。このタブは閉じて構いません。再開するときは起動ファイルを開いてください。");
      });

      fetchStatus();
      setInterval(fetchStatus, 2000);
    })();
  </script>
</body>
</html>
""";
        }
    }
}
