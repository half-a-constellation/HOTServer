// SPDX-License-Identifier: AGPL-3.0-or-later
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class HOTServerPlugin
{
    const int NoticeIconSize = 52;
    const string ControlPanelUrl = "https://github.com/half-a-constellation/HOTCtl/releases/latest";

    bool _noticeVisible;
    Texture2D _noticeIcon;
    GUIStyle _noticePanel, _noticeShadow, _noticeTitle, _noticeBody, _noticeChip, _noticeButton, _noticeButtonMain, _noticeButtonShadow;

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var color);
        return color;
    }

    static Texture2D Rounded(int radius, int edge, Color fill, Color line)
    {
        int size = radius * 2 + 2;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        float center = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - center) - 1f, 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - center) - 1f, 0f);
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                var color = Color.Lerp(line, fill, Mathf.Clamp01(radius - edge - distance + 0.5f));
                color.a *= Mathf.Clamp01(radius - distance + 0.5f);
                texture.SetPixel(x, y, color);
            }
        texture.Apply();
        return texture;
    }

    static GUIStyle Surface(Texture2D background, int radius) =>
        new GUIStyle { normal = { background = background }, border = new RectOffset(radius, radius, radius, radius) };

    static GUIStyle Text(int size, Color color, bool wrap = false)
    {
        var style = new GUIStyle(GUI.skin.label)
        {
            fontSize = size,
            fontStyle = FontStyle.Bold,
            wordWrap = wrap,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0)
        };
        style.normal.textColor = color;
        return style;
    }

    static GUIStyle Button(Color normal, Color hover, Color active, Color line, Color ink)
    {
        var style = new GUIStyle
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            border = new RectOffset(14, 14, 14, 14),
            padding = new RectOffset(16, 16, 0, 0)
        };
        style.normal.background = style.focused.background = Rounded(14, 3, normal, line);
        style.hover.background = Rounded(14, 3, hover, line);
        style.active.background = Rounded(14, 3, active, line);
        style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = ink;
        return style;
    }

    static Texture2D LoadIcon(int size)
    {
        using var stream = typeof(HOTServerPlugin).Assembly.GetManifestResourceStream("HOTServer.icon.png");
        if (stream == null) return null;
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!source.LoadImage(bytes.ToArray())) return null;

        int samples = Mathf.CeilToInt((float)source.width / size) * 2;
        var icon = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = 0f, g = 0f, b = 0f, a = 0f;
                for (int j = 0; j < samples; j++)
                    for (int i = 0; i < samples; i++)
                    {
                        var c = source.GetPixelBilinear((x + (i + 0.5f) / samples) / size, (y + (j + 0.5f) / samples) / size);
                        r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                    }
                icon.SetPixel(x, y, a > 0f ? new Color(r / a, g / a, b / a, a / (samples * samples)) : Color.clear);
            }
        icon.Apply();
        Destroy(source);
        return icon;
    }

    void OnSceneLoadedNotice(Scene scene, LoadSceneMode mode)
    {
        if (scene.buildIndex == MenuScene) _noticeVisible = true;
    }

    void OnGUI()
    {
        if (!_noticeVisible) return;

        if (_noticePanel == null)
        {
            Color ink = Hex("#4a2f36"), plum = Hex("#744f58"), cream = Hex("#f3ece1"), paper = Hex("#f8f2e9");
            _noticeIcon = LoadIcon(NoticeIconSize);
            _noticePanel = Surface(Rounded(20, 3, cream, plum), 20);
            _noticeShadow = Surface(Rounded(20, 0, ink, ink), 20);
            _noticeTitle = Text(21, ink);
            _noticeBody = Text(14, plum, wrap: true);
            _noticeChip = Text(13, ink);
            _noticeChip.normal.background = Rounded(11, 2, paper, plum);
            _noticeChip.border = new RectOffset(11, 11, 11, 11);
            _noticeChip.padding = new RectOffset(10, 10, 0, 0);
            _noticeChip.alignment = TextAnchor.MiddleCenter;
            _noticeChip.fixedHeight = 24f;
            _noticeButton = Button(paper, Hex("#ede3d6"), Hex("#e9dfd1"), plum, ink);
            _noticeButtonMain = Button(Hex("#eec295"), Hex("#f2cda6"), Hex("#e3b17f"), plum, ink);
            _noticeButtonShadow = Surface(Rounded(14, 0, plum, plum), 14);
        }

        const float margin = 16f, padLeft = 19f, padRight = 21f, padY = 19f, gap = 18f, iconSize = NoticeIconSize, buttonHeight = 44f, buttonGap = 10f, lift = 4f;
        const string getLabel = "Get the control panel", hideLabel = "Do not show again", title = "HOTServer is installed";
        const string body = "To run the server you need the control panel, available on GitHub. You launched the game normally, so you can play as usual.";
        var version = $"v{Info.Metadata.Version}";

        float hideWidth = _noticeButton.CalcSize(new GUIContent(hideLabel)).x;
        float getWidth = _noticeButtonMain.CalcSize(new GUIContent(getLabel)).x;
        float width = Screen.width - margin * 2;
        float textWidth = width - padLeft - padRight - iconSize - gap * 2 - hideWidth - buttonGap - getWidth;
        var titleSize = _noticeTitle.CalcSize(new GUIContent(title));
        var chipSize = _noticeChip.CalcSize(new GUIContent(version));
        float bodyHeight = _noticeBody.CalcHeight(new GUIContent(body), textWidth);
        float textHeight = titleSize.y + 4f + bodyHeight;
        float height = Mathf.Max(textHeight, iconSize, buttonHeight + lift) + padY * 2;
        var box = new Rect(margin, margin, width, height);
        float middle = box.y + height / 2;

        GUI.Box(new Rect(box.x, box.y + 6f, box.width, box.height), GUIContent.none, _noticeShadow);
        GUI.Box(box, GUIContent.none, _noticePanel);

        float x = box.x + padLeft;
        if (_noticeIcon != null)
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(middle - iconSize / 2), iconSize, iconSize), _noticeIcon, ScaleMode.StretchToFill);
        x += iconSize + gap;

        float y = middle - textHeight / 2;
        GUI.Label(new Rect(x, y, titleSize.x, titleSize.y), title, _noticeTitle);
        GUI.Label(new Rect(x + titleSize.x + 10f, y + (titleSize.y - chipSize.y) / 2, chipSize.x, chipSize.y), version, _noticeChip);
        GUI.Label(new Rect(x, y + titleSize.y + 4f, textWidth, bodyHeight), body, _noticeBody);

        float buttonY = middle - (buttonHeight + lift) / 2;
        var getRect = new Rect(box.xMax - padRight - getWidth, buttonY, getWidth, buttonHeight);
        var hideRect = new Rect(getRect.x - buttonGap - hideWidth, buttonY, hideWidth, buttonHeight);
        GUI.Box(new Rect(getRect.x, getRect.y + lift, getWidth, buttonHeight), GUIContent.none, _noticeButtonShadow);
        if (GUI.Button(getRect, getLabel, _noticeButtonMain))
            Application.OpenURL(ControlPanelUrl);
        if (GUI.Button(hideRect, hideLabel, _noticeButton))
        {
            _noticeVisible = false;
            _showLaunchNotice.Value = false;
            SceneManager.sceneLoaded -= OnSceneLoadedNotice;
        }
    }
}
