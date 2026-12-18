using UnityEngine;

namespace ExcavatorSim
{
    /// <summary>
    /// Modern AAA / GTA-6-inspired operator HUD:
    /// - Large, crisp, shadow-backed bottom-right key prompts with white-bordered keycap badges
    ///   and clean horizontal divider above the vehicle title (toggle with [F1])
    /// - Optional top-right telemetry panel ([F3]) and Pause menu ([Esc])
    /// </summary>
    public class ExcavatorHud : MonoBehaviour
    {
        public ExcavatorController excavator;
        public ExcavatorCameraController cameraController;
        public ExcavatorLighting lighting;
        public ExcavatorAudio audioSystem;

        public bool showHelp = true;
        public bool showDiagnostics = false;

        private float _smoothedFps = 60f;
        private GUIStyle _boxStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _textStyle;
        private GUIStyle _promptLabelStyle;
        private GUIStyle _promptShadowStyle;
        private GUIStyle _keycapStyle;
        private GUIStyle _keycapActiveStyle;
        private GUIStyle _footerTitleStyle;
        private GUIStyle _footerShadowStyle;
        private GUIStyle _subStatusStyle;
        private GUIStyle _subStatusShadowStyle;

        private Texture2D _panelTex;
        private Texture2D _whiteTex;
        private Texture2D _keycapTex;
        private Texture2D _keycapActiveTex;
        private Font _cjkFont;
        private int _lastFontScaleH;

        private void Awake()
        {
            if (excavator == null) excavator = FindAnyObjectByType<ExcavatorController>();
            if (cameraController == null) cameraController = FindAnyObjectByType<ExcavatorCameraController>();
            if (lighting == null) lighting = FindAnyObjectByType<ExcavatorLighting>();
            if (audioSystem == null) audioSystem = FindAnyObjectByType<ExcavatorAudio>();
        }

        private void OnDestroy()
        {
            if (_panelTex != null) Destroy(_panelTex);
            if (_whiteTex != null) Destroy(_whiteTex);
            if (_keycapTex != null) Destroy(_keycapTex);
            if (_keycapActiveTex != null) Destroy(_keycapActiveTex);
            if (_cjkFont != null) Destroy(_cjkFont);
        }

        private void Update()
        {
            if (ExcavatorInput.GetHelpToggleDown())
                showHelp = !showHelp;
            if (ExcavatorInput.GetDiagnosticsToggleDown())
                showDiagnostics = !showDiagnostics;

            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f)
                _smoothedFps = Mathf.Lerp(_smoothedFps, 1f / dt, 0.08f);
        }

