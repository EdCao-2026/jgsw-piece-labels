using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using HarmonyLib;

namespace JgswPieceLabels
{
    [BepInPlugin("com.xiaoqi.jgsw.piecelabels", "Jgsw Piece Labels", "1.12.0")]
    public class PieceLabelPlugin : BaseUnityPlugin
    {
        /// <summary>搜索框开着时，游戏本体的键盘逻辑要停掉，否则按键会触发“整块飞到料堆”</summary>
        public static bool SearchOpen;
        /// <summary>料堆快捷键（按键把块送进料堆）是否禁用</summary>
        public static bool PileKeysDisabled = true;
        private ConfigEntry<bool> _show;
        private ConfigEntry<KeyCode> _key;
        private ConfigEntry<int> _fontSize;
        private ConfigEntry<string> _color;
        private ConfigEntry<float> _offsetY;
        private ConfigEntry<bool> _onlyLoose;
        private ConfigEntry<bool> _debug;
        private ConfigEntry<bool> _autoClose;
        private ConfigEntry<float> _autoCloseDelay;
        private ConfigEntry<KeyCode> _pileKey;
        private ConfigEntry<bool> _pileKeysOff;

        private ConfigEntry<bool> _searchEnabled;
        private ConfigEntry<KeyCode> _searchKey;
        private ConfigEntry<bool> _moveCamera;
        private ConfigEntry<float> _highlightSeconds;
        private ConfigEntry<string> _highlightColor;
        private ConfigEntry<float> _noticeSeconds;
        private ConfigEntry<float> _noticeFade;
        private ConfigEntry<bool> _remember;
        private ConfigEntry<string> _lastQuery;

        private GUIStyle _style;
        private GUIStyle _bigStyle;
        private GUIStyle _uiStyle;
        private Color _col = Color.yellow;
        private Color _hlCol = Color.cyan;

        private List<Piece> _cache = new List<Piece>();
        // 每块显示用的编号：散块=自己，组根=最后进组那块的编号
        private Dictionary<Piece, string> _labelOf = new Dictionary<Piece, string>();
        // 每块当前是否“要画标签”（散块 或 组根）
        private Dictionary<Piece, bool> _drawIt = new Dictionary<Piece, bool>();
        // 组根 transform -> 最后进组那块的格坐标
        private Dictionary<Transform, Vector2Int> _lastJoined = new Dictionary<Transform, Vector2Int>();
        // 上一帧每块的父节点，用来发现“新拼进来”的块
        private Dictionary<Piece, Transform> _prevParent = new Dictionary<Piece, Transform>();

        private float _nextScan;
        private float _nextLabel;
        private float _nextDebug;
        private float _closeAt;
        private int _openedFrame = -1;
        private string _toast = "";
        private string _notice = "";
        private float _noticeStart;
        private float _noticeUntil;
        private GUIStyle _noticeStyle;
        private bool _debugNoticeShown;
        private float _toastUntil;
        private int _dbgFree, _dbgGroup, _dbgGroupWithRec, _dbgAttached;

        private bool _searchOpen;
        private string _query = "";
        private string _feedback = "";
        private float _feedbackUntil;
        private Piece _target;
        private float _targetUntil;
        private bool _cursorSaved;
        private CursorLockMode _savedLock;
        private bool _savedVisible;

