using System;
using System.Collections.Generic;
using UnityEngine;

namespace Code2Create.UnitySandbox.LocalDemo
{
    internal enum DemoLanguage
    {
        Ja = 0,
        JaHira = 1,
        En = 2,
        It = 3,
        Es = 4,
        Fr = 5,
        De = 6,
        Nl = 7,
        Sv = 8,
        PtBr = 9,
        ZhTw = 10,
        ZhCn = 11
    }

    internal static class DemoText
    {
        internal const string LanguageButtonLabel = "Language";

        internal static readonly DemoLanguage[] AllLanguages =
        {
            DemoLanguage.Ja,
            DemoLanguage.JaHira,
            DemoLanguage.En,
            DemoLanguage.It,
            DemoLanguage.Es,
            DemoLanguage.Fr,
            DemoLanguage.De,
            DemoLanguage.Nl,
            DemoLanguage.Sv,
            DemoLanguage.PtBr,
            DemoLanguage.ZhTw,
            DemoLanguage.ZhCn
        };

        private sealed class LocaleStrings
        {
            internal string Code;
            internal string NativeName;
            internal string[] Dirs;
            internal string LegsLabel;
            internal string TargetLabel;
            internal string SpeedFast;
            internal string SpeedNormal;
            internal string ExpandHide;
            internal string ExpandInfo;
            internal string Resync;
            internal string Fullscreen;
            internal string StatusLocalNoServer;
            internal string StatusConnecting;
            internal string StatusOnline;
            internal string StatusOfflineLocal;
            internal string StatusOfflineRetry;
            internal string StatusLocalDefault;
            internal string PairUnpaired;
            internal string PairPairedFmt;
            internal string MoveFly;
            internal string MoveWalk;
            internal string DetailFmt;
            internal string PlotBtnFmt;
            internal string PlotBillboardFmt;
            internal string LastBlock;
            internal string GlowOn;
            internal string GlowOff;
            internal string KeysHide;
            internal string KeysShow;
            internal string[] Presets;
            internal string[] TimePresets;
            internal string Keybind1;
            internal string Keybind2;
            internal string Keybind3;
            internal string Keybind4;
            internal string ChatTitle;
            internal string WelcomeFmt;
            internal string SnapshotFmt;
            internal string OriginSyncedFmt;
            internal string PairSucceededFmt;
            internal string PairFailedFmt;
            internal string PairErrFormat;
            internal string PairErrNotFound;
            internal string PairErrExpired;
            internal string PairErrRateLimited;
            internal string PairErrDefault;
            internal string LocalChatPrefix;
            internal string PairOfflineHint;
            internal string PairAssist;
            internal string Send;
            internal string ChatPlaceholder;
            internal string TouchOn;
            internal string TouchOff;
            internal string TouchFly;
        }