        private void EnsureStyles()
        {
            int sh = Mathf.Max(480, Screen.height);
            if (_promptLabelStyle != null && Mathf.Abs(sh - _lastFontScaleH) < 40) return;
            _lastFontScaleH = sh;

            float scale = Mathf.Clamp(sh / 1080f, 0.78f, 1.35f);
            int promptSize = Mathf.RoundToInt(21f * scale);
            int keySize = Mathf.RoundToInt(17f * scale);
            int footerSize = Mathf.RoundToInt(23f * scale);
            int subSize = Mathf.RoundToInt(15f * scale);

            if (_panelTex == null) _panelTex = MakeTex(new Color(0.06f, 0.07f, 0.09f, 0.78f));
            if (_whiteTex == null) _whiteTex = MakeTex(Color.white);
            if (_keycapTex == null) _keycapTex = MakeBorderedTex(64, 36, new Color(0.08f, 0.09f, 0.11f, 0.72f), new Color(1f, 1f, 1f, 0.95f), 2);
            if (_keycapActiveTex == null) _keycapActiveTex = MakeBorderedTex(64, 36, new Color(0.95f, 0.72f, 0.12f, 0.92f), new Color(1f, 0.95f, 0.75f, 1f), 2);
            if (_cjkFont == null)
                _cjkFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "SimHei" }, 22);

            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                font = _cjkFont,
                normal = { background = _panelTex, textColor = Color.white },
                padding = new RectOffset(14, 14, 12, 12)
            };

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = _cjkFont,
                fontSize = Mathf.RoundToInt(16f * scale),
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.98f, 0.78f, 0.18f) }
            };

            _textStyle = new GUIStyle(GUI.skin.label)
            {
                font = _cjkFont,
                fontSize = Mathf.RoundToInt(14f * scale),
                normal = { textColor = new Color(0.93f, 0.94f, 0.96f) }
            };

            _promptLabelStyle = new GUIStyle(GUI.skin.label)
            {
                font = _cjkFont,
                fontSize = promptSize,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = Color.white }
            };

            _promptShadowStyle = new GUIStyle(_promptLabelStyle)
            {
                normal = { textColor = new Color(0f, 0f, 0f, 0.85f) }
            };

            _keycapStyle = new GUIStyle(GUI.skin.box)
            {
                font = _cjkFont,
                fontSize = keySize,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(6, 6, 6, 6),
                padding = new RectOffset(10, 10, 3, 3),
                normal = { background = _keycapTex, textColor = Color.white }
            };

            _keycapActiveStyle = new GUIStyle(_keycapStyle)
            {
                normal = { background = _keycapActiveTex, textColor = new Color(0.07f, 0.07f, 0.08f) }
            };

            _footerTitleStyle = new GUIStyle(GUI.skin.label)
            {
                font = _cjkFont,
                fontSize = footerSize,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = Color.white }
            };

            _footerShadowStyle = new GUIStyle(_footerTitleStyle)
            {
                normal = { textColor = new Color(0f, 0f, 0f, 0.88f) }
            };

            _subStatusStyle = new GUIStyle(GUI.skin.label)
            {
                font = _cjkFont,
                fontSize = subSize,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.98f, 0.80f, 0.22f) }
            };

            _subStatusShadowStyle = new GUIStyle(_subStatusStyle)
            {
                normal = { textColor = new Color(0f, 0f, 0f, 0.85f) }
            };
        }

        private static Texture2D MakeTex(Color col)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, col);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeBorderedTex(int w, int h, Color fill, Color border, int bw)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isCorner = (x < 2 || x >= w - 2) && (y < 2 || y >= h - 2);
                    if (isCorner)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    bool isBorder = x < bw || x >= w - bw || y < bw || y >= h - bw;
                    tex.SetPixel(x, y, isBorder ? border : fill);
                }
            }
            tex.Apply();
            return tex;
        }

        private void DrawShadowLabel(Rect r, string text, GUIStyle main, GUIStyle shadow)
        {
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, shadow);
            GUI.Label(r, text, main);
        }

        private void DrawPromptRow(float rightX, float y, float rowH, string actionLabel, string keyText, bool highlight = false)
        {
            GUIStyle keyStyle = highlight ? _keycapActiveStyle : _keycapStyle;
            Vector2 keySize = keyStyle.CalcSize(new GUIContent(keyText));
            float keyW = Mathf.Max(rowH * 1.15f, keySize.x + 12f);
            float keyH = rowH * 0.88f;
            float keyX = rightX - keyW;
            float keyY = y + (rowH - keyH) * 0.5f;

            GUI.Box(new Rect(keyX, keyY, keyW, keyH), keyText, keyStyle);

            float labelW = 360f;
            Rect labelRect = new Rect(keyX - labelW - 12f, y, labelW, rowH);
            DrawShadowLabel(labelRect, actionLabel, _promptLabelStyle, _promptShadowStyle);
        }

        private void OnGUI()
        {
            if (excavator == null) return;
            EnsureStyles();

            float scale = Mathf.Clamp(Screen.height / 1080f, 0.78f, 1.35f);
            float margin = 26f * scale;

            // Bottom-right GTA-6-style floating key prompts ([F1] toggle)
            if (showHelp)
            {
                float rowH = 34f * scale;
                float gap = 5f * scale;
                float rightX = Screen.width - margin;

                string camName = cameraController != null && cameraController.Mode == ExcavatorCameraController.CameraMode.Cab ? "驾驶室视角" : "外部环绕视角";
                string modeStr = excavator.IsBraking ? "制动" : (excavator.IsCreeping ? "低速精控" : "正常行走");
                bool lightsOn = lighting != null && lighting.workLightsOn;
                bool beaconOn = lighting != null && lighting.beaconActive;
                bool muted = audioSystem != null && audioSystem.IsMuted;

                // Bottom vehicle title & live status below white divider
                float subH = 22f * scale;
                float titleH = 30f * scale;
                float subY = Screen.height - margin - subH;
                float titleY = subY - titleH + 2f;
                float lineY = titleY - 8f * scale;

                string statusLine = $"{camName}  •  {modeStr}  •  [F1] 隐藏  [F3] 遥测  [Esc] 暂停";
                DrawShadowLabel(new Rect(rightX - 480f, subY, 480f, subH), statusLine, _subStatusStyle, _subStatusShadowStyle);
                DrawShadowLabel(new Rect(rightX - 360f, titleY, 360f, titleH), "CAT 320 液压挖掘机", _footerTitleStyle, _footerShadowStyle);

                // Crisp horizontal white divider line (matching GTA 6 bottom-right divider)
                float lineW = 320f * scale;
                Color prevCol = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.65f);
                GUI.DrawTexture(new Rect(rightX - lineW + 1f, lineY + 1f, lineW, 2f), _whiteTex);
                GUI.color = new Color(1f, 1f, 1f, 0.92f);
                GUI.DrawTexture(new Rect(rightX - lineW, lineY, lineW, 2f), _whiteTex);
                GUI.color = prevCol;

                // Stack action prompts upward from the divider line
                float y = lineY - 10f * scale - rowH;
                DrawPromptRow(rightX, y, rowH, muted ? "音效（已静音）" : "音效（开启）", "M", !muted); y -= rowH + gap;
                DrawPromptRow(rightX, y, rowH, beaconOn ? "车顶旋转灯（开）" : "车顶旋转灯（关）", "B", beaconOn); y -= rowH + gap;
                DrawPromptRow(rightX, y, rowH, lightsOn ? "照明与尾灯（开）" : "照明与尾灯（关）", "L", lightsOn); y -= rowH + gap;
                DrawPromptRow(rightX, y, rowH, "切换视角 / 环绕镜头", "V / 右键"); y -= rowH + gap;
                DrawPromptRow(rightX, y, rowH, "制动 / 低速 / 重置", "Space / Shift / BS"); y -= rowH + gap;
                DrawPromptRow(rightX, y, rowH, "铲斗卸斗 / 收斗", "Y / H"); y -= rowH + gap;
                DrawPromptRow(rightX, y, rowH, "斗杆外伸 / 内收", "T / G"); y -= rowH + gap;
                DrawPromptRow(rightX, y, rowH, "动臂抬升 / 下放", "R / F"); y -= rowH + gap;
                DrawPromptRow(rightX, y, rowH, "上车 360° 回转", "Q / E"); y -= rowH + gap;
                DrawPromptRow(rightX, y, rowH, "履带行走 / 差速转向", "W A S D");
            }
            else
            {
                // Minimal reminder in bottom-right when HUD is hidden
                float rightX = Screen.width - margin;
                DrawPromptRow(rightX, Screen.height - margin - 34f * scale, 34f * scale, "显示操作提示", "F1");
            }

            // Top-right Telemetry & Diagnostics (F3)
            if (showDiagnostics)
            {
                float w = 290f * scale;
                float h = 240f * scale;
                GUILayout.BeginArea(new Rect(Screen.width - w - 16f, 16f, w, h), _boxStyle);
                GUILayout.Label("实时遥测数据  [F3]", _titleStyle);
                GUILayout.Label($"帧率：{_smoothedFps:0.0} FPS  ({1000f / Mathf.Max(1f, _smoothedFps):0.1} ms)", _textStyle);
                Vector3 p = excavator.transform.position;
                GUILayout.Label($"坐标：({p.x:0.00}, {p.z:0.00}) m", _textStyle);
                GUILayout.Label($"车速：{excavator.CurrentForwardSpeed:0.00} m/s   转向：{excavator.CurrentTurnSpeedDeg:0.0}°/s", _textStyle);
                GUILayout.Label($"回转：{excavator.SlewAngleDeg:0.0}°   动臂：{excavator.BoomAngleDeg:0.0}°", _textStyle);
                GUILayout.Label($"斗杆：{excavator.StickAngleDeg:0.0}°   铲斗：{excavator.BucketAngleDeg:0.0}°", _textStyle);
                GUILayout.Label($"左右履带：{excavator.LeftTrackTravelM:0.00} / {excavator.RightTrackTravelM:0.00} m", _textStyle);
                if (lighting != null)
                    GUILayout.Label($"工作灯：{(lighting.workLightsOn ? "开" : "关")}  警示灯：{(lighting.beaconActive ? "开" : "关")}", _textStyle);
                GUILayout.EndArea();
            }

            // Pause overlay (Esc)
            if (excavator.IsPaused)
            {
                float pw = 300f;
                float ph = 150f;
                var btnStyle = new GUIStyle(GUI.skin.button) { font = _cjkFont, fontSize = 15, fontStyle = FontStyle.Bold };
                GUILayout.BeginArea(new Rect((Screen.width - pw) * 0.5f, (Screen.height - ph) * 0.5f, pw, ph), _boxStyle);
                GUILayout.Label("模拟已暂停", _titleStyle);
                GUILayout.Space(8);
                if (GUILayout.Button("继续模拟  [Esc]", btnStyle, GUILayout.Height(32)))
                    excavator.SetPaused(false);
                GUILayout.Space(6);
                if (GUILayout.Button("重置挖掘机  [Backspace]", btnStyle, GUILayout.Height(32)))
                    excavator.ResetExcavator();
                GUILayout.EndArea();
            }
        }
    }
}