        private void Awake()
        {
            _show = Config.Bind("General", "Enabled", true, "启动时是否显示标记");
            _key = Config.Bind("General", "ToggleKey", KeyCode.F8, "开关热键");
            _debug = Config.Bind("General", "Debug", false, "诊断：每 3 秒把统计写进日志");
            _pileKey = Config.Bind("Hotkeys", "PileKeys", KeyCode.F9, "料堆快捷键开关热键");
            _pileKeysOff = Config.Bind("Hotkeys", "PileKeysDisabled", true, "启动时是否禁用料堆快捷键");
            _autoClose = Config.Bind("Search", "AutoCloseAfterSearch", true, "回车搜索后自动收起输入层");
            _autoCloseDelay = Config.Bind("Search", "AutoCloseDelay", 0f, "自动收起前的延迟（秒）");
            _offsetY = Config.Bind("Display", "OffsetY", 0.55f, "标签相对零件中心的高度（世界单位）");
            _fontSize = Config.Bind("Display", "FontSize", 11, "字号");
            _color = Config.Bind("Display", "Color", "yellow", "颜色：yellow/white/cyan/red/#RRGGBB");
            _onlyLoose = Config.Bind("Display", "OnlyLoose", false, "true=隐藏已拼好的块（默认 false：拼好后整组显示最后进组那块）");

            _searchEnabled = Config.Bind("Search", "Enabled", true, "启用搜索（热键呼出输入框）");
            _searchKey = Config.Bind("Search", "Key", KeyCode.Return, "搜索热键（回车呼出）");
            _moveCamera = Config.Bind("Search", "MoveCamera", true, "找到后把镜头移到该零件");
            _highlightSeconds = Config.Bind("Search", "HighlightSeconds", 6f, "高亮持续秒数");
            _highlightColor = Config.Bind("Search", "HighlightColor", "cyan", "高亮颜色");
            _noticeSeconds = Config.Bind("Notice", "Seconds", 6f, "搜索提示显示时长（秒）");
            _noticeFade = Config.Bind("Notice", "FadeSeconds", 0.8f, "淡出时长（秒）");
            _remember = Config.Bind("Search", "RememberLast", true, "记住上次输入，下次呼出时预填");
            _lastQuery = Config.Bind("Search", "LastQuery", "", "上次输入的格号（自动保存）");

            _col = ParseColor(_color.Value, Color.yellow);
            _hlCol = ParseColor(_highlightColor.Value, Color.cyan);

            _style = new GUIStyle();
            _style.alignment = TextAnchor.MiddleCenter;
            _style.fontSize = _fontSize.Value;
            _style.fontStyle = FontStyle.Bold;

            _bigStyle = new GUIStyle();
            _bigStyle.alignment = TextAnchor.MiddleCenter;
            _bigStyle.fontSize = 22;
            _bigStyle.fontStyle = FontStyle.Bold;

            _uiStyle = new GUIStyle();
            _uiStyle.alignment = TextAnchor.MiddleLeft;
            _uiStyle.fontSize = 18;

            _noticeStyle = new GUIStyle();
            _noticeStyle.alignment = TextAnchor.MiddleCenter;
            _noticeStyle.fontSize = 28;
            _noticeStyle.fontStyle = FontStyle.Bold;

            try { new Harmony("com.xiaoqi.jgsw.piecelabels").PatchAll(typeof(PieceLabelPlugin).Assembly); Logger.LogInfo("键盘抑制补丁已挂上"); }
            catch (Exception ex) { Logger.LogWarning("键盘抑制补丁挂载失败：" + ex.Message); }
            PileKeysDisabled = _pileKeysOff.Value;
            Logger.LogInfo("Jgsw Piece Labels v1.12 已加载：标记 " + _key.Value + "，搜索 " + _searchKey.Value + "，料堆键开关 " + _pileKey.Value + "（当前 " + (PileKeysDisabled ? "禁用" : "启用") + "）");
        }

        private static Color ParseColor(string s, Color def)
        {
            if (string.IsNullOrEmpty(s)) return def;
            string t = s.Trim().ToLowerInvariant();
            if (t == "yellow") return Color.yellow;
            if (t == "white") return Color.white;
            if (t == "cyan") return Color.cyan;
            if (t == "red") return Color.red;
            if (t == "green") return Color.green;
            Color c;
            if (ColorUtility.TryParseHtmlString(s, out c)) return c;
            return def;
        }