        private static readonly LocaleStrings[] Table =
        {
            // Ja
            new LocaleStrings
            {
                Code = "ja",
                NativeName = "日本語",
                Dirs = new[] { "北", "北東", "東", "南東", "南", "南西", "西", "北西" },
                LegsLabel = "脚 L",
                TargetLabel = "照準 +",
                SpeedFast = "速度×2",
                SpeedNormal = "速度×1",
                ExpandHide = "たたむ",
                ExpandInfo = "ひらく",
                Resync = "再同期",
                Fullscreen = "全画面",
                StatusLocalNoServer = "ローカル体験（同期サーバー未指定）",
                StatusConnecting = "同期サーバーへ接続中...",
                StatusOnline = "オンライン（自動同期中）",
                StatusOfflineLocal = "オフライン（ローカル体験可）",
                StatusOfflineRetry = "オフライン（自動再接続待ち）",
                StatusLocalDefault = "ローカル体験中",
                PairUnpaired = "未ペアリング",
                PairPairedFmt = "ペア済み ({0})",
                MoveFly = "フライト",
                MoveWalk = "歩行",
                DetailFmt = "{0} | {1} | {2}個 | {3}",
                PlotBtnFmt = "区画{0}",
                PlotBillboardFmt = "区画{0} ({1}, {2}, {3})",
                LastBlock = "直前のブロックへ",
                GlowOn = "発光:ON",
                GlowOff = "発光:OFF",
                KeysHide = "操作▼",
                KeysShow = "操作▲",
                Presets = new[] { "1:列と柱", "2:壁・階段", "3:全38種", "原点(R)" },
                TimePresets = new[] { "朝", "昼", "夕", "夜" },
                Keybind1 = "視線: クリック後マウス制御 (Esc:解除、脱出)",
                Keybind2 = "移動: WASD / ジャンプ:Space / 初期位置:R",
                Keybind3 = "飛行: Space×2 (昇:Space 降:Shift)  解除:Shift×2",
                Keybind4 = "会話: T または /   座標切替(脚↔照準): Q×2",
                ChatTitle = "チャット / ペアリング (/mcremote pair NNN-NNN)",
                WelcomeFmt = "ようこそ、.NET箱庭へ！ (v{0})",
                SnapshotFmt = "[同期] スナップショットを受信しました (地域 {0}件)",
                OriginSyncedFmt = "[ペアリング] 原点を {0} へ同期しました",
                PairSucceededFmt = "[ペアリング成功] コード {0} を承認しました！",
                PairFailedFmt = "[ペアリング失敗] {0} (残り試行: {1})",
                PairErrFormat = "NNN-NNN の6桁形式で入力してください",
                PairErrNotFound = "コードが見つかりません",
                PairErrExpired = "コードの有効期限（120秒）が切れました",
                PairErrRateLimited = "試行回数の上限に達しました（少し待ってください）",
                PairErrDefault = "失敗しました",
                LocalChatPrefix = "[ローカル] ",
                PairOfflineHint = "[ヒント] 同期サーバーに接続するとペアリング承認が有効になります。",
                PairAssist = "入力補助",
                Send = "送信",
                ChatPlaceholder = "メッセージ または /mcremote pair NNN-NNN",
                TouchOn = "タッチ:ON",
                TouchOff = "タッチ:OFF",
                TouchFly = "飛行"
            },
            // JaHira (Easy Japanese + word spacing + Latin proper nouns/commands/keys + katakana loanwords)
            new LocaleStrings
            {
                Code = "ja-Hira",
                NativeName = "にほんご",
                Dirs = new[] { "きた", "ほくとう", "ひがし", "なんとう", "みなみ", "なんせい", "にし", "ほくせい" },
                LegsLabel = "あし L",
                TargetLabel = "ねらい +",
                SpeedFast = "はやさ×2",
                SpeedNormal = "はやさ×1",
                ExpandHide = "とじる",
                ExpandInfo = "ひらく",
                Resync = "もういちど あわせる",
                Fullscreen = "ぜんがめん",
                StatusLocalNoServer = "ローカルで あそんでいます (サーバー なし)",
                StatusConnecting = "サーバー に つないでいます...",
                StatusOnline = "オンライン (自動で そろえています)",
                StatusOfflineLocal = "オフライン (ローカルで あそべます)",
                StatusOfflineRetry = "オフライン (つながるのを まっています)",
                StatusLocalDefault = "ローカルで あそんでいます",
                PairUnpaired = "まだ ペアリング していません",
                PairPairedFmt = "ペアリング ずみ ({0})",
                MoveFly = "とぶ",
                MoveWalk = "あるく",
                DetailFmt = "{0} | {1} | {2}こ | {3}",
                PlotBtnFmt = "くかく{0}",
                PlotBillboardFmt = "くかく{0} ({1}, {2}, {3})",
                LastBlock = "さいごの ブロック へ",
                GlowOn = "ひかり:ON",
                GlowOff = "ひかり:OFF",
                KeysHide = "そうさ▼",
                KeysShow = "そうさ▲",
                Presets = new[] { "1:れつと はしら", "2:かべ・かいだん", "3:ぜんぶ 38しゅ", "はじめ(R)" },
                TimePresets = new[] { "あさ", "ひる", "ゆうがた", "よる" },
                Keybind1 = "みる: クリック で マウス そうさ (Esc:やめる)",
                Keybind2 = "うごく: WASD / ジャンプ:Space / もどる:R",
                Keybind3 = "とぶ: Space×2 (うえ:Space した:Shift)  やめる:Shift×2",
                Keybind4 = "チャット: T か /   ひょうじ(あし↔ねらい): Q×2",
                ChatTitle = "チャット / ペアリング (/mcremote pair NNN-NNN)",
                WelcomeFmt = "ようこそ、.NET Sandbox へ！ (v{0})",
                SnapshotFmt = "[どうき] せかい の データを うけとりました ({0}けん)",
                OriginSyncedFmt = "[ペアリング] はじまりの ばしょ を {0} に あわせました",
                PairSucceededFmt = "[ペアリング OK] コード {0} を みとめました！",
                PairFailedFmt = "[ペアリング だめ] {0} (あと {1}かい)",
                PairErrFormat = "NNN-NNN の 6けた で いれてください",
                PairErrNotFound = "コード が みつかりません",
                PairErrExpired = "コード の じかん (120びょう) が きれました",
                PairErrRateLimited = "たくさん ためしました。すこし まってください",
                PairErrDefault = "うまく いきませんでした",
                LocalChatPrefix = "[ローカル] ",
                PairOfflineHint = "[ヒント] サーバー に つながると ペアリング できます。",
                PairAssist = "コマンド",
                Send = "おくる",
                ChatPlaceholder = "メッセージ か /mcremote pair NNN-NNN",
                TouchOn = "タッチ:ON",
                TouchOff = "タッチ:OFF",
                TouchFly = "とぶ"
            },
            // En
            new LocaleStrings
            {
                Code = "en",
                NativeName = "English",
                Dirs = new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" },
                LegsLabel = "Legs L",
                TargetLabel = "Target +",
                SpeedFast = "Spd×2",
                SpeedNormal = "Spd×1",
                ExpandHide = "Hide",
                ExpandInfo = "Info",
                Resync = "Resync",
                Fullscreen = "Full",
                StatusLocalNoServer = "Local (no server)",
                StatusConnecting = "Connecting...",
                StatusOnline = "Online (sync)",
                StatusOfflineLocal = "Offline (local)",
                StatusOfflineRetry = "Offline (retry)",
                StatusLocalDefault = "Local",
                PairUnpaired = "Unpaired",
                PairPairedFmt = "Paired ({0})",
                MoveFly = "Fly",
                MoveWalk = "Walk",
                DetailFmt = "{0} | {1} | {2} blk | {3}",
                PlotBtnFmt = "Plot {0}",
                PlotBillboardFmt = "Plot {0} ({1}, {2}, {3})",
                LastBlock = "Last Block",
                GlowOn = "Glow:ON",
                GlowOff = "Glow:OFF",
                KeysHide = "Keys▼",
                KeysShow = "Keys▲",
                Presets = new[] { "1:Columns", "2:Wall/Stair", "3:38 Blocks", "Origin(R)" },
                TimePresets = new[] { "Morning", "Noon", "Sunset", "Night" },
                Keybind1 = "Look: Click view (Esc: release/exit)",
                Keybind2 = "Move: WASD / Jump:Space / Reset:R",
                Keybind3 = "Fly : Space×2 (Up:Space Dn:Shift) Off:Shift×2",
                Keybind4 = "Chat: T or /   Coords(Legs↔Target): Q×2",
                ChatTitle = "Chat / Pairing (/mcremote pair NNN-NNN)",
                WelcomeFmt = "Welcome to the .NET Sandbox! (v{0})",
                SnapshotFmt = "[Sync] Snapshot received ({0} regions)",
                OriginSyncedFmt = "[Pairing] Origin synced to {0}",
                PairSucceededFmt = "[Paired] Code {0} approved!",
                PairFailedFmt = "[Pair failed] {0} (remaining: {1})",
                PairErrFormat = "Enter a 6-digit NNN-NNN code",
                PairErrNotFound = "Pair code not found",
                PairErrExpired = "Pair code expired (120s)",
                PairErrRateLimited = "Too many attempts (please wait)",
                PairErrDefault = "Failed",
                LocalChatPrefix = "[Local] ",
                PairOfflineHint = "[Hint] Pair approval works when connected to the sync server.",
                PairAssist = "Pair Cmd",
                Send = "Send",
                ChatPlaceholder = "Message or /mcremote pair NNN-NNN",
                TouchOn = "Touch:ON",
                TouchOff = "Touch:OFF",
                TouchFly = "Fly"
            },
            // It
            new LocaleStrings
            {
                Code = "it",
                NativeName = "Italiano",
                Dirs = new[] { "N", "NE", "E", "SE", "S", "SO", "O", "NO" },
                LegsLabel = "Gambe L",
                TargetLabel = "Mira +",
                SpeedFast = "Vel×2",
                SpeedNormal = "Vel×1",
                ExpandHide = "Chiudi",
                ExpandInfo = "Info",
                Resync = "Resync",
                Fullscreen = "Schermo",
                StatusLocalNoServer = "Locale (senza server)",
                StatusConnecting = "Connessione...",
                StatusOnline = "Online (sync)",
                StatusOfflineLocal = "Offline (locale)",
                StatusOfflineRetry = "Offline (riprovo)",
                StatusLocalDefault = "Locale",
                PairUnpaired = "Non abbinato",
                PairPairedFmt = "Abbinato ({0})",
                MoveFly = "Volo",
                MoveWalk = "Cammina",
                DetailFmt = "{0} | {1} | {2} blk | {3}",
                PlotBtnFmt = "Plot {0}",
                PlotBillboardFmt = "Plot {0} ({1}, {2}, {3})",
                LastBlock = "Ultimo blocco",
                GlowOn = "Luce:ON",
                GlowOff = "Luce:OFF",
                KeysHide = "Tasti▼",
                KeysShow = "Tasti▲",
                Presets = new[] { "1:Colonne", "2:Muro/Scale", "3:38 blocchi", "Origine(R)" },
                TimePresets = new[] { "Mattina", "Mezzogiorno", "Tramonto", "Notte" },
                Keybind1 = "Vista: Clic sulla vista (Esc: rilascia/esci)",
                Keybind2 = "Muovi: WASD / Salta:Space / Reset:R",
                Keybind3 = "Volo: Space×2 (Su:Space Giù:Shift) Off:Shift×2",
                Keybind4 = "Chat: T o /   Coord(Gambe↔Mira): Q×2",
                ChatTitle = "Chat / Pairing (/mcremote pair NNN-NNN)",
                WelcomeFmt = "Benvenuto nella .NET Sandbox! (v{0})",
                SnapshotFmt = "[Sync] Snapshot ricevuto ({0} aree)",
                OriginSyncedFmt = "[Pairing] Origine sincronizzata su {0}",
                PairSucceededFmt = "[Pairing OK] Codice {0} approvato!",
                PairFailedFmt = "[Pairing fallito] {0} (rimasti: {1})",
                PairErrFormat = "Inserisci un codice NNN-NNN a 6 cifre",
                PairErrNotFound = "Codice di pairing non trovato",
                PairErrExpired = "Codice scaduto (120s)",
                PairErrRateLimited = "Troppi tentativi (attendi)",
                PairErrDefault = "Operazione non riuscita",
                LocalChatPrefix = "[Locale] ",
                PairOfflineHint = "[Suggerimento] Il pairing funziona quando sei connesso al server.",
                PairAssist = "Comando",
                Send = "Invia",
                ChatPlaceholder = "Messaggio o /mcremote pair NNN-NNN",
                TouchOn = "Touch:ON",
                TouchOff = "Touch:OFF",
                TouchFly = "Vola"
            },
            // Es
            new LocaleStrings
            {
                Code = "es",
                NativeName = "Español",
                Dirs = new[] { "N", "NE", "E", "SE", "S", "SO", "O", "NO" },
                LegsLabel = "Piernas L",
                TargetLabel = "Mira +",
                SpeedFast = "Vel×2",
                SpeedNormal = "Vel×1",
                ExpandHide = "Ocultar",
                ExpandInfo = "Info",
                Resync = "Resync",
                Fullscreen = "Pantal.",
                StatusLocalNoServer = "Local (sin servidor)",
                StatusConnecting = "Conectando...",
                StatusOnline = "En línea (sync)",
                StatusOfflineLocal = "Sin conexión (local)",
                StatusOfflineRetry = "Sin conexión (reint.)",
                StatusLocalDefault = "Local",
                PairUnpaired = "Sin vincular",
                PairPairedFmt = "Vinculado ({0})",
                MoveFly = "Volar",
                MoveWalk = "Caminar",
                DetailFmt = "{0} | {1} | {2} blk | {3}",
                PlotBtnFmt = "Plot {0}",
                PlotBillboardFmt = "Plot {0} ({1}, {2}, {3})",
                LastBlock = "Último bloque",
                GlowOn = "Brillo:ON",
                GlowOff = "Brillo:OFF",
                KeysHide = "Teclas▼",
                KeysShow = "Teclas▲",
                Presets = new[] { "1:Columnas", "2:Muro/Esc.", "3:38 bloques", "Origen(R)" },
                TimePresets = new[] { "Mañana", "Mediodía", "Atardecer", "Noche" },
                Keybind1 = "Vista: Clic en pantalla (Esc: soltar/salir)",
                Keybind2 = "Mover: WASD / Saltar:Space / Reinicio:R",
                Keybind3 = "Volar: Space×2 (Arriba:Space Abajo:Shift) Off:Shift×2",
                Keybind4 = "Chat: T o /   Coord(Piernas↔Mira): Q×2",
                ChatTitle = "Chat / Pairing (/mcremote pair NNN-NNN)",
                WelcomeFmt = "¡Bienvenido a .NET Sandbox! (v{0})",
                SnapshotFmt = "[Sync] Instantánea recibida ({0} zonas)",
                OriginSyncedFmt = "[Pairing] Origen sincronizado en {0}",
                PairSucceededFmt = "[Vinculado] ¡Código {0} aprobado!",
                PairFailedFmt = "[Error pairing] {0} (restan: {1})",
                PairErrFormat = "Introduce un código NNN-NNN de 6 dígitos",
                PairErrNotFound = "Código no encontrado",
                PairErrExpired = "Código caducado (120s)",
                PairErrRateLimited = "Demasiados intentos (espera)",
                PairErrDefault = "Error",
                LocalChatPrefix = "[Local] ",
                PairOfflineHint = "[Pista] El pairing funciona al conectar con el servidor.",
                PairAssist = "Comando",
                Send = "Enviar",
                ChatPlaceholder = "Mensaje o /mcremote pair NNN-NNN",
                TouchOn = "Táctil:SÍ",
                TouchOff = "Táctil:NO",
                TouchFly = "Volar"
            },
            // Fr
            new LocaleStrings
            {
                Code = "fr",
                NativeName = "Français",
                Dirs = new[] { "N", "NE", "E", "SE", "S", "SO", "O", "NO" },
                LegsLabel = "Jambes L",
                TargetLabel = "Cible +",
                SpeedFast = "Vit×2",
                SpeedNormal = "Vit×1",
                ExpandHide = "Cacher",
                ExpandInfo = "Info",
                Resync = "Resync",
                Fullscreen = "Plein éc.",
                StatusLocalNoServer = "Local (sans serveur)",
                StatusConnecting = "Connexion...",
                StatusOnline = "En ligne (sync)",
                StatusOfflineLocal = "Hors ligne (local)",
                StatusOfflineRetry = "Hors ligne (essai)",
                StatusLocalDefault = "Local",
                PairUnpaired = "Non jumelé",
                PairPairedFmt = "Jumelé ({0})",
                MoveFly = "Vol",
                MoveWalk = "Marche",
                DetailFmt = "{0} | {1} | {2} blk | {3}",
                PlotBtnFmt = "Plot {0}",
                PlotBillboardFmt = "Plot {0} ({1}, {2}, {3})",
                LastBlock = "Dernier bloc",
                GlowOn = "Lueur:ON",
                GlowOff = "Lueur:OFF",
                KeysHide = "Touches▼",
                KeysShow = "Touches▲",
                Presets = new[] { "1:Colonnes", "2:Mur/Esc.", "3:38 blocs", "Origine(R)" },
                TimePresets = new[] { "Matin", "Midi", "Soir", "Nuit" },
                Keybind1 = "Vue: Clic sur la scène (Esc: libérer/quitter)",
                Keybind2 = "Dépl.: WASD / Saut:Space / Retour:R",
                Keybind3 = "Vol: Space×2 (Haut:Space Bas:Shift) Off:Shift×2",
                Keybind4 = "Chat: T ou /   Coord(Jambes↔Cible): Q×2",
                ChatTitle = "Chat / Pairing (/mcremote pair NNN-NNN)",
                WelcomeFmt = "Bienvenue dans .NET Sandbox ! (v{0})",
                SnapshotFmt = "[Sync] Instantané reçu ({0} zones)",
                OriginSyncedFmt = "[Pairing] Origine synchronisée sur {0}",
                PairSucceededFmt = "[Jumelé] Code {0} approuvé !",
                PairFailedFmt = "[Échec pairing] {0} (restant: {1})",
                PairErrFormat = "Saisissez un code NNN-NNN à 6 chiffres",
                PairErrNotFound = "Code introuvable",
                PairErrExpired = "Code expiré (120s)",
                PairErrRateLimited = "Trop d'essais (patientez)",
                PairErrDefault = "Échec",
                LocalChatPrefix = "[Local] ",
                PairOfflineHint = "[Astuce] Le pairing fonctionne une fois connecté au serveur.",
                PairAssist = "Commande",
                Send = "Envoyer",
                ChatPlaceholder = "Message ou /mcremote pair NNN-NNN",
                TouchOn = "Tactile:OUI",
                TouchOff = "Tactile:NON",
                TouchFly = "Voler"
            },
            // De
            new LocaleStrings
            {
                Code = "de",
                NativeName = "Deutsch",
                Dirs = new[] { "N", "NO", "O", "SO", "S", "SW", "W", "NW" },
                LegsLabel = "Beine L",
                TargetLabel = "Ziel +",
                SpeedFast = "Tmp×2",
                SpeedNormal = "Tmp×1",
                ExpandHide = "Ausbl.",
                ExpandInfo = "Info",
                Resync = "Resync",
                Fullscreen = "Vollbild",
                StatusLocalNoServer = "Lokal (kein Server)",
                StatusConnecting = "Verbinde...",
                StatusOnline = "Online (sync)",
                StatusOfflineLocal = "Offline (lokal)",
                StatusOfflineRetry = "Offline (Wiederverb.)",
                StatusLocalDefault = "Lokal",
                PairUnpaired = "Nicht gekoppelt",
                PairPairedFmt = "Gekoppelt ({0})",
                MoveFly = "Flug",
                MoveWalk = "Gehen",
                DetailFmt = "{0} | {1} | {2} blk | {3}",
                PlotBtnFmt = "Plot {0}",
                PlotBillboardFmt = "Plot {0} ({1}, {2}, {3})",
                LastBlock = "Letzter Block",
                GlowOn = "Glanz:ON",
                GlowOff = "Glanz:OFF",
                KeysHide = "Tasten▼",
                KeysShow = "Tasten▲",
                Presets = new[] { "1:Säulen", "2:Wand/Treppe", "3:38 Blöcke", "Start(R)" },
                TimePresets = new[] { "Morgen", "Mittag", "Abend", "Nacht" },
                Keybind1 = "Blick: Klick ins Bild (Esc: lösen/beenden)",
                Keybind2 = "Bewegen: WASD / Sprung:Space / Reset:R",
                Keybind3 = "Flug: Space×2 (Hoch:Space Runter:Shift) Aus:Shift×2",
                Keybind4 = "Chat: T oder /   Koord(Beine↔Ziel): Q×2",
                ChatTitle = "Chat / Pairing (/mcremote pair NNN-NNN)",
                WelcomeFmt = "Willkommen in der .NET Sandbox! (v{0})",
                SnapshotFmt = "[Sync] Snapshot erhalten ({0} Bereiche)",
                OriginSyncedFmt = "[Pairing] Ursprung synchronisiert: {0}",
                PairSucceededFmt = "[Gekoppelt] Code {0} bestätigt!",
                PairFailedFmt = "[Pairing fehlgeschl.] {0} (übrig: {1})",
                PairErrFormat = "6-stelligen Code NNN-NNN eingeben",
                PairErrNotFound = "Pairing-Code nicht gefunden",
                PairErrExpired = "Code abgelaufen (120s)",
                PairErrRateLimited = "Zu viele Versuche (bitte warten)",
                PairErrDefault = "Fehlgeschlagen",
                LocalChatPrefix = "[Lokal] ",
                PairOfflineHint = "[Hinweis] Pairing funktioniert mit verbundenem Server.",
                PairAssist = "Befehl",
                Send = "Senden",
                ChatPlaceholder = "Nachricht oder /mcremote pair NNN-NNN",
                TouchOn = "Touch:EIN",
                TouchOff = "Touch:AUS",
                TouchFly = "Fliegen"
            },
            // Nl
            new LocaleStrings
            {
                Code = "nl",
                NativeName = "Nederlands",
                Dirs = new[] { "N", "NO", "O", "ZO", "Z", "ZW", "W", "NW" },
                LegsLabel = "Benen L",
                TargetLabel = "Doel +",
                SpeedFast = "Snel×2",
                SpeedNormal = "Snel×1",
                ExpandHide = "Verberg",
                ExpandInfo = "Info",
                Resync = "Resync",
                Fullscreen = "Volsch.",
                StatusLocalNoServer = "Lokaal (geen server)",
                StatusConnecting = "Verbinden...",
                StatusOnline = "Online (sync)",
                StatusOfflineLocal = "Offline (lokaal)",
                StatusOfflineRetry = "Offline (opnieuw)",
                StatusLocalDefault = "Lokaal",
                PairUnpaired = "Niet gekoppeld",
                PairPairedFmt = "Gekoppeld ({0})",
                MoveFly = "Vliegen",
                MoveWalk = "Lopen",
                DetailFmt = "{0} | {1} | {2} blk | {3}",
                PlotBtnFmt = "Plot {0}",
                PlotBillboardFmt = "Plot {0} ({1}, {2}, {3})",
                LastBlock = "Laatste blok",
                GlowOn = "Gloed:ON",
                GlowOff = "Gloed:OFF",
                KeysHide = "Toets▼",
                KeysShow = "Toets▲",
                Presets = new[] { "1:Zuilen", "2:Muur/Trap", "3:38 blokken", "Start(R)" },
                TimePresets = new[] { "Ochtend", "Middag", "Avond", "Nacht" },
                Keybind1 = "Kijken: Klik op beeld (Esc: los/sluit)",
                Keybind2 = "Lopen: WASD / Spring:Space / Reset:R",
                Keybind3 = "Vlieg: Space×2 (Op:Space Neer:Shift) Uit:Shift×2",
                Keybind4 = "Chat: T of /   Coord(Benen↔Doel): Q×2",
                ChatTitle = "Chat / Pairing (/mcremote pair NNN-NNN)",
                WelcomeFmt = "Welkom bij de .NET Sandbox! (v{0})",
                SnapshotFmt = "[Sync] Snapshot ontvangen ({0} regio's)",
                OriginSyncedFmt = "[Pairing] Oorsprong gesynchroniseerd: {0}",
                PairSucceededFmt = "[Gekoppeld] Code {0} goedgekeurd!",
                PairFailedFmt = "[Pairing mislukt] {0} (over: {1})",
                PairErrFormat = "Voer een 6-cijferige code NNN-NNN in",
                PairErrNotFound = "Pairing-code niet gevonden",
                PairErrExpired = "Code verlopen (120s)",
                PairErrRateLimited = "Te veel pogingen (even wachten)",
                PairErrDefault = "Mislukt",
                LocalChatPrefix = "[Lokaal] ",
                PairOfflineHint = "[Tip] Pairing werkt als je verbonden bent met de server.",
                PairAssist = "Commando",
                Send = "Stuur",
                ChatPlaceholder = "Bericht of /mcremote pair NNN-NNN",
                TouchOn = "Touch:AAN",
                TouchOff = "Touch:UIT",
                TouchFly = "Vliegen"
            },
            // Sv
            new LocaleStrings
            {
                Code = "sv",
                NativeName = "Svenska",
                Dirs = new[] { "N", "NO", "O", "SO", "S", "SV", "V", "NV" },
                LegsLabel = "Ben L",
                TargetLabel = "Mål +",
                SpeedFast = "Fart×2",
                SpeedNormal = "Fart×1",
                ExpandHide = "Dölj",
                ExpandInfo = "Info",
                Resync = "Resync",
                Fullscreen = "Helsk.",
                StatusLocalNoServer = "Lokal (ingen server)",
                StatusConnecting = "Ansluter...",
                StatusOnline = "Online (sync)",
                StatusOfflineLocal = "Offline (lokal)",
                StatusOfflineRetry = "Offline (försök)",
                StatusLocalDefault = "Lokal",
                PairUnpaired = "Ej parkopplad",
                PairPairedFmt = "Parkopplad ({0})",
                MoveFly = "Flyg",
                MoveWalk = "Gå",
                DetailFmt = "{0} | {1} | {2} blk | {3}",
                PlotBtnFmt = "Plot {0}",
                PlotBillboardFmt = "Plot {0} ({1}, {2}, {3})",
                LastBlock = "Senaste block",
                GlowOn = "Glöd:ON",
                GlowOff = "Glöd:OFF",
                KeysHide = "Tngnt▼",
                KeysShow = "Tngnt▲",
                Presets = new[] { "1:Pelare", "2:Vägg/Trappa", "3:38 block", "Start(R)" },
                TimePresets = new[] { "Morgon", "Mitt på dagen", "Kväll", "Natt" },
                Keybind1 = "Titta: Klicka i vyn (Esc: släpp/avsluta)",
                Keybind2 = "Flytta: WASD / Hoppa:Space / Återställ:R",
                Keybind3 = "Flyg: Space×2 (Upp:Space Ner:Shift) Av:Shift×2",
                Keybind4 = "Chatt: T eller /   Koord(Ben↔Mål): Q×2",
                ChatTitle = "Chatt / Pairing (/mcremote pair NNN-NNN)",
                WelcomeFmt = "Välkommen till .NET Sandbox! (v{0})",
                SnapshotFmt = "[Sync] Ögonblicksbild mottagen ({0} områden)",
                OriginSyncedFmt = "[Pairing] Startpunkt synkad till {0}",
                PairSucceededFmt = "[Parkopplad] Kod {0} godkänd!",
                PairFailedFmt = "[Pairing misslyckades] {0} (kvar: {1})",
                PairErrFormat = "Ange en 6-siffrig kod NNN-NNN",
                PairErrNotFound = "Koden hittades inte",
                PairErrExpired = "Koden har gått ut (120s)",
                PairErrRateLimited = "För många försök (vänta lite)",
                PairErrDefault = "Misslyckades",
                LocalChatPrefix = "[Lokalt] ",
                PairOfflineHint = "[Tips] Pairing fungerar när du är ansluten till servern.",
                PairAssist = "Kommando",
                Send = "Skicka",
                ChatPlaceholder = "Meddelande eller /mcremote pair NNN-NNN",
                TouchOn = "Touch:PÅ",
                TouchOff = "Touch:AV",
                TouchFly = "Flyg"
            },
            // PtBr
            new LocaleStrings
            {
                Code = "pt-BR",
                NativeName = "Português (Brasil)",
                Dirs = new[] { "N", "NE", "L", "SE", "S", "SO", "O", "NO" },
                LegsLabel = "Pernas L",
                TargetLabel = "Alvo +",
                SpeedFast = "Vel×2",
                SpeedNormal = "Vel×1",
                ExpandHide = "Ocultar",
                ExpandInfo = "Info",
                Resync = "Resync",
                Fullscreen = "Tela ch.",
                StatusLocalNoServer = "Local (sem servidor)",
                StatusConnecting = "Conectando...",
                StatusOnline = "Online (sync)",
                StatusOfflineLocal = "Offline (local)",
                StatusOfflineRetry = "Offline (tentando)",
                StatusLocalDefault = "Local",
                PairUnpaired = "Não pareado",
                PairPairedFmt = "Pareado ({0})",
                MoveFly = "Voar",
                MoveWalk = "Andar",
                DetailFmt = "{0} | {1} | {2} blk | {3}",
                PlotBtnFmt = "Plot {0}",
                PlotBillboardFmt = "Plot {0} ({1}, {2}, {3})",
                LastBlock = "Último bloco",
                GlowOn = "Brilho:ON",
                GlowOff = "Brilho:OFF",
                KeysHide = "Teclas▼",
                KeysShow = "Teclas▲",
                Presets = new[] { "1:Colunas", "2:Muro/Esc.", "3:38 blocos", "Origem(R)" },
                TimePresets = new[] { "Manhã", "Meio-dia", "Entardecer", "Noite" },
                Keybind1 = "Olhar: Clique na tela (Esc: soltar/sair)",
                Keybind2 = "Mover: WASD / Pular:Space / Início:R",
                Keybind3 = "Voar: Space×2 (Sobe:Space Desce:Shift) Off:Shift×2",
                Keybind4 = "Chat: T ou /   Coord(Pernas↔Alvo): Q×2",
                ChatTitle = "Chat / Pairing (/mcremote pair NNN-NNN)",
                WelcomeFmt = "Bem-vindo ao .NET Sandbox! (v{0})",
                SnapshotFmt = "[Sync] Snapshot recebido ({0} áreas)",
                OriginSyncedFmt = "[Pairing] Origem sincronizada em {0}",
                PairSucceededFmt = "[Pareado] Código {0} aprovado!",
                PairFailedFmt = "[Falha pairing] {0} (restam: {1})",
                PairErrFormat = "Digite um código NNN-NNN de 6 dígitos",
                PairErrNotFound = "Código não encontrado",
                PairErrExpired = "Código expirado (120s)",
                PairErrRateLimited = "Muitas tentativas (aguarde)",
                PairErrDefault = "Falhou",
                LocalChatPrefix = "[Local] ",
                PairOfflineHint = "[Dica] O pairing funciona quando conectado ao servidor.",
                PairAssist = "Comando",
                Send = "Enviar",
                ChatPlaceholder = "Mensagem ou /mcremote pair NNN-NNN",
                TouchOn = "Toque:ON",
                TouchOff = "Toque:OFF",
                TouchFly = "Voar"
            },
            // ZhTw (using glyphs verified in bundled NotoSansJP-Subset.ttf)
            new LocaleStrings
            {
                Code = "zh-TW",
                NativeName = "繁體中文",
                Dirs = new[] { "北", "東北", "東", "東南", "南", "西南", "西", "西北" },
                LegsLabel = "腿 L",
                TargetLabel = "目標 +",
                SpeedFast = "速度×2",
                SpeedNormal = "速度×1",
                ExpandHide = "收起",
                ExpandInfo = "展開",
                Resync = "重新同步",
                Fullscreen = "全螢幕",
                StatusLocalNoServer = "本機體驗（未指定同步伺服器）",
                StatusConnecting = "正在連線同步伺服器...",
                StatusOnline = "線上（自動同步中）",
                StatusOfflineLocal = "離線（可本機體驗）",
                StatusOfflineRetry = "離線（等待自動重連）",
                StatusLocalDefault = "本機體驗中",
                PairUnpaired = "未配對",
                PairPairedFmt = "已配對 ({0})",
                MoveFly = "飛行",
                MoveWalk = "步行",
                DetailFmt = "{0} | {1} | {2}個 | {3}",
                PlotBtnFmt = "區塊{0}",
                PlotBillboardFmt = "區塊{0} ({1}, {2}, {3})",
                LastBlock = "上一個方塊",
                GlowOn = "發光:ON",
                GlowOff = "發光:OFF",
                KeysHide = "操作▼",
                KeysShow = "操作▲",
                Presets = new[] { "1:列與柱", "2:牆・樓梯", "3:全部38種", "原點(R)" },
                TimePresets = new[] { "早晨", "正午", "黃昏", "夜晚" },
                Keybind1 = "視角: 點擊後滑鼠控制 (Esc: 解除/離開)",
                Keybind2 = "移動: WASD / 跳躍:Space / 重設:R",
                Keybind3 = "飛行: Space×2 (上:Space 下:Shift)  解除:Shift×2",
                Keybind4 = "聊天: T 或 /   座標(腿↔目標): Q×2",
                ChatTitle = "聊天 / 配對 (/mcremote pair NNN-NNN)",
                WelcomeFmt = "歡迎來到 .NET Sandbox！ (v{0})",
                SnapshotFmt = "[同步] 已接收世界快照 (區域 {0}件)",
                OriginSyncedFmt = "[配對] 已將原點同步至 {0}",
                PairSucceededFmt = "[配對成功] 已核准代碼 {0}！",
                PairFailedFmt = "[配對失敗] {0} (剩餘次數: {1})",
                PairErrFormat = "請輸入 NNN-NNN 的 6 位數代碼",
                PairErrNotFound = "找不到配對代碼",
                PairErrExpired = "配對代碼已過期（120秒）",
                PairErrRateLimited = "嘗試次數過多（請稍候）",
                PairErrDefault = "失敗",
                LocalChatPrefix = "[本機] ",
                PairOfflineHint = "[提示] 連線到同步伺服器後才能核准配對。",
                PairAssist = "輸入輔助",
                Send = "傳送",
                ChatPlaceholder = "訊息 或 /mcremote pair NNN-NNN",
                TouchOn = "觸控:開",
                TouchOff = "觸控:關",
                TouchFly = "飛行"
            },
            // ZhCn (using glyphs verified in bundled NotoSansJP-Subset.ttf)
            new LocaleStrings
            {
                Code = "zh-CN",
                NativeName = "简体中文",
                Dirs = new[] { "北", "东北", "东", "东南", "南", "西南", "西", "西北" },
                LegsLabel = "腿 L",
                TargetLabel = "目标 +",
                SpeedFast = "速度×2",
                SpeedNormal = "速度×1",
                ExpandHide = "收起",
                ExpandInfo = "展开",
                Resync = "重新同步",
                Fullscreen = "全屏",
                StatusLocalNoServer = "本地体验（未指定同步服务器）",
                StatusConnecting = "正在连接同步服务器...",
                StatusOnline = "在线（自动同步中）",
                StatusOfflineLocal = "离线（可本地体验）",
                StatusOfflineRetry = "离线（等待自动重连）",
                StatusLocalDefault = "本地体验中",
                PairUnpaired = "未配对",
                PairPairedFmt = "已配对 ({0})",
                MoveFly = "飞行",
                MoveWalk = "步行",
                DetailFmt = "{0} | {1} | {2}个 | {3}",
                PlotBtnFmt = "区块{0}",
                PlotBillboardFmt = "区块{0} ({1}, {2}, {3})",
                LastBlock = "上一个方块",
                GlowOn = "发光:ON",
                GlowOff = "发光:OFF",
                KeysHide = "操作▼",
                KeysShow = "操作▲",
                Presets = new[] { "1:列与柱", "2:墙・楼梯", "3:全部38种", "原点(R)" },
                TimePresets = new[] { "早晨", "正午", "黄昏", "夜晚" },
                Keybind1 = "视角: 点击后鼠标控制 (Esc: 解除/退出)",
                Keybind2 = "移动: WASD / 跳跃:Space / 重置:R",
                Keybind3 = "飞行: Space×2 (上:Space 下:Shift)  解除:Shift×2",
                Keybind4 = "聊天: T 或 /   坐标(腿↔目标): Q×2",
                ChatTitle = "聊天 / 配对 (/mcremote pair NNN-NNN)",
                WelcomeFmt = "欢迎来到 .NET Sandbox！ (v{0})",
                SnapshotFmt = "[同步] 已接收世界快照 (区域 {0}件)",
                OriginSyncedFmt = "[配对] 已将原点同步至 {0}",
                PairSucceededFmt = "[配对成功] 已批准代码 {0}！",
                PairFailedFmt = "[配对失败] {0} (剩余次数: {1})",
                PairErrFormat = "请输入 NNN-NNN 的 6 位代码",
                PairErrNotFound = "找不到配对代码",
                PairErrExpired = "配对代码已过期（120秒）",
                PairErrRateLimited = "尝试次数过多（请稍候）",
                PairErrDefault = "失败",
                LocalChatPrefix = "[本地] ",
                PairOfflineHint = "[提示] 连接到同步服务器后才能批准配对。",
                PairAssist = "输入辅助",
                Send = "发送",
                ChatPlaceholder = "消息 或 /mcremote pair NNN-NNN",
                TouchOn = "触控:开",
                TouchOff = "触控:关",
                TouchFly = "飞行"
            }
        };

