using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;

namespace DirectionalNeedleStrike {
    internal static class DnsSettingsPanel {
        private const float Width = 490f;
        private const float Height = 387f;
        private const float BodyTop = 28f;
        private const int WindowId = 0x444E5308;
        private static readonly Vector2 DefaultPosition = new Vector2(35, 25);
        private static readonly string[] LanguageNames = { "简体中文", "English", "日本語", "한국어", "Español" };
        private static readonly string[] LanguageCodes = { "zh-CN", "en", "ja", "ko", "es" };
        private static readonly string[][] Text = {
            new[] { "方向蓄力斩 · 设置", "拖动标题栏移动 | F8 关闭 | 自动保存", "界面语言", "启用 Mod", "允许向上蓄力斩", "允许向下蓄力斩", "仅在空中允许向下蓄力斩", "详细日志（BepInEx）", "写入 Debug 日志文件", "显示屏幕方向提示", "关闭", "重置位置" },
            new[] { "Directional Needle Strike · Settings", "Drag the title bar | F8 to close | Auto-save", "Panel language", "Enable mod", "Enable upward charged slash", "Enable downward charged slash", "Downward slash requires being airborne", "Verbose logging (BepInEx)", "Write Debug log file", "Show on-screen direction text", "Close", "Reset position" },
            new[] { "方向付き溜め斬り · 設定", "タイトルバーで移動 | F8 で閉じる | 自動保存", "表示言語", "MOD を有効にする", "上方向の溜め斬りを有効にする", "下方向の溜め斬りを有効にする", "下方向の溜め斬りは空中のみ", "詳細ログ（BepInEx）", "デバッグログをファイルに書き込む", "画面に方向表示を出す", "閉じる", "位置をリセット" },
            new[] { "방향 모아 베기 · 설정", "제목 표시줄을 끌어 이동 | F8로 닫기 | 자동 저장", "표시 언어", "모드 사용", "위쪽 모아 베기 사용", "아래쪽 모아 베기 사용", "아래쪽 모아 베기는 공중에서만 허용", "상세 로그 (BepInEx)", "디버그 로그 파일 기록", "화면에 방향 표시", "닫기", "위치 초기화" },
            new[] { "Tajo cargado direccional · Ajustes", "Arrastra el título | F8 para cerrar | Guardado automático", "Idioma del panel", "Activar el mod", "Permitir tajo cargado hacia arriba", "Permitir tajo cargado hacia abajo", "Tajo hacia abajo solo en el aire", "Registro detallado (BepInEx)", "Escribir archivo de depuración", "Mostrar la dirección en pantalla", "Cerrar", "Restablecer posición" },
        };

        private static ConfigEntry<bool> debugFile;
        private static ConfigEntry<string> language, panelPosition;
        private static ConfigEntry<bool>[] entries;
        private static Vector2 requestedPosition = DefaultPosition;
        private static Vector2 scrollPosition;
        private static float windowWidth, windowHeight;
        private static bool didClose, positionDirty, resetRequested;
        private static GUI.WindowFunction drawWindow;
        private static Font panelFont;
        private static GUIStyle windowStyle, labelStyle, toggleStyle, buttonStyle, hintStyle;