        private void Update()
        {
            if (_show != null && Input.GetKeyDown(_key.Value))
            {
                _show.Value = !_show.Value;
            }
            // 只在关闭状态按回车才呼出；搜索框开着时回车交给 HandleSearchInput 去“查找并收框”
            if (_searchEnabled.Value && !_searchOpen && Input.GetKeyDown(_searchKey.Value))
            {
                OpenSearch();
            }
            if (Input.GetKeyDown(_pileKey.Value))
            {
                PileKeysDisabled = !PileKeysDisabled;
                _pileKeysOff.Value = PileKeysDisabled;
                _toast = PileKeysDisabled ? "料堆快捷键已关闭（F10 开启）" : "料堆快捷键已开启（F10 关闭）";
                _toastUntil = Time.time + 4.0f;
                Logger.LogInfo("料堆快捷键 -> " + (PileKeysDisabled ? "禁用" : "启用"));
            }
            if (_searchOpen) HandleSearchInput();
            if (_searchOpen && _closeAt > 0f && Time.time >= _closeAt) CloseSearch();

            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 1.0f;
                Piece[] found = UnityEngine.Object.FindObjectsOfType<Piece>();
                _cache = new List<Piece>(found);
            }
            if (Time.time >= _nextLabel)
            {
                _nextLabel = Time.time + 0.4f;
                RebuildLabels();
                if (_style != null) _style.fontSize = _fontSize.Value;
                _col = ParseColor(_color.Value, Color.yellow);
                _hlCol = ParseColor(_highlightColor.Value, Color.cyan);
            }
            if (_debug.Value && Time.time >= _nextDebug)
            {
                _nextDebug = Time.time + 3f;
                Logger.LogInfo("扫描: 总 " + _cache.Count + "，散块 " + _dbgFree + "，组 " + _dbgGroup + "（有最后进组记录 " + _dbgGroupWithRec + "），已吸附 " + _dbgAttached);
            }
        }

        /// <summary>
        /// 重建标签：
        ///  - 散块（没吸附、组里只有自己）→ 标自己
        ///  - 组根（没吸附、含多块）→ 标“最后进组那块”的编号
        ///  - 已被吸附的块 → 不单独标（整组由组根出一个标签）
        /// </summary>
        private void RebuildLabels()
        {
            _labelOf.Clear();
            _drawIt.Clear();
            _dbgFree = 0; _dbgGroup = 0; _dbgGroupWithRec = 0; _dbgAttached = 0;

            for (int i = 0; i < _cache.Count; i++)
            {
                Piece pc = _cache[i];
                if (pc == null) continue;

                // 发现“刚拼进来”的块：父节点从 null 变成某个块
                Transform pp = pc.transform.parent;
                Transform prev;
                bool had = _prevParent.TryGetValue(pc, out prev);
                if (had && pp != null && prev == null)
                {
                    Transform rootT = pc.transform.root;
                    if (rootT != null) _lastJoined[rootT] = pc.position;
                }
                _prevParent[pc] = pp;

                if (pc.attached != null)
                {
                    _dbgAttached++;
                    _drawIt[pc] = false;
                    continue;
                }

                Piece[] kids = pc.GetComponentsInChildren<Piece>(true);
                bool isGroup = kids != null && kids.Length > 1;
                if (isGroup)
                {
                    _dbgGroup++;
                    Vector2Int lp;
                    if (_lastJoined.TryGetValue(pc.transform, out lp))
                    {
                        _dbgGroupWithRec++;
                        _labelOf[pc] = lp.x + "-" + lp.y;
                    }
                    else
                    {
                        Vector2Int own = pc.position;
                        _labelOf[pc] = own.x + "-" + own.y;
                    }
                    _drawIt[pc] = true;
                }
                else
                {
                    _dbgFree++;
                    Vector2Int own = pc.position;
                    _labelOf[pc] = own.x + "-" + own.y;
                    _drawIt[pc] = true;
                }
            }

            // 清掉已销毁对象留下的记录
            List<Transform> dead = null;
            foreach (KeyValuePair<Transform, Vector2Int> kv in _lastJoined)
            {
                if (kv.Key == null) { if (dead == null) dead = new List<Transform>(); dead.Add(kv.Key); }
            }
            if (dead != null) for (int i = 0; i < dead.Count; i++) _lastJoined.Remove(dead[i]);
            if (_prevParent.Count > _cache.Count * 2 + 64)
            {
                List<Piece> stale = new List<Piece>();
                foreach (KeyValuePair<Piece, Transform> kv in _prevParent)
                    if (kv.Key == null) stale.Add(kv.Key);
                for (int i = 0; i < stale.Count; i++) _prevParent.Remove(stale[i]);
            }
        }