        private static LocaleStrings Get(DemoLanguage lang)
        {
            int idx = (int)lang;
            if (idx < 0 || idx >= Table.Length) return Table[(int)DemoLanguage.En];
            return Table[idx];
        }

        internal static string LanguageCode(DemoLanguage lang) => Get(lang).Code;
        internal static string NativeLanguageName(DemoLanguage lang) => Get(lang).NativeName;
        internal static string LanguageButtonText(DemoLanguage lang, bool menuOpen)
            => $"{LanguageButtonLabel}: {NativeLanguageName(lang)} {(menuOpen ? "▲" : "▼")}";

        internal static bool TryParseLanguage(string raw, out DemoLanguage lang)
        {
            lang = DemoLanguage.En;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            string norm = raw.Trim().Replace('_', '-').ToLowerInvariant();
            if (norm == "ja-hira" || norm.StartsWith("ja-hira-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.JaHira;
                return true;
            }
            if (norm == "ja" || norm.StartsWith("ja-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.Ja;
                return true;
            }
            if (norm == "en" || norm.StartsWith("en-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.En;
                return true;
            }
            if (norm == "it" || norm.StartsWith("it-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.It;
                return true;
            }
            if (norm == "es" || norm.StartsWith("es-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.Es;
                return true;
            }
            if (norm == "fr" || norm.StartsWith("fr-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.Fr;
                return true;
            }
            if (norm == "de" || norm.StartsWith("de-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.De;
                return true;
            }
            if (norm == "nl" || norm.StartsWith("nl-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.Nl;
                return true;
            }
            if (norm == "sv" || norm.StartsWith("sv-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.Sv;
                return true;
            }
            if (norm == "pt" || norm.StartsWith("pt-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.PtBr;
                return true;
            }
            if (norm == "zh-tw" || norm == "zh-hk" || norm == "zh-mo" ||
                norm == "zh-hant" || norm.StartsWith("zh-hant-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.ZhTw;
                return true;
            }
            if (norm == "zh" || norm == "zh-cn" || norm == "zh-sg" ||
                norm == "zh-hans" || norm.StartsWith("zh-hans-", StringComparison.Ordinal))
            {
                lang = DemoLanguage.ZhCn;
                return true;
            }
            return false;
        }

        internal static DemoLanguage ResolveLanguage(string raw)
            => TryParseLanguage(raw, out DemoLanguage lang) ? lang : DemoLanguage.En;

        internal static string CoordTargetName(DemoLanguage lang, bool targetMode)
        {
            var s = Get(lang);
            return targetMode ? s.TargetLabel : s.LegsLabel;
        }

        internal static string CompassDir(DemoLanguage lang, int index)
        {
            string[] names = Get(lang).Dirs;
            return names[((index % 8) + 8) % 8];
        }

        internal static string TargetToggleButton(DemoLanguage lang, bool targetMode)
            => $"{CoordTargetName(lang, targetMode)}(Q×2)";

        internal static string SpeedButton(DemoLanguage lang, bool fast)
        {
            var s = Get(lang);
            return fast ? s.SpeedFast : s.SpeedNormal;
        }

        internal static string ExpandButton(DemoLanguage lang, bool expanded)
        {
            var s = Get(lang);
            return expanded ? s.ExpandHide : s.ExpandInfo;
        }

        internal static string ResyncButton(DemoLanguage lang) => Get(lang).Resync;
        internal static string FullscreenButton(DemoLanguage lang) => Get(lang).Fullscreen;

        internal static string SyncStatus(DemoLanguage lang, SyncStatusKind kind)
        {
            var s = Get(lang);
            switch (kind)
            {
                case SyncStatusKind.LocalNoServer: return s.StatusLocalNoServer;
                case SyncStatusKind.Connecting: return s.StatusConnecting;
                case SyncStatusKind.Online: return s.StatusOnline;
                case SyncStatusKind.OfflineLocalOk: return s.StatusOfflineLocal;
                case SyncStatusKind.OfflineReconnecting: return s.StatusOfflineRetry;
                default: return s.StatusLocalDefault;
            }
        }

        internal static string TopDetailLine(DemoLanguage lang, SyncStatusKind kind, string activeStreamId, int blockCount, bool isFlying)
        {
            var s = Get(lang);
            string statusText = SyncStatus(lang, kind);
            string pairTag = string.IsNullOrEmpty(activeStreamId)
                ? s.PairUnpaired
                : string.Format(s.PairPairedFmt, activeStreamId);
            string moveMode = isFlying ? s.MoveFly : s.MoveWalk;
            return string.Format(s.DetailFmt, statusText, pairTag, blockCount, moveMode);
        }

        internal static string PlotButtonLabel(DemoLanguage lang, int index)
            => string.Format(Get(lang).PlotBtnFmt, index);

        internal static string PlotBillboardLabel(DemoLanguage lang, int index, Vector3Int origin)
            => string.Format(Get(lang).PlotBillboardFmt, index, origin.x, origin.y, origin.z);

        internal static string LastBlockButton(DemoLanguage lang) => Get(lang).LastBlock;

        internal static string HighlightToggleButton(DemoLanguage lang, bool enabled)
        {
            var s = Get(lang);
            return enabled ? s.GlowOn : s.GlowOff;
        }

        internal static string KeybindToggleButton(DemoLanguage lang, bool expanded)
        {
            var s = Get(lang);
            return expanded ? s.KeysHide : s.KeysShow;
        }

        internal static string PresetButton(DemoLanguage lang, int index)
        {
            var presets = Get(lang).Presets;
            if (index >= 0 && index < presets.Length) return presets[index];
            return presets[presets.Length - 1];
        }

        internal static string TimePresetButton(DemoLanguage lang, int index)
        {
            var presets = Get(lang).TimePresets;
            if (index >= 0 && index < presets.Length) return presets[index];
            return presets[presets.Length - 1];
        }

        internal static string KeybindLine1(DemoLanguage lang) => Get(lang).Keybind1;
        internal static string KeybindLine2(DemoLanguage lang) => Get(lang).Keybind2;
        internal static string KeybindLine3(DemoLanguage lang) => Get(lang).Keybind3;
        internal static string KeybindLine4(DemoLanguage lang) => Get(lang).Keybind4;
        internal static string ChatTitle(DemoLanguage lang) => Get(lang).ChatTitle;

        internal static string WelcomeMessage(DemoLanguage lang, string version)
            => string.Format(Get(lang).WelcomeFmt, version);

        internal static string SnapshotReceivedMessage(DemoLanguage lang, int regionCount)
            => string.Format(Get(lang).SnapshotFmt, regionCount);

        internal static string OriginSyncedMessage(DemoLanguage lang, Vector3Int origin)
            => string.Format(Get(lang).OriginSyncedFmt, origin);

        internal static string PairSucceededMessage(DemoLanguage lang, string pairCode)
            => string.Format(Get(lang).PairSucceededFmt, pairCode);

        internal static string PairFailedMessage(DemoLanguage lang, string reason, int remaining)
            => string.Format(Get(lang).PairFailedFmt, FormatPairReason(lang, reason), remaining);

        private static string FormatPairReason(DemoLanguage lang, string reason)
        {
            var s = Get(lang);
            switch (reason)
            {
                case "invalid_pair_code_format": return s.PairErrFormat;
                case "invalid_pair_code": return s.PairErrNotFound;
                case "pair_code_expired": return s.PairErrExpired;
                case "rate_limited": return s.PairErrRateLimited;
                default: return string.IsNullOrEmpty(reason) ? s.PairErrDefault : reason;
            }
        }

        internal static string LocalChatPrefix(DemoLanguage lang) => Get(lang).LocalChatPrefix;
        internal static string PairOfflineHint(DemoLanguage lang) => Get(lang).PairOfflineHint;
        internal static string PairAssistButton(DemoLanguage lang) => Get(lang).PairAssist;
        internal static string SendButton(DemoLanguage lang) => Get(lang).Send;
        internal static string ChatPlaceholder(DemoLanguage lang) => Get(lang).ChatPlaceholder;
        internal static string TouchToggleButton(DemoLanguage lang, bool enabled)
        {
            var s = Get(lang);
            return enabled ? s.TouchOn : s.TouchOff;
        }
        internal static string TouchFlyButton(DemoLanguage lang) => Get(lang).TouchFly;

        internal static IEnumerable<string> EnumerateAllStringsForValidation()
        {
            yield return LanguageButtonLabel;
            foreach (var lang in AllLanguages)
            {
                yield return LanguageCode(lang);
                yield return NativeLanguageName(lang);
                yield return LanguageButtonText(lang, false);
                yield return LanguageButtonText(lang, true);
                for (int i = 0; i < 8; i++) yield return CompassDir(lang, i);
                yield return CoordTargetName(lang, false);
                yield return CoordTargetName(lang, true);
                yield return TargetToggleButton(lang, false);
                yield return TargetToggleButton(lang, true);
                yield return SpeedButton(lang, false);
                yield return SpeedButton(lang, true);
                yield return ExpandButton(lang, false);
                yield return ExpandButton(lang, true);
                yield return ResyncButton(lang);
                yield return FullscreenButton(lang);
                yield return SyncStatus(lang, SyncStatusKind.LocalOnly);
                yield return SyncStatus(lang, SyncStatusKind.LocalNoServer);
                yield return SyncStatus(lang, SyncStatusKind.Connecting);
                yield return SyncStatus(lang, SyncStatusKind.Online);
                yield return SyncStatus(lang, SyncStatusKind.OfflineLocalOk);
                yield return SyncStatus(lang, SyncStatusKind.OfflineReconnecting);
                yield return TopDetailLine(lang, SyncStatusKind.Online, "stream-1", 120, false);
                yield return TopDetailLine(lang, SyncStatusKind.OfflineReconnecting, string.Empty, 0, true);
                yield return PlotButtonLabel(lang, 0);
                yield return PlotBillboardLabel(lang, 0, Vector3Int.zero);
                yield return LastBlockButton(lang);
                yield return HighlightToggleButton(lang, true);
                yield return HighlightToggleButton(lang, false);
                yield return KeybindToggleButton(lang, true);
                yield return KeybindToggleButton(lang, false);
                for (int i = 0; i < 4; i++) yield return PresetButton(lang, i);
                for (int i = 0; i < 4; i++) yield return TimePresetButton(lang, i);
                yield return KeybindLine1(lang);
                yield return KeybindLine2(lang);
                yield return KeybindLine3(lang);
                yield return KeybindLine4(lang);
                yield return ChatTitle(lang);
                yield return WelcomeMessage(lang, "2400.3.0");
                yield return SnapshotReceivedMessage(lang, 1);
                yield return OriginSyncedMessage(lang, Vector3Int.zero);
                yield return PairSucceededMessage(lang, "123-456");
                yield return PairFailedMessage(lang, "invalid_pair_code_format", 2);
                yield return PairFailedMessage(lang, "invalid_pair_code", 1);
                yield return PairFailedMessage(lang, "pair_code_expired", 0);
                yield return PairFailedMessage(lang, "rate_limited", 0);
                yield return PairFailedMessage(lang, string.Empty, 0);
                yield return LocalChatPrefix(lang);
                yield return PairOfflineHint(lang);
                yield return PairAssistButton(lang);
                yield return SendButton(lang);
                yield return ChatPlaceholder(lang);
                yield return TouchToggleButton(lang, true);
                yield return TouchToggleButton(lang, false);
                yield return TouchFlyButton(lang);
            }
        }
    }
}