        internal static void Bind(ConfigFile config) {
            debugFile = config.Bind("Diagnostics", "DebugFileLogging", false,
                "Append diagnostics to BepInEx/DirectionalNeedleStrike-debug.txt. Disabling this keeps the existing file and stops new entries.");
            language = config.Bind("Interface", "Language", "zh-CN", "Panel language: zh-CN, en, ja, ko or es.");
            panelPosition = config.Bind("Interface", "PanelPosition", "35,25", "Configuration panel position in screen pixels (x,y).");
            var position = panelPosition.Value.Split(',');
            int x, y;
            if (position.Length == 2 && int.TryParse(position[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x)
                    && int.TryParse(position[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y)) {
                requestedPosition = new Vector2(x, y);
            }
        }

        internal static bool ShouldWriteDebug() { return debugFile != null && debugFile.Value; }

        internal static void SavePosition() {
            if (!positionDirty || panelPosition == null) return;
            var position = Mathf.RoundToInt(requestedPosition.x).ToString(CultureInfo.InvariantCulture) + ","
                + Mathf.RoundToInt(requestedPosition.y).ToString(CultureInfo.InvariantCulture);
            if (panelPosition.Value != position) panelPosition.Value = position;
            positionDirty = false;
        }

        internal static bool Draw(ConfigEntry<bool> enabled, ConfigEntry<bool> up, ConfigEntry<bool> down,
                ConfigEntry<bool> downAir, ConfigEntry<bool> verbose, ConfigEntry<bool> showDirection) {
            if (entries == null) entries = new[] { enabled, up, down, downAir, verbose, debugFile, showDirection };
            if (drawWindow == null) drawWindow = new GUI.WindowFunction(DrawWindow);
            if (windowStyle == null) InitializeStyles();
            windowWidth = Mathf.Min(Width, Screen.width);
            windowHeight = Mathf.Min(Height, Screen.height);
            // Keep the preferred position across resolution changes; only clamp what we draw.
            var visible = ClampPosition(requestedPosition);
            var window = new Rect(visible.x, visible.y, windowWidth, windowHeight);
            var actual = GUI.Window(WindowId, window, drawWindow, Text[LanguageIndex()][0], windowStyle);
            if (resetRequested) {
                resetRequested = false;
                requestedPosition = DefaultPosition;
                scrollPosition = Vector2.zero;
                positionDirty = true;
                SavePosition();
            } else if (actual.position != visible) {
                requestedPosition = ClampPosition(actual.position);
                positionDirty = true;
            }
            if (positionDirty && !Input.GetMouseButton(0)) SavePosition();
            // Unity may dispatch the window callback after GUI.Window returns.
            if (!didClose) return false;
            didClose = false;
            return true;
        }

        private static Vector2 ClampPosition(Vector2 point) {
            return new Vector2(Mathf.Clamp(point.x, 0, Screen.width - windowWidth),
                Mathf.Clamp(point.y, 0, Screen.height - windowHeight));
        }

        private static int LanguageIndex() {
            var index = System.Array.IndexOf(LanguageCodes, language.Value);
            return index < 0 ? 0 : index;
        }

        private static void InitializeStyles() {
            var fonts = new[] { "Microsoft YaHei", "Yu Gothic", "Meiryo", "Malgun Gothic", "Microsoft JhengHei", "Noto Sans CJK SC", "Noto Sans CJK JP", "Noto Sans CJK KR", "Segoe UI" };
            var selected = new System.Collections.Generic.List<string>();
            var installed = Font.GetOSInstalledFontNames();
            foreach (var name in fonts) if (System.Array.IndexOf(installed, name) >= 0) selected.Add(name);
            if (selected.Count > 0) panelFont = Font.CreateDynamicFontFromOSFont(selected.ToArray(), 15);
            windowStyle = MakeStyle(GUI.skin.window, 16);
            labelStyle = MakeStyle(GUI.skin.label, 14);
            hintStyle = MakeStyle(GUI.skin.label, 14);
            hintStyle.wordWrap = true;
            toggleStyle = MakeStyle(GUI.skin.toggle, 15);
            toggleStyle.wordWrap = true;
            buttonStyle = MakeStyle(GUI.skin.button, 14);
        }

        private static GUIStyle MakeStyle(GUIStyle source, int size) {
            var style = new GUIStyle(source);
            if (panelFont != null) style.font = panelFont;
            style.fontSize = size;
            return style;
        }

        private static void DrawWindow(int id) {
            var current = LanguageIndex();
            var text = Text[current];
            var columns = windowWidth < 400 ? 3 : 5;
            var extra = columns == 3 ? 49 : 0;
            var bodyHeight = 312 + extra;
            var viewportHeight = windowHeight - BodyTop - 46;
            var scroll = viewportHeight < bodyHeight;
            var bodyWidth = windowWidth - (scroll ? 18 : 0);
            var viewport = new Rect(0, BodyTop, windowWidth, viewportHeight);
            if (scroll) scrollPosition = GUI.BeginScrollView(viewport, scrollPosition, new Rect(0, 0, bodyWidth, bodyHeight));
            else GUI.BeginGroup(viewport);
            var hintHeight = columns == 3 ? 44 : 24;
            var gridY = columns == 3 ? 72 : 52;
            var gridHeight = columns == 3 ? 57 : 28;
            GUI.Label(new Rect(18, 0, bodyWidth - 36, hintHeight), text[1], hintStyle);
            GUI.Label(new Rect(18, gridY - 25, bodyWidth - 36, 22), text[2], labelStyle);
            var grid = new Rect(18, gridY, bodyWidth - 36, gridHeight);
            var next = columns == 3 ? GUI.SelectionGrid(grid, current, LanguageNames, columns, buttonStyle)
                : GUI.Toolbar(grid, current, LanguageNames, buttonStyle);
            if (next >= 0 && next < LanguageCodes.Length && next != current) {
                language.Value = LanguageCodes[next];
                text = Text[next];
            }
            for (var i = 0; i < entries.Length; i++) {
                var entry = entries[i];
                var value = entry.Value;
                var set = GUI.Toggle(new Rect(19, 87 + extra + 31 * i, bodyWidth - 38, 29), value, text[i + 3], toggleStyle);
                if (set != value) entry.Value = set;
            }
            if (scroll) GUI.EndScrollView(); else GUI.EndGroup();
            var closeWidth = Mathf.Min(122, (windowWidth - 46) / 2);
            var resetWidth = Mathf.Min(164, windowWidth - 46 - closeWidth);
            if (GUI.Button(new Rect(18, windowHeight - 45, resetWidth, 31), text[11], buttonStyle)) resetRequested = true;
            if (GUI.Button(new Rect(windowWidth - 19 - closeWidth, windowHeight - 45, closeWidth, 31), text[10], buttonStyle)) didClose = true;
            GUI.DragWindow(new Rect(0, 0, windowWidth, 27));
        }
    }
}