        private void OpenSearch()
        {
            _searchOpen = true;
            SearchOpen = true;
            _openedFrame = Time.frameCount;
            _query = (_remember.Value && _lastQuery.Value != null) ? _lastQuery.Value : "";
            _feedback = "输入 列-行（如 12-34），回车定位，Esc 关闭";
            _feedbackUntil = Time.time + 8f;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                _cursorSaved = true;
                _savedLock = Cursor.lockState;
                _savedVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void CloseSearch()
        {
            _searchOpen = false;
            SearchOpen = false;
            _closeAt = 0f;
            _query = "";
            if (_cursorSaved)
            {
                Cursor.lockState = _savedLock;
                Cursor.visible = _savedVisible;
                _cursorSaved = false;
            }
        }

        private void HandleSearchInput()
        {
            if (Time.frameCount == _openedFrame) return;   // 呼出搜索框的那个回车不算输入
            string s = Input.inputString;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\b')
                {
                    if (_query.Length > 0) _query = _query.Substring(0, _query.Length - 1);
                }
                else if ((c >= '0' && c <= '9') || c == '-')
                {
                    if (_query.Length < 12) _query += c;
                }
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                Logger.LogInfo("回车：执行查找并收框");
                DoSearch();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) CloseSearch();
        }

        private void DoSearch()
        {
            try
            {
                DoSearchCore();
            }
            finally
            {
                FinishAutoClose();
            }
        }

        private void FinishAutoClose()
        {
            if (!_autoClose.Value) return;
            float d = _autoCloseDelay.Value;
            if (d <= 0.001f) CloseSearch();          // 立即收框，键盘当场交还
            else _closeAt = Time.time + d;
        }

        private void DoSearchCore()
        {
            string q = _query.Trim();
            if (_remember.Value)
            {
                _lastQuery.Value = q;   // 落进 cfg，重启游戏也在
            }
            string[] parts = q.Split('-');
            int gx, gy;
            if (parts.Length != 2 || !int.TryParse(parts[0], out gx) || !int.TryParse(parts[1], out gy))
            {
                _feedback = "格式不对，要写成 列-行，例如 12-34";
                _feedbackUntil = Time.time + 4f;
                ShowNotice("格式不对，要写成 列-行，例如 12-34");
                return;
            }
            if (_cache == null || _cache.Count == 0)
            {
                _feedback = "还没扫描到零件，稍等一下再按回车";
                _feedbackUntil = Time.time + 3f;
                return;
            }
            // 先按显示编号找（组也行）；找不到再按真实格号找
            Piece hit = null;
            string want = gx + "-" + gy;
            for (int i = 0; i < _cache.Count; i++)
            {
                Piece pc = _cache[i];
                if (pc == null) continue;
                string lab;
                bool draw;
                if (!_drawIt.TryGetValue(pc, out draw) || !draw) continue;
                if (_labelOf.TryGetValue(pc, out lab) && lab == want) { hit = pc; break; }
            }
            if (hit == null)
            {
                for (int i = 0; i < _cache.Count; i++)
                {
                    Piece pc = _cache[i];
                    if (pc == null) continue;
                    Vector2Int p = pc.position;
                    if (p.x == gx && p.y == gy) { hit = pc; break; }
                }
            }
            if (hit == null)
            {
                _target = null;
                _feedback = "没找到 " + want + "，检查一下编号（列在前，行在后）";
                _feedbackUntil = Time.time + 4f;
                ShowNotice("没找到 " + want + "");
                return;
            }
            bool drawn = false;
            _drawIt.TryGetValue(hit, out drawn);
            if (hit.attached != null || !drawn)
            {
                _target = null;
                _feedback = want + " 已经拼上了";
                _feedbackUntil = Time.time + 4f;
                ShowNotice(want + " 已经拼上了");
                return;
            }
            _target = hit;
            _targetUntil = Time.time + _highlightSeconds.Value;
            _feedback = "找到 " + want + "，已高亮";
            _feedbackUntil = Time.time + 4f;
            if (_autoClose.Value) _closeAt = Time.time + Mathf.Max(0f, _autoCloseDelay.Value);
            if (_moveCamera.Value) MoveCameraTo(hit.transform.position);
        }

        private void MoveCameraTo(Vector3 target)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = cam.transform.forward;
            if (Mathf.Abs(fwd.y) < 0.001f) return;
            float t = -cam.transform.position.y / fwd.y;
            if (t <= 0f) return;
            Vector3 pivot = cam.transform.position + fwd * t;
            Vector3 delta = target - pivot;
            delta.y = 0f;
            cam.transform.position = cam.transform.position + delta;
        }

        private void OnGUI()
        {
            DrawNotice();
            DrawToast();
            DrawLabels();
            DrawSearchUI();
            DrawHighlight();
        }

        private void DrawLabels()
        {
            if (_show == null || !_show.Value || _cache == null || _cache.Count == 0) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            if (_style == null) _style = new GUIStyle { alignment = TextAnchor.MiddleCenter };

            GUIStyle st = _style;
            st.normal.textColor = _col;
            st.hover.textColor = _col;
            st.active.textColor = _col;
            st.fontSize = _fontSize.Value;

            float off = _offsetY.Value;
            for (int k = 0; k < _cache.Count; k++)
            {
                Piece pc = _cache[k];
                if (pc == null) continue;
                bool draw;
                if (!_drawIt.TryGetValue(pc, out draw) || !draw) continue;
                if (pc == _target) continue;
                if (_onlyLoose.Value && pc.attached != null) continue;
                string label;
                if (!_labelOf.TryGetValue(pc, out label) || label == null) continue;
                Vector3 wp = pc.transform.position + Vector3.up * off;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0f) continue;
                float x = sp.x;
                float y = Screen.height - sp.y;
                if (x < -50f || x > Screen.width + 50f || y < -50f || y > Screen.height + 50f) continue;
                GUIContent gc = new GUIContent(label);
                Vector2 sz = st.CalcSize(gc);
                GUI.Label(new Rect(x - sz.x * 0.5f - 3f, y - sz.y - 2f, sz.x + 6f, sz.y + 2f), gc, st);
            }
        }

        private void DrawHighlight()
        {
            if (_target == null) return;
            if (Time.time > _targetUntil) { _target = null; return; }
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(_target.transform.position);
            if (sp.z <= 0f) return;
            float x = sp.x;
            float y = Screen.height - sp.y;
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 8f);
            Color c = _hlCol;
            c.a = pulse;

            float r = 46f + 10f * pulse;
            float len = 18f;
            float w = 4f;
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x - r, y - r, len, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - r, y - r, w, len), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + r - len, y - r, len, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + r, y - r, w, len), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - r, y + r, len, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - r, y + r - len, w, len), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + r - len, y + r, len, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + r, y + r - len, w, len), Texture2D.whiteTexture);

            float ay = y - r - 26f;
            for (int i = 0; i < 5; i++)
            {
                GUI.DrawTexture(new Rect(x - (12f - i * 2f), ay + i * 5f, (12f - i * 2f) * 2f, 5f), Texture2D.whiteTexture);
            }
            GUI.color = old;

            Vector2Int p = _target.position;
            _bigStyle.normal.textColor = c;
            GUI.Label(new Rect(x - 120f, y + r + 6f, 240f, 30f), p.x + "-" + p.y, _bigStyle);
        }

        private void ShowNotice(string text)
        {
            _notice = text;
            _noticeStart = Time.time;
            _noticeUntil = Time.time + Mathf.Max(0.5f, _noticeSeconds.Value);
            Logger.LogInfo("提示: " + text);
        }

        private void DrawNotice()
        {
            if (string.IsNullOrEmpty(_notice) || Time.time > _noticeUntil) return;
            float total = _noticeUntil - _noticeStart;
            float fade = Mathf.Max(0.01f, _noticeFade.Value);
            float remain = _noticeUntil - Time.time;
            float alpha = remain < fade ? Mathf.Clamp01(remain / fade) : 1f;

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.62f * alpha);
            float w = Mathf.Min(Screen.width - 80f, 720f);
            float h = 62f;
            float x = (Screen.width - w) * 0.5f;
            float y = 120f;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = old;

            Color tc = new Color(1f, 0.92f, 0.45f, alpha);
            _noticeStyle.normal.textColor = tc;
            _noticeStyle.fontSize = Mathf.Max(16, (int)(24 + 6 * alpha));
            GUI.Label(new Rect(x, y + 8f, w, h), _notice, _noticeStyle);
        }

        private void DrawToast()
        {
            if (_toast == "" || Time.time > _toastUntil) return;
            float w = 420f, h = 44f;
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height - 120f;
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = old;
            _uiStyle.normal.textColor = new Color(1f, 0.9f, 0.4f);
            _uiStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(x, y + 6f, w, h), _toast, _uiStyle);
            _uiStyle.alignment = TextAnchor.MiddleLeft;
        }

        private void DrawSearchUI()
        {
            if (!_searchOpen) return;
            Event e = Event.current;
            if (e != null && (e.type == EventType.KeyDown || e.type == EventType.KeyUp)) e.Use();
            float w = 520f;
            float x = (Screen.width - w) * 0.5f;
            float y = 60f;
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.DrawTexture(new Rect(x, y, w, 86f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            _uiStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(x + 14f, y + 8f, w - 28f, 34f), "找零件（列-行）：" + _query + "▌", _uiStyle);
            _uiStyle.normal.textColor = new Color(0.8f, 0.85f, 0.9f);
            GUI.Label(new Rect(x + 14f, y + 46f, w - 28f, 30f), _feedback, _uiStyle);
        }
    }

    // ---- 搜索框打开时冻结游戏键盘逻辑（否则按数字会把整块送到料堆/移动镜头） ----
    [HarmonyPatch(typeof(PlayerHand), "Update")]
    internal static class PatchPlayerHandUpdate
    {
        private static bool Prefix()
        {
            return !PieceLabelPlugin.SearchOpen;
        }
    }

    [HarmonyPatch(typeof(CameraMover), "Update")]
    internal static class PatchCameraMoverUpdate
    {
        private static bool Prefix()
        {
            return !PieceLabelPlugin.SearchOpen;
        }
    }

    // ---- 料堆快捷键：按键把块送进料堆（SendToPile / Pile.Move） ----
    [HarmonyPatch(typeof(HoldableObject), "SendToPile")]
    internal static class PatchSendToPile
    {
        private static bool Prefix()
        {
            return !PieceLabelPlugin.PileKeysDisabled;
        }
    }

    [HarmonyPatch(typeof(Pile), "Move")]
    internal static class PatchPileMove
    {
        private static bool Prefix()
        {
            return !PieceLabelPlugin.PileKeysDisabled;
        }
    }
}
